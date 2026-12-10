# 04 — Simulateur à événements

## Plan de la phase

1. **Données des sorts** : lire dans CommunityDragon les temps d'incantation, recharges, coûts,
   vitesses de projectile et **formules de dégâts** (`mSpellCalculations`), et les vérifier contre le wiki.
2. **Moteur** : boucle à pas fixe (30 Hz), file d'actions planifiées à temps exact, verrouillage
   pendant le windup et les incantations, mana, recharges, délai de vol des projectiles.
3. **Événements** : on_attack, on_hit, on_ability_cast, on_ability_hit, on_damage_dealt, on_crit,
   on_kill, on_target_hp_below, avec un bus auquel les effets (items en phase 5) s'abonnent.
4. **Critiques** : interface `ICritModel` injectée ; `ExpectedValueCritModel` pour l'instant.
5. **Kit d'Ezreal** : passif, Q (applique les effets à l'impact, rembourse les recharges), W (marque),
   E, R, et une rotation par priorités.
6. **Tests** : valeurs calculées à la main, données vérifiées sur le wiki, puis **mesures en jeu**
   pour valider (voir la dernière section).

## 1. Pourquoi « pas fixe » + « temps exact »

Le serveur de LoL avance par pas de ~33 ms (30 Hz) : les décisions (attaquer, lancer un sort)
tombent sur un pas. Mais si on arrondissait **chaque** délai au pas, les erreurs s'accumuleraient :
windup 0,301 s → 0,333 s, puis vol 0,275 → 0,3, etc.

Solution hybride :

- les **décisions** se prennent sur les pas de la boucle ;
- les **conséquences** (fin de windup, arrivée d'un projectile, fin d'un buff) sont planifiées
  à leur **temps exact** dans une file de priorité (`PriorityQueue<action, (temps, ordre)>`).
  Elles s'exécutent pendant le premier pas qui atteint ce temps, avec `Now` = temps exact.

Le test `ExactEventTimes_DoNotDependOnTickRate` vérifie qu'à 30 ou 60 Hz, les dégâts des attaques
tombent aux mêmes instants. L'ordre d'insertion départage deux actions au même instant, donc le
moteur est **déterministe** : même scénario → même résultat, au bit près.

**Piège flottant** : 3 × 1,6 vaut `4.800000000000001` en double. Sans tolérance, l'attaque
« prête à 4,8 s » ratait le pas de 4,8 s et partait un pas plus tard. D'où `TimeEpsilon = 1e-9`.

## 2. Le bus d'événements

Les items de la phase 5 ne doivent pas modifier le moteur : ils **s'abonnent** à des événements.

| Événement | Quand |
|---|---|
| `Attack` (on_attack) | fin du windup d'une attaque ; aussi à l'impact du Q (« applies on-attack effects ») |
| `Hit` (on_hit) | impact d'une attaque, ou d'un sort qui applique les effets à l'impact (Q) |
| `AbilityCast` | début de l'incantation |
| `AbilityHit` | impact d'un sort |
| `DamageDealt` | après mitigation, avec le montant |
| `Crit` | attaque critique, avec un **poids** (voir §3) |
| `Kill` | mort de la cible, fin du combat |
| `TargetHealthBelow` | la cible passe sous un seuil (abonnement avec seuil, déclenché une seule fois) |

Ordre d'une attaque : `Attack` (lancement) → vol → `DamageDealt` → `Crit` → `Hit`.
Un effet peut lui-même infliger des dégâts : un test vérifie qu'une « exécution » sous 50 % de PV tue la cible.

## 3. Critiques : l'interface `ICritModel`

```csharp
CritOutcome Resolve(double critChance, double bonusCritDamage); // (multiplicateur, poids)
```

- `ExpectedValueCritModel` : chaque attaque fait ses dégâts **moyens**, et le poids du critique vaut le taux.
  Un effet « on crit » à 50 % de critique s'applique donc à moitié à chaque attaque, ce qui fait la même
  moyenne. C'est le modèle de l'optimiseur : il est déterministe.
- Plus tard, `SeededRandomCritModel` tirera 0 ou 1 avec une graine fixe pour le Monte-Carlo
  (après la phase 9). **Rien d'autre ne changera** : c'est le but de l'injection de dépendance.

