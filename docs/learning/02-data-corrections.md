# 02 — Corrections de données et CommunityDragon

## Plan de la phase

1. Ajouter le **ratio d'AS** à `ChampionBaseStats` (nullable : Data Dragon ne le publie pas).
2. Écrire un **fichier de corrections versionné** (`data/corrections/champion-stats.json`), au format strict
   et validé au chargement.
3. Lire les stats depuis **CommunityDragon** (bin du client de jeu), la source principale.
4. Ajouter un **résolveur** : CommunityDragon d'abord, Data Dragon en secours, corrections par-dessus.
   Il signale aussi les désaccords entre sources et les corrections devenues inutiles.
5. **Ingestion** : télécharger les bins CommunityDragon des champions configurés (Ezreal), sans migration,
   et loguer les désaccords Data Dragon / CommunityDragon.

## 1. Pourquoi Data Dragon ne suffit pas

Data Dragon est le CDN de données statiques publié par Riot pour les sites tiers. Ce n'est **pas**
ce que lit le jeu, et il contient des erreurs :

- Ezreal 16.24.1 : `attackdamageperlevel: 0`, alors que le wiki et le jeu disent **3.75**.
  Au niveau 18, ça donne 60 AD au lieu de **123.75**, soit 63 AD d'écart.
- Le **ratio d'AS** n'existe pas dans Data Dragon. Il est pourtant indispensable :
  `AS = base + bonus × ratio` (voir la phase 1).

## 2. CommunityDragon : les fichiers du client

CommunityDragon extrait les fichiers du client de jeu et les publie en JSON :
`raw.communitydragon.org/16.24/game/data/characters/ezreal/ezreal.bin.json`.
Les stats sont dans l'objet `Characters/Ezreal/CharacterRecords/Root`.

Quatre pièges, chacun couvert par un test :

| Piège | Exemple | Traitement |
|---|---|---|
| **Floats 32 bits** | `4.199999809265137` | `(double)(decimal)(float)x` → `4.2` (le plus court décimal qui redonne le même float) |
| **Champs omis = 0** | Garen n'a pas de champ mana par niveau, Jhin pas de croissance d'AS | Un champ absent vaut 0, sauf les stats que tout champion doit avoir (PV, AD, armure, RM, AS, ratio, portée, vitesse), qui sont **obligatoires** |
| **Unités différentes** | Régénération par seconde (0.8) contre par 5 s dans Data Dragon (4) | Conversion ×5, en `decimal` pour que 0.13 × 5 donne exactement 0.65 |
| **Noms hachés** | `{726ee5cd}` | Hash **FNV-1a** du nom en minuscules : `{726ee5cd}` = `arBaseModifiable`. Le code lit le nom en clair ou son hash |

Les noms hachés viennent du format binaire du jeu : il stocke des hash, et CommunityDragon ne connaît
pas tous les noms d'origine. On les a retrouvés en calculant `fnv1a("arbasemodifiable")`.

## 3. Le ratio d'AS ne se devine pas

Le wiki dit que « le ratio est égal à l'AS de base pour la plupart des champions ». Les données
CommunityDragon montrent que c'est faux pour beaucoup d'entre eux :

| Champion | AS de base | Ratio |
|---|---|---|
| Ezreal | 0.625 | 0.625 |
| Annie | 0.61 | **0.625** |
| Volibear | 0.625 | **0.7** |
| Jhin | 0.625 | **0** (l'AS bonus ne compte pas) |

**Choix :** le ratio est `double?`. Data Dragon donne `null`, et le résolveur **refuse** de produire des stats
sans ratio (exception avec le message « ajoute une correction »). Deviner « ratio = AS de base » aurait
été faux pour Annie, sans que rien ne le signale.

## 4. Le fichier de corrections

```json
{ "champion": "Ezreal", "stat": "AttackDamagePerLevel", "value": 3.75,
  "verifiedOnPatch": "16.24.1",
  "reason": "Data Dragon 16.24.1 gives 0 AD per level.",
  "source": "https://wiki.leagueoflegends.com/en-us/Ezreal ..." }
```

- **Versionné dans git** : chaque correction a un auteur, une date et une revue de PR. On sait pourquoi
  une valeur a changé.
- **Validation stricte** au chargement : propriété inconnue, champ manquant, stat inconnue (`"AdPerLevel"`),
  valeur infinie, texte vide ou doublon, tout cela lève une exception. Une faute de frappe ne doit jamais être ignorée
  en silence.
- **Testé par la CI** : le vrai fichier du dépôt est copié dans les tests et parsé à chaque build.
- `reason` et `source` sont obligatoires : une correction sans source est une opinion.

## 5. L'ordre de confiance

```
corrections  >  CommunityDragon  >  Data Dragon
```

`ChampionStatsResolver.Resolve` renvoie les stats, mais aussi leur **provenance** :

- `Source` : CommunityDragon ou Data Dragon (secours si le bin n'est pas disponible) ;
- `Corrections` : chaque correction appliquée avec la valeur qu'elle a remplacée. `IsRedundant` vaut
  `true` si la source avait déjà la bonne valeur. C'est le cas pour Ezreal avec CommunityDragon :
  les corrections ne servent alors qu'au secours Data Dragon, et on saura les supprimer quand Riot
  corrigera Data Dragon ;
- `Discrepancies` : les stats où les deux sources divergent (Ezreal : seulement `AttackDamagePerLevel`, 0 contre 3.75).

Un test vérifie que les deux chemins (CommunityDragon seul, ou Data Dragon + corrections) donnent
**exactement** les mêmes stats pour Ezreal.

## 6. Ingestion

- `CommunityDragonClient` télécharge les bins des champions listés dans `Ingestion:CommunityDragonChampions`
  (`appsettings.json`, `["Ezreal"]`). Le dossier CommunityDragon est `major.minor` : 16.24.1 → `16.24`.
- **Pas de migration** : les bins sont regroupés dans un seul document `{ "Ezreal": {...} }`, stocké
  comme un `PatchFile` de type `CommunityDragonChampions`. La colonne `Kind` est déjà une chaîne, et
  l'index unique (patch, type) reste valable.
- **Tout ou rien** : si CommunityDragon échoue, rien n'est enregistré, et le prochain passage (6 h) réessaie.
  Sinon, un patch serait marqué « ingéré » sans ses stats.
- Chaque ingestion logue les désaccords Data Dragon / CommunityDragon. C'est la liste des candidats
  pour le fichier de corrections.
- Piège .NET : la liste par défaut de `IngestionOptions` est **vide**. Le binder de configuration
  *ajoute* les valeurs de `appsettings.json` à une liste non vide au lieu de la remplacer, ce qui aurait donné `["Ezreal", "Ezreal"]`.

## Questions d'entretien possibles

- *Pourquoi deux sources ?* CommunityDragon est fidèle au jeu mais non officiel, et il peut être en
  retard ou changer de format. Data Dragon est officiel mais faux par endroits. Avec deux sources et des
  corrections explicites, on reste fonctionnel si l'une tombe, et on voit leurs écarts.
- *Pourquoi ne pas corriger directement dans le code ?* Une donnée n'est pas de la logique. Un fichier
  de données se relit, se diff et se valide. Un `if (champion == "Ezreal")` dans le parser se cache.
- *Comment savoir qu'une correction est devenue inutile ?* Le résolveur compare la valeur source à la
  valeur corrigée. Si elles sont égales, la correction est marquée redondante.
