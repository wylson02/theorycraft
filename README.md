# Theorycraft

Moteur de theorycraft League of Legends en C# / .NET 10.

## Prérequis

- [.NET SDK 10](https://dotnet.microsoft.com/download)
- Docker (pour PostgreSQL)

## Démarrage

```bash
cp .env.example .env        # puis renseigner les identifiants
docker compose up -d        # PostgreSQL 17
dotnet tool restore         # installe dotnet-ef (outil local)
dotnet build
dotnet test
```

### Configuration

Toute la configuration de la base passe par les variables `POSTGRES_*`
(lues depuis l'environnement, ou depuis `.env` en local — une variable déjà
définie dans l'environnement n'est jamais écrasée par `.env`) :

| Variable | Défaut | Rôle |
|---|---|---|
| `POSTGRES_HOST` | `localhost` | Hôte PostgreSQL |
| `POSTGRES_PORT` | `5432` | Port exposé par le conteneur |
| `POSTGRES_USER` | — | Utilisateur (obligatoire) |
| `POSTGRES_PASSWORD` | — | Mot de passe (obligatoire) |
| `POSTGRES_DB` | — | Base (obligatoire) |

> Si un PostgreSQL local occupe déjà le port 5432, mettez par exemple
> `POSTGRES_PORT=5433` dans votre `.env`.

## Ingestion des patchs (Data Dragon)

Le worker `Theorycraft.Ingestion` récupère la dernière version sur
[Data Dragon](https://ddragon.leagueoflegends.com/api/versions.json), puis
stocke en base le JSON brut de `championFull.json` et `item.json`.
Il tourne au démarrage puis toutes les 6 h (`Ingestion:Interval` dans
`appsettings.json`). Si la version est déjà en base, rien n'est téléchargé.

```bash
docker compose up -d
dotnet tool run dotnet-ef database update --project src/Theorycraft.Data   # applique les migrations
dotnet run --project src/Theorycraft.Ingestion                              # Ctrl+C pour arrêter
```

Les migrations ne sont **pas** appliquées automatiquement au démarrage.

Vérifier ce qui a été ingéré :

```bash
docker exec -it theorycraft-postgres sh -c 'psql -U "$POSTGRES_USER" -d "$POSTGRES_DB"'
```

```sql
SELECT p."Version", f."Kind",
       (SELECT count(*) FROM jsonb_object_keys(f."Content"->'data')) AS entries
FROM "Patches" p JOIN "PatchFiles" f ON f."PatchId" = p."Id";
```

### Nouvelle migration

```bash
dotnet tool run dotnet-ef migrations add <Nom> --project src/Theorycraft.Data --output-dir Migrations
```

## Structure

| Projet | Rôle |
|---|---|
| `src/Theorycraft.Core` | Modèle de domaine (champions, objets, stats, formules) |
| `src/Theorycraft.Simulation` | Simulation de combat |
| `src/Theorycraft.Optimizer` | Recherche de builds optimaux |
| `src/Theorycraft.Data` | Persistance EF Core / PostgreSQL (patchs, fichiers Data Dragon bruts) |
| `src/Theorycraft.Ingestion` | Worker d'import des données de jeu (Data Dragon) |
| `src/Theorycraft.Api` | API HTTP (minimal API) |
| `tests/*` | Un projet xUnit par projet `src` |