## 4. Les données des sorts

On lit dans le bin CommunityDragon : `spellCastTime`, `cooldownTime`, `mana`, la vitesse du projectile,
les `DataValues` (« BaseDamage », « CDRefund »...) et surtout les **formules** `mSpellCalculations` :

```
Q "Damage" = BaseDamage + BaseDamageADRatio × AD(total) + BaseDamageAPRatio × AP
W "Damage" = BaseDamage + 1.15 × AD(bonus) + APRatio × AP
```

`SpellCalculation.Evaluate` calcule ces formules. Les ratios ne sont **pas recopiés à la main** :
si Riot change un ratio, il suffit de réingérer. Les codes de stats sont mappés seulement s'ils ont été
vérifiés sur le wiki (`mStat` 2 = AD, absent = AP ; `mStatFormula` 2 = bonus). Un code inconnu lève une exception.

**Deux pièges trouvés par les tests :**
- `cooldownTime` et `DataValues` ont 7 cases (un « rang 0 » inutilisé), alors que `mana` en a 6 et
  commence au rang 1. Sans test, le Q aurait coûté 31 de mana au lieu de 28.
- Le windup est stocké comme un *décalage* : 0,3 + (−0,1116) = **18,839 %**, la valeur du wiki.

Toutes les valeurs d'Ezreal (dégâts, ratios, coûts, recharges, vitesses, passif) ont été comparées
à la page wiki (V26.23) : **aucun écart**.

## 5. Le kit d'Ezreal

- **Passif** : chaque sort qui touche donne une charge (+10 % de vitesse d'attaque, 5 max, 6 s, rafraîchies).
  L'expiration est planifiée, et une expiration devenue obsolète (charge rafraîchie entre-temps) est ignorée.
- **Q** : dégâts physiques, puis `Attack` + `Hit` (les effets à l'impact des items s'appliqueront),
  et −1,5 s sur **toutes** les recharges en cours. Le Q ne fait pas de coup critique.
- **W** : le projectile pose une marque de 4 s. La prochaine attaque ou le prochain sort qui touche la fait exploser
  (dégâts magiques). Si c'est un sort, Ezreal récupère 60 de mana + le coût de ce sort.
- **E** : dégâts magiques. Le saut n'est pas modélisé (la distance reste fixe).
- **R** : 1 s d'incantation, dégâts magiques, une seule cible (pas de réduction par cible touchée).
- **Rotation** `PriorityRotation(W, Q, E, R)` : lance le premier sort prêt, sinon attaque.
  Les sorts s'intercalent entre les attaques sans attendre le minuteur d'attaque.

## 6. Hypothèses à valider en jeu

| # | Hypothèse | Effet si fausse |
|---|---|---|
| H1 | Windup = 18,839 % de la période, puis vol à 2000 u/s | décalage de tous les dégâts d'attaque |
| H2 | Q : 0,25 s d'incantation, puis vol à 2000 u/s | rythme du combo |
| H3 | L'explosion du W ne donne **pas** de charge de passif (seul le projectile W en donne) | vitesse d'attaque après W+Q (2 ou 3 charges) |
| H4 | Remboursement de mana du W = 60 + coût du sort qui la fait exploser | gestion du mana en combat long |
| H5 | La période d'attaque est fixée au début de l'attaque (un gain de vitesse d'attaque en cours d'attaque ne l'accélère pas) | DPS quand le passif monte |

Les mesures demandées sont dans le message de fin de phase.

## Questions d'entretien possibles

- *Pourquoi un bus d'événements ?* Pour respecter le principe ouvert/fermé : on ajoute un item
  (un abonné) sans modifier le moteur. Les items s'enchaînent sans se connaître.
- *Pourquoi des temps exacts dans une boucle à pas fixe ?* La boucle donne le rythme de décision
  du serveur, et les temps exacts évitent l'accumulation d'erreurs d'arrondi.
- *Comment tester un simulateur ?* Avec des scénarios minimaux calculables à la main (60 AD, 1,6 s
  de période → 6 coups en 10 s), des invariants (déterminisme, indépendance au pas) et une
  validation finale contre des mesures en jeu.
