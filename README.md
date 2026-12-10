# Theorycraft

Moteur de theorycraft League of Legends en C# / .NET 10.

## Prérequis

- [.NET SDK 10](https://dotnet.microsoft.com/download)
- Docker (pour PostgreSQL)

## Démarrage

```bash
cp .env.example .env        # puis renseigner les identifiants
docker compose up -d        # PostgreSQL 17
dotnet build
dotnet test
```

## Structure

| Projet | Rôle |
|---|---|
| `src/Theorycraft.Core` | Modèle de domaine (champions, objets, stats, formules) |
| `src/Theorycraft.Simulation` | Simulation de combat |
| `src/Theorycraft.Optimizer` | Recherche de builds optimaux |
| `src/Theorycraft.Ingestion` | Worker d'import des données de jeu |
| `src/Theorycraft.Api` | API HTTP (minimal API) |
| `tests/*` | Un projet xUnit par projet `src` |
