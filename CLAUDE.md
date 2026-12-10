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

1. **Core, Simulation et Optimizer sont écrits par l'utilisateur.**
   Pour `Theorycraft.Core`, `Theorycraft.Simulation` et `Theorycraft.Optimizer` :
   expliquer, proposer des tests, relire — mais **ne pas générer leur code**
   sauf demande explicite.
2. **Jamais de clé API ni de secret dans le code.** Uniquement des variables
   d'environnement (`.env` local, non versionné ; `.env.example` comme modèle).
3. **Chaque formule a un test avec une valeur connue** (valeur de référence
   vérifiable, ex. issue du jeu ou d'un calcul manuel documenté).
4. **Proposer un plan avant toute modification de plus de 50 lignes**, et
   attendre validation.

## Commandes

```bash
dotnet build
dotnet test
docker compose up -d
```
