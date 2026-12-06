# Musync API

Musync is a social app for musicians: share posts tagged with music genres, follow people and bands, publish band releases and discover musicians who share your taste. This repository is the **.NET 9 REST API**; the mobile app lives in [musync](https://github.com/matifleman/musync).

---

## Quick start (Docker, recommended)

The only requirement is **[Docker Desktop](https://www.docker.com/products/docker-desktop/)** (or Docker Engine with the Compose plugin). No .NET SDK, no database setup, no secrets to configure.

```bash
git clone https://github.com/matifleman/musync-api.git
cd musync-api
docker compose up -d --build
```

The first build takes a few minutes. When it finishes, open **http://localhost:5000**: you should see the Swagger UI with every endpoint.

On startup the API creates the SQLite database by itself and loads the catalogs (genres and instruments). The database and the uploaded images live in Docker volumes, so they survive restarts and rebuilds.

| Action | Command |
|---|---|
| See the logs | `docker compose logs -f` |
| Stop the API (keeps the data) | `docker compose down` |
| Start it again | `docker compose up -d` |
| Rebuild after pulling new code | `docker compose up -d --build` |
| Reset everything (deletes the database and uploads) | `docker compose down -v` |

**Next step:** run the mobile app by following the [musync README](https://github.com/matifleman/musync#readme). It needs your computer's local IP address, for example `http://192.168.0.10:5000`.

---

## Running without Docker (for development)

Requires the **[.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)**.

```bash
# One time: the JWT signing key (kept out of the repo, in the .NET user-secrets store)
dotnet user-secrets set "JwtSettings:Key" "$(openssl rand -base64 48)" --project Musync.Api

# Run (creates/updates Musync.Api/Musync.db automatically)
dotnet run --project Musync.Api
```

The API listens on `http://0.0.0.0:5000`, with Swagger UI at the root. Any 32+ character string works as the key if you don't have `openssl`.

New migrations are created with the [EF Core CLI](https://learn.microsoft.com/ef/core/cli/dotnet) (`dotnet tool install --global dotnet-ef`):

```bash
dotnet ef migrations add <Name> --project Musync.Persistance --startup-project Musync.Api
```

They are applied automatically the next time the API starts.

---

## Secrets and deployment

- `JwtSettings:Key` is never committed: `appsettings.json` ships with an empty placeholder.
- `docker-compose.yml` uses a fixed **local-development** key so the quick start needs no setup. To use your own, create a `.env` file next to `docker-compose.yml` with `JWT_KEY=<your-key>`.
- Any other environment must set `JwtSettings__Key` (double underscore) to its own strong key, and terminate TLS in front of the container: the app only listens on plain HTTP.
- The `Dockerfile` defaults to `ASPNETCORE_ENVIRONMENT=Production`, which disables Swagger. `docker-compose.yml` switches it back to `Development` for local use.

---

## Tech stack

.NET 9 · ASP.NET Core Web API · Clean Architecture with CQRS (MediatR) · EF Core with SQLite · ASP.NET Identity with JWT and refresh tokens · FluentValidation · AutoMapper.

## Authors
### Pablo Lamela
### Matias Fleman
