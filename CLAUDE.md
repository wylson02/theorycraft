# CLAUDE.md

Moteur de theorycraft League of Legends.

## Stack

- C# / .NET 10, solution `Theorycraft.sln` (format `.sln`, pas `.slnx`).
- Tests : xUnit (un projet `tests/Theorycraft.<X>.Tests` par projet `src/Theorycraft.<X>`).
- Base de données : PostgreSQL 17 (via `docker-compose.yml`), accès via EF Core.
- `Directory.Build.props` : `net10.0`, nullable, `TreatWarningsAsErrors` — le build doit rester sans warning.

## Dépendances entre projets

- Simulation → Core
- Optimizer → Core, Simulation
- Ingestion → Core
- Api → Core, Simulation, Optimizer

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
