# RKL Plex Management

Private ASP.NET Core 10 MVC operator console for a local Plex Media Server. Each page is an MVC view that mounts a React bundle.

**PR-11** hardens the release: security headers, Serilog token redaction, `/health` for Compose, 404/500 pages that do not leak the Plex token, Production 404 for csrf-smoke, and a first-run / backup / rollback runbook. `Features:EnableDelete` stays **false** until a junk-file rehearsal.

## Requirements

- Visual Studio 2022 17.14+ or Visual Studio 2026 (workloads: ASP.NET and web development, Container Tools)
- .NET 10 SDK
- Docker Desktop
- Node.js LTS (host webpack / optional Kestrel inner loop)

## First-run checklist

1. Install Visual Studio, Docker Desktop, and the .NET 10 SDK. Node.js LTS is only needed for host webpack / optional Kestrel. The image builds webpack itself. On Linux / WSL, install `dotnet-sdk-10.0`; `global.json` pins SDK 10.0.x. Then `dotnet test` or `dotnet run --project src/RKLSoftware.PlexManagement.Web`.
2. Clone. Copy `.env.example` to `.env`. Set `Plex__Token` to the local PMS `X-Plex-Token` ([how to find it](https://support.plex.tv/articles/204059436-finding-an-authentication-token-x-plex-token/) — header, not query string). Compose already sets `Plex__BaseUrl=http://host.docker.internal:32400` (not plex.direct). PMS must accept connections from Docker (not bind-only `127.0.0.1` if the container cannot use that loopback).
3. Open `RKLSoftware.PlexManagement.sln` in Visual Studio. Set startup project **docker-compose**. F5. Browser: `http://localhost:5088`. CLI: `docker compose up --build`.
4. Log in with the seeded admin (`Seed:Username` / `Seed:Password`) if those are set. Otherwise create an operator with Tools against the same `data` folder (see Operators). There is no in-app users page.
5. Reset the seed password, then clear `Seed:Password`:
   ```powershell
   dotnet run --project src/RKLSoftware.PlexManagement.Tools -- reset-password --user admin --password <new>
   ```
   Pass `--data-root` when Tools should write the Compose volume files instead of `src/RKLSoftware.PlexManagement.Web/data`.
6. Confirm the dashboard recently-added rails, then open the top-bar activity icon: Reachable, Token valid, and whether **Allow media deletion** is on. Enable it on PMS only if operators will delete files (Settings → Library). **Live activity** on that popout shows what is playing.
7. Leave `Features:EnableDelete=false` until a junk test file has been deleted successfully in a disposable library.

## Run in Visual Studio (container)

1. Copy `.env.example` to `.env` and set `Plex__Token`.
2. Open `RKLSoftware.PlexManagement.sln`.
3. Set **docker-compose** as the startup project.
4. F5. Browser: `http://localhost:5088`.
5. Unauthenticated pages redirect to `/Account/Login`. Unauthenticated `/api` calls return `401` JSON with no `Location` header.

## Run from the CLI

```powershell
copy .env.example .env
docker compose up --build
```

Then open `http://localhost:5088`. Compose health-checks `GET /health` (anonymous JSON `{ "status": "ok" }`).

## Operators

There is no Identity, no SQL, and no `/Admin/Users` page. Operators live in `users.json` under `Data:Root` (`data/` on the host, `/app/data` in Compose).

```powershell
dotnet run --project src/RKLSoftware.PlexManagement.Tools -- add-user --user admin --password <new> --full-name "Administrator" --email admin@localhost
dotnet run --project src/RKLSoftware.PlexManagement.Tools -- reset-password --user admin --password <new>
```

Pass `--data-root` when the Web `data/` folder cannot be found. Tools hashes the password; do not paste plaintext into `users.json`.

Alternatively set `Seed:Password` (and Username / FullName / Email) in configuration or user-secrets, then start the web app once. If `Seed:Password` is empty and no users exist, the login page shows a setup note. Clear `Seed:Password` after the first operator exists.

Lockout: 5 failed sign-ins lock the account for 15 minutes.

## Plex token (local PMS)

The app talks to **one local Plex Media Server**. Send the server token as header `X-Plex-Token` only (never as a query string). `Plex:BaseUrl` must be `http://ip-or-hostname:32400` — hosts containing `plex.direct` fail startup. Committed JSON keeps `Plex:Token` empty.

Host inner loop (user-secrets, not committed):

```powershell
dotnet user-secrets set "Plex:Token" "<local-pms-token>" --project src/RKLSoftware.PlexManagement.Web
```

Compose / production: set `Plex__Token` in `.env` or the process environment (orchestrator secret store in production). After sign-in, `/` mounts `dashboard.js`, which calls `GET /api/status` (cookie required) and shows the Plex server name (never the token), recently added movies and shows, and library names. The top-bar activity icon opens Plex status (version, machine id, latency) and links to `/Activity` for live sessions. Empty URL or token is `not_configured` and does not fail process start. There is no live PMS in CI; tests use a fake handler.

## Backup `plexmgmt-data`

Users and audit live only in the named volume `plexmgmt-data` (`/app/data`: `users.json`, `audit.jsonl`). Losing that volume loses operators and the delete trail.

```powershell
docker run --rm -v plexmgmt-data:/data -v ${PWD}:/backup alpine tar czf /backup/plexmgmt-data.tgz -C /data .
```

Restore into an empty volume before `docker compose up`:

```powershell
docker volume create plexmgmt-data
docker run --rm -v plexmgmt-data:/data -v ${PWD}:/backup alpine tar xzf /backup/plexmgmt-data.tgz -C /data
```

## Rollback

- Compose: run the previous image tag (`docker compose up`). This app is stateless aside from `plexmgmt-data`.
- IIS: keep the previous published folder.
- Deletes **cannot be rolled back by undeploying the app**. Audit tells you what PMS already deleted. Restore files from backup / Recycle Bin on the **Plex host**, then scan.
- User/audit files: restore the `data` directory / volume from the backup above. v1 only adds JSON fields, so older apps still read the files.

## Alternate production (IIS)

IIS + **ASP.NET Core 10 Hosting Bundle**. App pool **No Managed Code**, integrated pipeline, identity **ApplicationPoolIdentity**, HTTPS binding, `Auth:CookieSecureAlways=true`, hosting model **in-process**. `src/RKLSoftware.PlexManagement.Web/web.config` is hosting only (ANCM). Set `Plex__Token` (and optionally `Plex__BaseUrl`) as IIS environment variables on the site. **Do not** store the token in `web.config`. Use a durable `Data:Root` folder and back it up like the Compose volume.

## Optional host inner loop (no container)

```powershell
cd src/RKLSoftware.PlexManagement.Web/ClientApp
npm ci
npm run watch
```

In another terminal, F5 the **http** profile or:

```powershell
dotnet run --project src/RKLSoftware.PlexManagement.Web
```

## Notes

- No SQL Server. Operator and audit files live under `data/` (`users.json`, `audit.jsonl`; volume `/app/data` in Compose).
- Plex stays on the host (`http://host.docker.internal:32400` from the container).
- Leave `Features:EnableDelete=false` until a junk file has been deleted successfully in a disposable library.
- Do not commit `.env` or `data/`.
- Production Compose: `Plex__Token` in the secret store, `Auth__CookieSecureAlways=true` behind TLS, keep `EnableDelete=false` until rehearsal, backup `plexmgmt-data`.
