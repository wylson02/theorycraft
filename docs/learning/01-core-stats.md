# 01 — Stats de base, croissance par niveau et boutique d'items

Ce que cette phase ajoute au moteur, et ce qu'il faut savoir expliquer.

## 1. Croissance des stats par niveau

**Le concept.** Un champion a une valeur de base (niveau 1) et une croissance par niveau
pour chaque stat. La croissance n'est **pas linéaire** : on ne fait pas `base + growth × (niveau − 1)`.

```
stat(n) = base + growth × (n − 1) × (0.7025 + 0.0175 × (n − 1))
```

Le facteur `(n − 1) × (0.7025 + 0.0175 × (n − 1))` s'appelle `GrowthMultiplier` dans le code :

| niveau | multiplicateur |
|---|---|
| 1 | 0 |
| 2 | 0.72 |
| 6 | 3.95 |
| 11 | 8.775 |
| 18 | 17 |

Les valeurs sont choisies pour qu'au niveau 18 on ait exactement `base + 17 × growth`.
Le joueur gagne un peu moins que `growth` aux premiers niveaux et un peu plus aux derniers.

**Exemple vérifiable** : les PV d'Ezreal (600 + 102/niveau) valent 600 + 102 × 3.95 = **1002.9** au niveau 6.

**Choix de code.** `GrowthMultiplier` est une méthode à part, parce que la formule servait deux fois
(stats normales et vitesse d'attaque). Le niveau est validé à un seul endroit (1 à 18), et
`ArgumentOutOfRangeException.ThrowIfLessThan` remplit tout seul `ParamName = "level"`.

## 2. Vitesse d'attaque : le piège du ratio

La vitesse d'attaque (AS) ne suit pas la même formule que les autres stats :

```
AS(n) = AS_base + [bonus% + growth% × GrowthMultiplier(n)] × AS_ratio
```

- La croissance d'AS est un **pourcentage d'AS bonus** (Ezreal : 2.5 %), pas une valeur fixe.
- Tout l'AS bonus (niveaux, items, runes) est additionné, **puis multiplié par le ratio d'AS**.
- Pour la plupart des champions, ratio = AS de base, et la nuance ne se voit pas. Pour d'autres,
  par exemple Volibear (base 0.625, ratio 0.7), elle compte. Exemple du wiki : niveau 3 et +25 % → **0.82065**.
- Data Dragon ne publie **pas** le ratio d'AS. La phase 2 l'ajoutera.

## 3. Lire Data Dragon : `JsonDocument`

On lit `championFull.json` et `item.json` avec `System.Text.Json.JsonDocument`, une lecture en arbre
sans classes de désérialisation.

- **Pourquoi pas `JsonSerializer.Deserialize<T>` ?** Les noms Data Dragon (`hp`, `spellblock`, `mp`)
  ne correspondent pas à notre modèle. On aurait dû écrire des classes « miroir » du JSON en plus du domaine.
  Ici, une ligne fait le lien : `MagicResist: Read("spellblock")`.
- **Échouer bruyamment.** Une stat absente lève une `KeyNotFoundException` au lieu de valoir 0.
  Un 0 silencieux fausserait tous les calculs sans que personne ne le voie.
- **Parser fidèlement, corriger ailleurs.** Data Dragon 16.24.1 donne 0 en AD par niveau pour Ezreal,
  alors que le wiki dit 3.75. Le parser renvoie 0, ce qui est dans le fichier. La correction sera
  une étape séparée et versionnée (phase 2). On sépare ainsi « lire la source » et « corriger la source ».
- `Core` ne dépend toujours pas de `Data` : il reçoit une chaîne JSON, peu importe d'où elle vient.

## 4. Quels items Ezreal peut-il acheter ?

`item.json` contient **863 items** : toutes les cartes, tous les modes, des états internes.
Le filtre `Item.IsBuyableOnSummonersRiftBy(championId)` en garde **211** (patch 16.24.1).

| Critère | Champ Data Dragon | Exemple rejeté |
|---|---|---|
| Présent sur la Faille | `maps["11"] == true` | Infinity Edge d'Arena (`223031`) |
| Achetable | `gold.purchasable` | Muramana (obtenu en transformant Manamune) |
| Coûte de l'or | `gold.total > 0` | Balise furtive (trinket gratuit) |
| Visible en boutique | `inStore != false` | — |
| Pas un état interne | `hideFromAll != true` | Shattered Armguard (Seeker's Armguard utilisé) |
| Pas une amélioration d'Ornn | `requiredAlly` absent | — |
| Réservé à ce champion, ou à personne | `requiredChampion` | Lance noire de Kalista |
| **Heuristique** : id de 4 chiffres au plus | id | Manamune `323004`, Demon King's Crown `663056` |

**Pourquoi passer le `championId` plutôt qu'exclure les items réservés ?** Pour Ezreal, ça revient au même.
Mais le jour où on ajoute Kalista, sa lance doit apparaître. La règle est générale et le résultat dépend du champion.
La comparaison ignore la casse, car `item.json` écrit « FiddleSticks » et `championFull.json` « Fiddlesticks ».

**L'heuristique des ids, et pourquoi c'est assumé.** Data Dragon marque 36 items à 6 chiffres comme présents
sur la Faille. Ce sont des copies (`32xxxx`) ou des items d'autres modes (`66xxxx`). Aucune règle officielle
de Riot ne dit que les ids longs n'existent pas sur la Faille : c'est une **observation sur les données**.
On l'écrit donc comme telle dans le code (remarque XML, test nommé `..._Heuristic`), et on la surveille.

## 5. Le garde-fou d'ingestion

Une heuristique peut casser sans bruit si Riot change sa numérotation. À chaque ingestion de patch, on :

1. compte les items de la boutique de la Faille et on le logue (`Patch 16.24.1: 211 items...`) ;
2. compare au patch précédent ;
3. logue un **avertissement** si l'écart dépasse **strictement 10 %** (`ShopItemCountCheck`).

Détails à savoir expliquer :

- **Calcul en entiers** : `|écart| × 100 > précédent × 10`. Avec des `double`, un écart d'exactement 10 %
  pourrait tomber d'un côté ou de l'autre selon l'arrondi.
- **Le garde-fou ne bloque jamais l'ingestion** : les fichiers bruts sont enregistrés d'abord. Si le JSON
  n'est plus lisible par le filtre, on logue un avertissement et on continue. Les données brutes restent
  disponibles pour corriger le filtre.
- On ne stocke pas le compte en base : on re-parse le `item.json` du patch précédent, qui y est déjà.
  Ça évite une migration pour une donnée qu'on sait recalculer.

## 6. Notes pour la suite

- **Phase 2** : AD par niveau d'Ezreal (0 → 3.75) et ratio d'AS absents de Data Dragon.
- **Phase 7 (optimiseur)** : les 211 items incluent des **composants** (Long Sword), des **consommables**
  (potions, balises de contrôle) et des **items de départ** (Doran). Un build final ne doit contenir que
  des items complets et des bottes. Pour les distinguer :
  - le champ `into` (vide pour un item complet) et le champ `from` (recette) ;
  - les `tags` Data Dragon (`Consumable`, `Boots`, `Lane`, `Jungle`...).
- Les familiers de jungle (`1101`–`1107`) passent aussi le filtre : ce sont des items de départ, même remarque.

## Questions d'entretien possibles

- *Pourquoi la croissance n'est-elle pas linéaire ?* Riot répartit `17 × growth` sur 17 niveaux avec une
  légère accélération, pour que les niveaux tardifs comptent davantage.
- *Pourquoi ne pas corriger les données Data Dragon dans le parser ?* Un parser qui « sait » qu'une valeur
  est fausse mélange deux responsabilités. Les corrections doivent être visibles, versionnées et testées à part.
- *Comment savoir qu'une heuristique a cassé ?* On mesure son effet (nombre d'items retenus) à chaque patch,
  et on alerte sur une variation anormale.
