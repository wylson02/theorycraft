# 03 — Formules de dégâts

## Plan de la phase

1. Ajouter le **multiplicateur de résistance** : `100 / (100 + R)`, et sa variante pour une résistance négative.
2. Calculer la **résistance effective** en appliquant réductions et pénétrations dans l'ordre du wiki,
   en gardant séparées la part de base et la part bonus.
3. Ajouter les **critiques** : multiplicateur de 200 %, bonus additifs, espérance avec un taux plafonné à 100 %.
4. Ajouter un **calculateur** pour les trois types de dégâts (physique, magique, brut).
5. Tester **chaque exemple chiffré du wiki** (pages Armor, Armor penetration, Magic penetration, Critical strike).

Hors périmètre : amplifications et réductions de dégâts en pourcentage (pages non couvertes ici ; elles
arriveront avec les effets d'items en phase 5).

## 1. Le multiplicateur de résistance

```
R ≥ 0 :  dégâts × 100 / (100 + R)
R < 0 :  dégâts × (2 − 100 / (100 − R))
```

- 100 d'armure → ×0.5 (moitié des dégâts) ; 200 → ×1/3. Chaque point d'armure ajoute **1 % de PV effectifs**
  (60 armure → il faut 1600 dégâts bruts pour tuer 1000 PV). C'est pour ça que l'armure ne « plafonne » pas.
- En négatif, les dégâts augmentent mais ne dépassent jamais **×2** (asymptote). À −100 → ×1.5.
- Les deux branches se raccordent en 0 (×1) : pas de saut.

## 2. L'ordre des réductions et pénétrations

| Étape | Effet | Peut passer sous 0 ? | Touche |
|---|---|---|---|
| 1 | Réduction fixe | **oui** | base et bonus, **au prorata** |
| 2 | Réduction en % | non | base et bonus |
| 3 | Pénétration en % | non | base et bonus (+ pénétration « bonus » : bonus seulement) |
| 4 | Pénétration fixe (létalité) | non (plancher 0) | total |

Si la résistance est ≤ 0 après l'étape 1, les étapes 2 à 4 sont ignorées.

**Réduction contre pénétration.** Une *réduction* baisse la vraie armure de la cible : tous les alliés
en profitent. Une *pénétration* ne vaut que pour les dégâts de celui qui la possède.

**Pourquoi l'ordre compte** (exemple testé) : 100 d'armure, 30 % de pénétration et 20 de létalité.
- Dans le bon ordre : 100 × 0.7 − 20 = **50**.
- Dans l'ordre inverse : (100 − 20) × 0.7 = 56.

Le % appliqué d'abord rend la létalité plus forte, et les build-paths de l'optimiseur en dépendront.

**Pourquoi garder base et bonus séparés ?** La pénétration « d'armure bonus » ne touche que l'armure bonus.
Exemple du wiki : 20 de base et 40 bonus, 30 % de pénétration bonus → 20 + 40 × 0.7 = **48**.

**Exemple complet du wiki** (30 réduction fixe, 30 % réduction, 45 % pénétration bonus, 10 létalité) :
- Cible A, 300 d'armure (100 de base + 200 bonus) : 300 → 270 → 189 → 132.3 → **122.3**.
- Cible B, 18 d'armure : → **−12**. On s'arrête là, et la cible prend plus de dégâts que sans armure.

**Le cumul de plusieurs sources en %** est multiplicatif : 20 % puis 30 % donnent 1 − 0.8 × 0.7 = **44 %**,
et non 50 %. C'est `Stacking.Multiplicative`.

**Le wiki se contredit**, et on l'a vu. Il dit à la fois que la réduction fixe est « répartie au prorata »
et qu'elle touche « d'abord le bonus ». Ses exemples chiffrés sont au prorata (15 sur 20/40 → −5/−10),
donc **on suit les exemples**. La remarque est notée dans le code. Ça ne change le résultat que si
une pénétration « bonus » s'applique ensuite.

**Létalité :** 1 létalité = 1 armure ignorée, à tous les niveaux, depuis la V14.1. L'ancienne formule
`0.6 + 0.4 × niveau / 18` est historique : beaucoup de calculateurs en ligne l'utilisent encore.

## 3. Critiques

- Un coup critique fait **200 %** des dégâts. C'était 175 % de la V10.23 à la V26.01, et CommunityDragon 16.24 indique
  `critDamageMultiplier: 2`. Les deux sources concordent.
- Les bonus de dégâts critiques s'**additionnent** : +25 % et +15 % donnent ×2.4.
- Le taux est plafonné à 100 %.
- **Dégâts moyens** : `1 + taux × (multiplicateur − 1)`. Avec 50 % de chances → ×1.5 (exemple du wiki).

Le jeu utilise des critiques **pseudo-aléatoires** : après plusieurs échecs, la chance augmente.
Sur la durée, le taux moyen reste le taux affiché, d'où la fonction `ExpectedMultiplier`.
Le choix entre espérance et tirage simulé se fera dans le simulateur (phase 4).

## 4. Conventions de code

- Dans `Combat`, les pourcentages sont des **fractions** (0.3 = 30 %), validées dans [0, 1].
  Les données brutes, comme la croissance d'AS de Data Dragon (2.5 = 2.5 %), gardent leurs unités sources.
- `ResistanceShred` regroupe tout ce que l'attaquant fait à **une** résistance. `AttackerShred` en contient
  deux (armure, RM) : une pénétration d'armure ne doit jamais toucher les dégâts magiques, et ce cas est testé.
- Les dégâts bruts (`DamageType.True`) ignorent tout.

## Questions d'entretien possibles

- *Pourquoi 100 / (100 + R) ?* Les PV effectifs croissent alors **linéairement** avec l'armure
  (+1 % par point), ce qui rend l'armure facile à valoriser face aux PV.
- *Différence entre létalité et pénétration en % ?* La létalité est fixe, donc plus forte contre les cibles
  peu protégées. Le % est plus fort contre les tanks. Comme le % s'applique avant, les deux se complètent.
- *Comment as-tu vérifié tes formules ?* Chaque exemple chiffré du wiki est un test unitaire, et
  la contradiction du wiki est documentée avec le choix fait.
