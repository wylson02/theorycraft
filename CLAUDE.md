# CLAUDE.md

Moteur de theorycraft League of Legends.

## Stack

- C# / .NET 10, solution `Theorycraft.sln` (format `.sln`, pas `.slnx`).
- Tests : xUnit (un projet `tests/Theorycraft.<X>.Tests` par projet `src/Theorycraft.<X>`).
- Base de données : PostgreSQL 17 (via `docker-compose.yml`), accès via EF Core
  (packages EF/Npgsql en 10.x — les 11.x ciblent net11).
- Connexion construite depuis les variables `POSTGRES_*` (`PostgresConnection`), `.env` chargé en local.
- Migrations dans `src/Theorycraft.Data/Migrations`, appliquées **à la main** (`dotnet tool run dotnet-ef database update`).
- `Directory.Build.props` : `net10.0`, nullable, `TreatWarningsAsErrors` et
  `MSBuildTreatWarningsAsErrors` — le build doit rester sans warning.

## Dépendances entre projets

- Simulation → Core
- Optimizer → Core, Simulation
- Ingestion → Core, Data
- Api → Core, Simulation, Optimizer, Data
- **Core ne référence jamais Data** (le domaine reste indépendant de la persistance).

## Règles

1. **Claude écrit le code de tous les projets**, y compris Core, Simulation et
   Optimizer. Chaque phase s'accompagne d'un fichier `docs/learning/NN-nom.md`
   qui explique simplement les concepts et les choix (niveau entretien).
2. **Jamais de clé API ni de secret dans le code.** Uniquement des variables
   d'environnement (`.env` local, non versionné ; `.env.example` comme modèle).
3. **Chaque formule a un test avec une valeur connue** (valeur de référence
   vérifiable, ex. issue du jeu ou d'un calcul manuel documenté).
4. **Plan de phase** : écrit en tête du fichier `docs/learning` de la phase,
   sans attendre de validation. On enchaîne directement.
5. **Une phase = une branche** : tests xUnit, build sans warning, doc
   `docs/learning`, push, PR, CI verte, merge, puis résumé de 5 lignes maximum.
6. **S'arrêter et demander** quand il faut une clé API, des mesures en jeu
   (outil d'entraînement), ou une décision non évidente qui change le résultat du moteur.

## Commandes

```bash
dotnet build
dotnet test
docker compose up -d
```
