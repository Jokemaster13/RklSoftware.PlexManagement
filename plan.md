# RKL Plex Management — Implementation Plan

**Stack:** .NET 10, ASP.NET Core 10 MVC, C# 14, React 18 (per-page bundles). **No Python. No .NET Framework 4.x. No SQL Server. No ASP.NET Identity. No EF Core.**

**Design document:** `design.md` (v2.2 — this directory)

Greenfield Visual Studio solution at `D:\Workspace\RKLSoftware\RKLSoftware.PlexManagement`.

## What we build

Private operator console for one **local** Plex Media Server:

- Opens as a Visual Studio solution (`.sln` + Docker Compose project). F5 runs the site **inside a container**.
- Simple login: **username, password, full name, email**. Cookie auth. Passwords stored as PBKDF2 hashes in a JSON file.
- Each page is an ASP.NET Core MVC view/controller that mounts one React bundle (not a SPA router).
- List movies and TV shows from Plex; drill show → season → episode.
- Inspect file info (path, size, codecs, streams).
- Delete a movie/episode (or one media version) via the Plex API, with type-to-confirm, feature flag, and a file-based audit log.
- Plex token never leaves the server.
- **No database.** Operators and audit rows persist as files on disk (Docker volume in the container).

## Stack choice

| Piece | Choice |
| --- | --- |
| Runtime | **.NET 10** (`net10.0`), C# 14 |
| Web | **ASP.NET Core 10 MVC** (`AddControllersWithViews`) |
| Data | **None.** JSON file for users (`data/users.json`), JSON Lines file for audit (`data/audit.jsonl`) |
| Auth | Cookie authentication + `IOperatorStore`. **Not** ASP.NET Identity. **Not** EF Core. |
| Front end | React 18 + TypeScript, webpack multi-entry, one mount per MVC page |
| Hosting | Docker Compose **web only** (no SQL service). VS Container Tools F5. Optional host Kestrel. IIS in-process remains an alternate host. |
| Config | `appsettings.json` + `.env` / environment variables (`Plex__Token`). User files live under `Data:Root` (default `./data`). |

## Key decisions

- **Visual Studio first:** repo-root `.sln` + `docker-compose.dcproj`. Open in VS 2022 17.14+ / VS 2026, set Docker Compose as startup, F5.
- **Runs in a container:** multi-stage `Dockerfile` (Node webpack → `sdk:10.0` → `aspnet:10.0`). Compose starts **only the web** container. Named volume `plexmgmt-data` → `/app/data`. Plex stays on the LAN/host (`host.docker.internal:32400`).
- **No SQL Server, LocalDB, SQLite, or EF Core.** Plex is the media catalog. App state is two files.
- **Simple login fields:** `Username`, `Password`, `FullName`, `Email`. No roles table. Every signed-in operator may use the app; deletes still require `Features:EnableDelete`.
- **Password hashing:** PBKDF2 via `Microsoft.AspNetCore.Cryptography.KeyDerivation` (shared framework). No Identity packages.
- **Cookie:** `AddAuthentication().AddCookie`. Claims: username, full name, email. `/api` 401/403 JSON (no login 302 on `fetch`).
- **Seed:** if `users.json` is empty and `Seed:*` is set, create one operator. Extra users / password resets via `PlexManagement.Tools` writing the same JSON file (`add-user --user --password --full-name --email`). No `/Admin/Users` page in v1.
- **Audit:** append-only `audit.jsonl`. Username (not a database id) on each row.
- **C# `IHttpClientFactory`** to PMS. Token server-side only.
- **Delete = Plex DELETE** (files on the Plex host when “Allow media deletion” is on). Leaf items only. `EnableDelete=false` until a junk-file rehearsal.

## PR train (11 incremental PRs)

1. **Solution skeleton** — `net10.0` projects, webpack, `.sln`, Dockerfile, Compose **web-only** + data volume
2. **Simple cookie login** — file user store, PBKDF2, login form (username/password), 401/403 JSON for `/api`, Tools `add-user` / `reset-password`
3. **`IPlexClient` + `/api/status`**
4. **Dashboard** React page
5. **Movies** list
6. **TV** shows / seasons / episodes
7. **Media file inspector** + SSRF-safe thumb
8. **Audit log** (read `audit.jsonl`)
9. **Confirmed item/version delete** (`EnableDelete=false`)
10. **Empty trash**
11. **Hardening** — headers, log redaction, volume/backup runbook, healthcheck

Production deletes stay off until PR-09 is rehearsed on junk files.

## Resolved open questions

1. **Operators:** v1 seeds one admin into `users.json`. Extra users / password resets are `PlexManagement.Tools`. No `/Admin/Users` page in v1.
2. **Plex connectivity:** local PMS at `http://ip-or-hostname:32400` with that server’s `X-Plex-Token`.
3. **Runtime:** **.NET 10 + ASP.NET Core 10 MVC**.
4. **Visual Studio + container:** `.sln` opens in VS; F5 Compose runs the **web** container (no SQL).
5. **Persistence (2026-11-21):** no database. Users + audit as files. Simple login: username, password, full name, email.
