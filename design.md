# RKL Plex Management — Design Document

| Field | Value |
| --- | --- |
| **Title** | RKL Plex Management — ASP.NET Core 10 MVC + React operator console |
| **Author** | TBD |
| **Date** | 2026-11-21 |
| **Status** | Draft |
| **Version** | 2.2 |
| **Workspace** | `D:\Workspace\RKLSoftware\RKLSoftware.PlexManagement` |
| **Target stack** | .NET 10 (`net10.0`), ASP.NET Core 10 MVC, C# 14, React (per-page bundles), Visual Studio solution, Docker Compose (web only), file persistence (no SQL, no Identity) |

This document is the implementation contract for a greenfield Visual Studio solution. The repo is empty; the solution, project layout, `Program.cs`, controllers, Plex client, and React entry points described here are the intended first implementation, not a retrofit of the abandoned .NET Framework 4.8 / MVC 5 plan.

**Version 2.0** retargeted the stack to ASP.NET Core 11 on .NET 11. **Version 2.1** required Visual Studio + a container. **Version 2.2** removes SQL Server and ASP.NET Identity. Operators and audit persist as files. Login is a simple username/password form; each operator has username, password, full name, and email.

An engineer who has never seen the Framework version can implement from this document alone. Do not copy MVC 5 / OWIN / Autofac.Mvc5 / `Web.config` / `JsonNetModelBinder` constructs.

---

## Overview

Plex Media Server (PMS) already owns the media catalog. Operators still need a small, authenticated, in-house console to inspect libraries and remove bad items (wrong rip, duplicate version, broken file) without using Plex Web and without putting the PMS token in a browser.

**RKL Plex Management** is a private ASP.NET Core 11 MVC website on **.NET 11**. Each page is a Razor view that mounts one React bundle. Primary navigation is HTTP routes (MVC controllers), not `react-router`. The server talks to a **single local** PMS instance (`Plex:BaseUrl`, typically `http://127.0.0.1:32400` or `http://lan-hostname:32400`) with `IHttpClientFactory` and the PMS HTTP API, authenticating with the server `X-Plex-Token` — not a plex.tv browser login. The browser never receives `X-Plex-Token`. Listing, drill-down, and file inspection are read-only against Plex. Delete is a separate, confirmed, audited mutation that goes through PMS (Plex deletes files on disk when “Allow media deletion” is enabled). Application users live in `data/users.json`. The delete audit trail is append-only `data/audit.jsonl`. There is **no database** (no SQL Server, LocalDB, SQLite, or EF Core) and **no ASP.NET Identity**. We do **not** duplicate the Plex catalog on disk.

---

## Background & Motivation

### Current state

The workspace is greenfield. Operators today use Plex Web / Plex apps against the server. That is fine for watching; it is a poor maintenance tool:

- Plex Web is built for end users, not for inspecting container/codec/path details at scale.
- Accidental deletes in Plex Web are easy if “Allow media deletion” is on; there is no operator audit trail tied to *our* staff identities.
- Putting a PMS token into scripts, browser extensions, or ad-hoc tools leaks it into history, logs, and machines that should not have it.

### Pain points this product addresses

1. **Inspect** movies and TV (show → season → episode) from one internal site.
2. **See file truth**: path on the *Plex host*, size, container, codecs, resolution, duration, library, rating keys.
3. **Delete safely**: explicit confirmation, no bulk delete in v1, server-side authorization, audit row for every attempt.
4. **Keep the token on the server**: the React app calls same-origin MVC JSON endpoints only.

### Why this stack

The user retargeted the plan to the **latest** ASP.NET MVC on .NET: **ASP.NET Core 11 MVC on .NET 11** (released 10 Nov 2026, STS, support through 14 Nov 2028). C# only. React JS **per page**: each page is another MVC view/controller. MVC provides cookie auth, antiforgery, and page routing that operators already understand (one URL per screen). React is used for the interactive tables/modals on each page. This is not a SPA-first app and not a second media database.

.NET 10 is the current LTS and shares the same EOS date (14 Nov 2028). We follow the user’s “latest” request → **.NET 11**. Moving to `net10.0` later is a TFM change only.

---

## Goals & Non-Goals

### Goals (v1)

- Authenticated operators can sign in with a **simple local account**: username, password, full name, email (not a Plex viewer account, not ASP.NET Identity). v1 seeds **one** admin into `users.json`; extra operators and password resets are a console command that writes the same file, not a web UI.
- The app connects to **one local** PMS instance configured in `appsettings.json` / user-secrets / environment (`Plex:BaseUrl` = `http://ip-or-hostname:32400`, `Plex:Token` = that server’s `X-Plex-Token`).
- List all **movie** library items (paged, filterable by title).
- List all **TV show** library items; drill into seasons and episodes.
- View file/technical info for a movie or episode (and, read-only, for a show/season summary) in a **File info** modal from the details **View File Info** button or the poster overflow menu. Video / Audio / Subtitles use the Plex gold labeled rows; file paths stay in the modal (Plex host paths).
- Delete a **movie** or TV **episode** (or one media version of either) via the PMS API, with a clear distinction between “Plex will delete the file(s) on disk” and “metadata cleanup after files are already gone” (empty trash).
- Confirmation UX that is fail-closed: default action is cancel; delete is disabled until the operator types the **confirmation display string** shown in the modal.
- Audit trail of every delete and empty-trash attempt (success and failure).
- Plex token used only server-side, header-only, never logged, never sent to the browser.
- A Visual Studio 2022 17.14+ or VS 2026 **solution** a C# developer can **Open** (`.sln` at repo root, SDK-style projects, Docker Compose project). F5 with the Docker Compose startup project runs the site **inside a container**.
- The web app **runs in a container** (multi-stage Dockerfile + `docker-compose.yml` for **web only**, data volume for JSON files). `docker compose up --build` is the CLI equivalent of VS F5 Compose. No SQL container.

### Non-goals (v1)

- Plex *end-user* identity, Plex Home users, or watching/transcoding media in this app.
- Multiple PMS instances, server discovery, plex.tv cloud login from the browser, **plex.direct** URLs, or a skip-certificate-validation switch.
- An `/Admin/Users` page, in-app `Account/ChangePassword`, or any operator-management UI. Extra users and password resets are `RKLSoftware.PlexManagement.Tools` writing `users.json` only.
- SQL Server, LocalDB, SQLite, EF Core, or ASP.NET Identity.
- Music, photos, playlists, collections, DVR, or live TV.
- Editing metadata, match/fix match, collections, or posters (except optional poster **proxy** for display).
- A local catalog that mirrors Plex (no movies file or table).
- Bulk delete, scheduled delete, or delete-by-query.
- **Show-level or season-level delete.** v1 deletes only leaf items (movie, episode) and individual media versions. Deleting a show would require walking every episode’s parts for truthful file counts/sizes and is easy to get catastrophically wrong.
- The app process deleting files with `System.IO.File.Delete`. Kestrel/IIS often cannot see PMS storage; Plex owns the disk.
- Mobile-first PWA, Next.js, SPA router (`react-router` as primary nav), or a public internet product.
- Changing PMS settings (including “Allow media deletion”) from this app.
- Python, Django, Flask, or any non-C# backend.

---

## Key Decisions

| Decision | Choice | Rationale |
| --- | --- | --- |
| Runtime | **.NET 11** (`net11.0`), ASP.NET Core 11 MVC, C# 15 | User asked for the latest ASP.NET MVC / .NET. No EF Core. |
| Visual Studio | Repo-root `RKLSoftware.PlexManagement.sln` + `docker-compose.dcproj`. Open in VS 2022 17.14+ or VS 2026. Docker Compose is the **default startup project**. | User requirement: the project can be opened in Visual Studio. |
| Hosting (required) | Docker Compose: **web only** (Kestrel in `mcr.microsoft.com/dotnet/aspnet:11.0`). Volume `/app/data` for JSON files. Multi-stage Dockerfile. | User requirement: run inside a container. No SQL service. |
| Hosting (inner loop, optional) | VS / `dotnet run` Kestrel on the host (`launchSettings.json` profile `http`) + `./data` on the working directory | Faster UI iteration without rebuilding the image. |
| Hosting (prod, alternate) | IIS **in-process** (ANCM / AspNetCoreModuleV2) remains supported. App pool **No Managed Code**. Generated `web.config` is hosting only. | Windows shop that is not on Docker. Compose is the primary documented deploy. |
| Plex from a container | `Plex:BaseUrl` = `http://host.docker.internal:32400` in Compose. Extra host `host.docker.internal:host-gateway` for Linux Docker. PMS is **not** a Compose service. | PMS is a local instance on the developer/server machine. The container must reach the host’s port 32400. |
| UI composition | MVC route → Razor view → one React mount per page | Primary navigation is HTTP routes, not a client router. Webpack multi-entry bundles to `wwwroot/dist`. |
| App auth | Cookie authentication + `IOperatorStore` (JSON file). Fields: **Username, Password, FullName, Email**. | User asked for a simple login, no Identity, no database. |
| Cookie | `Cookie.Name = ".RklPlexMgmt.Auth"`, `HttpOnly`, `Path=/`, `SameSite=Lax`, `SecurePolicy` from `Auth:CookieSecureAlways`, 8h sliding | HTTPS in production. Lax is enough for same-site POSTs from our origin. |
| JSON `/api` authz | `CookieAuthenticationEvents.OnRedirectToLogin` / `OnRedirectToAccessDenied`: if path starts with `/api`, write **401/403 JSON** and do **not** set `Location`. Pages still 302 to `/Account/Login`. | Stock cookie auth 302s; `fetch` would parse HTML. Every signed-in user is an operator; delete still needs `EnableDelete`. |
| Authorization default | `FallbackPolicy = RequireAuthenticatedUser()`. `[AllowAnonymous]` only on Login GET/POST. | Every action requires a cookie unless marked anonymous. |
| DI | Built-in container. Singleton `IOperatorStore` / `IAuditStore` (file locks), `AddHttpClient<IPlexClient, PlexClient>`, `IOptions<PlexOptions>` / `IOptions<FeatureOptions>` / `IOptions<DataOptions>` | No Autofac. No DbContext. |
| Config | `appsettings.json` + Options pattern (`PlexOptions`, `FeatureOptions`). Dev: `dotnet user-secrets`. Prod: environment variables (`Plex__Token`). `ValidateOnStart` rejects `plex.direct` hosts. | Replaces `Web.config` / `NameValueSectionHandler` / `aspnet_regiis`. Token never committed. |
| Plex auth | Server-side `X-Plex-Token` from `PlexOptions.Token` | Token is the **local PMS** admin secret (not a plex.tv browser session). Never a query string, never a React env var, never a cookie. |
| Plex target | One **local** PMS: `Plex:BaseUrl` = `http://ip-or-hostname:32400`. No plex.direct. No `ServerCertificateCustomValidationCallback` bypass. | User decision: local instance on the LAN. Custom-CA / plex.direct HTTPS is out of v1. Default `SocketsHttpHandler` cert validation stays on if anyone uses `https://` to a normal host. |
| Extra operators | Console `RKLSoftware.PlexManagement.Tools` (`add-user --user --password --full-name --email`, `reset-password`) writing `users.json`. No `/Admin/Users` UI in v1. | Passwords must be hashed; do not hand-edit hashes. |
| Plex access | C# `HttpClient` wrapper (`IPlexClient`) via `IHttpClientFactory`, requesting JSON | One place for headers, pagination, timeouts, error mapping. No third-party Plex SDK. |
| Catalog storage | None. Plex is the source of truth | Avoids a second inventory. App files are only operators + audit. |
| Persistence | `data/users.json` + `data/audit.jsonl`. Docker volume. No SQL/SQLite/EF. | User: persist without a database. |
| JSON **browser** (MVC ↔ React) | System.Text.Json via `AddJsonOptions`: camelCase + `JsonStringEnumConverter` + ignore nulls. `[FromBody]` on mutating POSTs. **Do not** use `[ApiController]` (that would emit ProblemDetails). | Core binds JSON bodies natively. React sees `"mode": "MediaAndMetadata"`, not `1`. |
| JSON **Plex payloads** | **Separate** `JsonSerializerOptions` in `PlexClient`: case-sensitive property names, `[JsonPropertyName]`, `FlexibleStringJsonConverter` on id-like strings. Never assign those options to MVC. | PMS JSON is mixed-case (`ratingKey`, `Media`, `librarySectionID`). A global camelCase policy would break inbound PMS mapping. STJ does **not** coerce JSON numbers to `string` (Newtonsoft did); `Media.id` is often a number. |
| Newtonsoft | **Not used.** STJ throughout. | No leftover Json.NET unless a future PMS payload forces it — v1 does not. |
| Routing | `MapControllerRoute` for pages (pretty `/Shows/{id}` and `/Media/{id}` with reserved-action regex). `[Route("api/...")]` on JSON controllers. No conventional `api/{controller}`. | Pretty URLs must not map `/Shows/Index` to `id="Index"`. Attribute routes own `/api`. |
| Delete semantics | PMS `DELETE /library/metadata/{ratingKey}` deletes **library item and media files** when PMS “Allow media deletion” is on | That is what PMS actually does. We do not invent a “metadata-only DELETE” that Plex would reverse on the next scan. |
| Delete HTTP errors | Any non-2xx is failure. Map `400` / `403` / `500` to the same operator copy; log `PlexStatusCode`. Do **not** treat 403 as a documented contract. | Official docs list `200` and `400` (“could not be deleted”) more clearly than 403. Surface `allowMediaDeletion` from `GET /` instead of guessing from DELETE status. |
| Metadata-only cleanup | Optional `POST /library/sections/{id}/refresh` (GET fallback) then `PUT .../emptyTrash`, after files are already gone | Official PMS behavior for items whose files were removed outside Plex. Do not wait for scan completion. |
| Show-level delete | **Out of v1** | Truthful “N episodes / M files / X GB” needs paged `allLeaves`; inline that on confirm can exceed the delete timeout. Leaf-only deletes are safer. |
| Delete UX | Type-the-**display-string** modal; Cancel is default; no bulk delete | Destructive and often irreversible (Recycle Bin depends on the PMS host OS). Episode titles like “Pilot” are too weak alone. |
| CSRF (JSON) | Layout antiforgery token; React header `RequestVerificationToken`; `[ValidateAntiForgeryToken]` on mutating JSON POSTs; `AddAntiforgery(o => o.HeaderName = "RequestVerificationToken")`; result filter maps antiforgery failure on `/api` to **400 JSON** `{ "error": "csrf" }` | Built-in Core antiforgery. Default failure is HTML 400; `/api` clients must get JSON. |
| Feature flags | `FeatureOptions.EnableDelete` from `Features:EnableDelete`. Injected as `IOptions<FeatureOptions>` into `MediaDeleteService` and Razor `CanDelete`. **Not** a property of `PlexOptions`. | One function, one source. |
| Front-end language | TypeScript + React 18 | Typed DTOs shared conceptually with C# models; still compiled to per-page JS bundles. |
| npm / webpack root | `package.json` lives in `ClientApp/`; MSBuild `WorkingDirectory` is `ClientApp`; webpack `output.path` is `../wwwroot/dist` | Otherwise `npm ci` does not find `package.json` and F5 serves blank mounts. |
| Password hash | PBKDF2-HMAC-SHA256 via `KeyDerivation.Pbkdf2` (100_000 iterations, 16-byte salt, 32-byte subkey). Stored as `iterations.saltB64.hashB64`. | Shared framework. No `Microsoft.AspNetCore.Identity` package. |
| Feature flag default | `Features:EnableDelete` = `false` in committed `appsettings.json` | Fail closed until a junk-file rehearsal. |
| Cancellation | ASP.NET Core binds `CancellationToken` on actions. Pass it into services and `IPlexClient`. Per-call `CancelAfter` still wraps Plex sends. | Unlike MVC 5, Core fills `CancellationToken` from the request abort. |

---

## Proposed Design

### High-level architecture

```mermaid
flowchart LR
  subgraph Browser
    OP[Operator]
    RAZOR[Razor page shell]
    REACT[React page bundle]
  end

  subgraph Compose["Docker Compose — web only"]
    subgraph Host["web container — Kestrel / RKLSoftware.PlexManagement.Web"]
      AUTH[Cookie auth + IOperatorStore]
      MVC[MVC page controllers]
      API[MVC JSON API controllers]
      SVC[MediaDeleteService]
      PLEXC[IPlexClient]
    end
    subgraph Files["volume /app/data"]
      USERS[users.json]
      AUDIT[audit.jsonl]
    end
  end

  subgraph PMS["Plex Media Server :32400"]
    LIB["GET / , /library/sections, /metadata"]
    DISK[Media files on PMS host]
  end

  OP --> RAZOR --> REACT
  REACT -->|"same-origin fetch + cookie + CSRF"| AUTH
  RAZOR --> AUTH --> MVC
  AUTH --> API
  API --> SVC
  SVC --> PLEXC
  SVC --> AUDIT
  AUTH --> USERS
  PLEXC -->|"X-Plex-Token header only, host.docker.internal:32400"| LIB
  LIB --> DISK
```

**Trust boundary:** everything to the left of `IPlexClient` is the operator app. The token crosses only the server-to-PMS hop.

### Solution and project structure

Visual Studio 2022 17.14+ or Visual Studio 2026, plus the **.NET 11 SDK** and **Docker Desktop**. Solution file at the repo root. **All** C# projects are SDK-style `net11.0`. Opening the `.sln` in Visual Studio must restore, load, and F5 without a hand-written `.csproj` hack.

```
RKLSoftware.PlexManagement.sln
docker-compose.dcproj                # VS Container Tools startup project
docker-compose.yml
docker-compose.override.yml          # VS debug ports / Development env
Dockerfile                           # multi-stage: node → sdk:11.0 → aspnet:11.0
.dockerignore
.env.example                         # Plex__Token — copy to gitignored .env
.gitignore
global.json                          # rollForward, sdk 11.0.x
README.md
Directory.Build.props                # TargetFramework net11.0, Nullable enable, LangVersion latest
src/
  RKLSoftware.PlexManagement.Web/    # ASP.NET Core MVC host (Microsoft.NET.Sdk.Web)
    Program.cs
    appsettings.json
    appsettings.Development.json
    appsettings.Production.json
    appsettings.example.json         # committed, empty token
    Properties/launchSettings.json   # profiles: http, Docker, Docker Compose
    Controllers/
      Api/                           # JSON controllers ([Route("api/...")])
    Filters/                         # ApiExceptionFilter, JsonAntiforgeryFailureFilter
    Models/
    Views/
    wwwroot/
      dist/                          # webpack output (gitignored)
    ClientApp/                       # React/TS source + npm (not served directly)
      package.json
      webpack.config.js
      tsconfig.json
      src/pages/...
      src/shared/...
  RKLSoftware.PlexManagement.Core/
  RKLSoftware.PlexManagement.Plex/
  RKLSoftware.PlexManagement.Services/
  RKLSoftware.PlexManagement.Tools/  # net11.0 console: add-user / reset-password against users.json
tests/
  RKLSoftware.PlexManagement.Tests/
```

**Project names (exact):**

| Project | Type | Responsibility |
| --- | --- | --- |
| `RKLSoftware.PlexManagement.Web` | `Microsoft.NET.Sdk.Web`, `net11.0` | Host, Razor, `wwwroot`, cookie pipeline, controllers |
| `RKLSoftware.PlexManagement.Core` | Class library | DTOs, options, `OperatorUser`, exceptions, `IPlexClient`, `IMediaDeleteService`, `IOperatorStore`, `IAuditStore` |
| `RKLSoftware.PlexManagement.Plex` | Class library | `PlexClient` (`HttpClient`), PMS JSON DTOs, STJ options, pagination |
| `RKLSoftware.PlexManagement.Services` | Class library | File stores, PBKDF2 hasher, list/search facades, delete confirmation, audit append |
| `RKLSoftware.PlexManagement.Tools` | Console (`net11.0`) | `add-user` / `reset-password` against `users.json`. No web UI. |
| `RKLSoftware.PlexManagement.Tests` | xUnit | Client + service + WebApplicationFactory tests with a fake `HttpMessageHandler` and temp data dir |
| `docker-compose` | `docker-compose.dcproj` | Visual Studio Container Tools startup project. F5 builds the Dockerfile and starts **web** (data volume). |

`Directory.Build.props`:

```xml
<Project>
  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <LangVersion>latest</LangVersion>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
</Project>
```

`global.json`:

```json
{
  "sdk": {
    "version": "11.0.100",
    "rollForward": "latestFeature"
  }
}
```

**NuGet (PackageReference; framework reference `Microsoft.AspNetCore.App` is implicit on the Web SDK):**

**Web / Services**

- `Serilog.AspNetCore` + `Serilog.Sinks.File`
- **No** EF Core, **no** SQL client, **no** `Microsoft.AspNetCore.Identity*` packages (`KeyDerivation` is in the shared framework)

**Tests:** `xunit`, `Microsoft.AspNetCore.Mvc.Testing`, `Microsoft.AspNetCore.TestHost`, `Moq`, `FluentAssertions`.

**No** Autofac, **no** Newtonsoft.Json, **no** `Microsoft.AspNet.Mvc`, **no** OWIN packages.

**Front-end (npm, Web project only — not a backend runtime):** `react` 18, `react-dom` 18, `typescript`, `webpack` 5, `webpack-cli`, `ts-loader`, `css-loader`, `mini-css-extract-plugin`.

Web csproj includes a UserSecretsId and the webpack targets (see React section). `Program` is made public for `WebApplicationFactory`:

```csharp
public partial class Program { }
```

### Visual Studio + containers

**Open in Visual Studio:** double-click `RKLSoftware.PlexManagement.sln` (or File → Open → Project/Solution). Required workloads: **ASP.NET and web development** and **Container Tools** (Docker). Docker Desktop must be running. Set **docker-compose** as the startup project. F5:

1. VS builds the multi-stage `Dockerfile` (webpack in the Node stage, `dotnet publish` in the SDK stage).
2. Compose starts `sql` then `web`.
3. The browser opens the published port (override: `5088` in `docker-compose.override.yml`).

CLI equivalent (no VS): `docker compose up --build` from the repo root.

**Dockerfile (canonical, repo root — context is the repo so all `src/` projects restore):**

```dockerfile
# syntax=docker/dockerfile:1
FROM node:22-alpine AS client
WORKDIR /web/ClientApp
COPY src/RKLSoftware.PlexManagement.Web/ClientApp/package*.json ./
RUN npm ci
COPY src/RKLSoftware.PlexManagement.Web/ClientApp/ ./
RUN npm run build
# webpack output.path = ../wwwroot/dist → /web/wwwroot/dist

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY Directory.Build.props global.json ./
COPY src/ ./src/
COPY --from=client /web/wwwroot/dist/ ./src/RKLSoftware.PlexManagement.Web/wwwroot/dist/
RUN dotnet publish src/RKLSoftware.PlexManagement.Web/RKLSoftware.PlexManagement.Web.csproj \
    -c Release -o /app/publish --no-self-contained

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
WORKDIR /app
RUN adduser --disabled-password --gecos "" appuser
COPY --from=build /app/publish ./
USER appuser
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "RKLSoftware.PlexManagement.Web.dll"]
```

The Node stage writes `/web/wwwroot/dist` so the SDK stage does not need Node. Publish includes `wwwroot`.

**`docker-compose.yml`:**

```yaml
services:
  web:
    build:
      context: .
      dockerfile: Dockerfile
    ports:
      - "5088:8080"
    environment:
      ASPNETCORE_ENVIRONMENT: Production
      Data__Root: "/app/data"
      Plex__BaseUrl: "http://host.docker.internal:32400"
      Plex__Token: "${Plex__Token}"
      Features__EnableDelete: "false"
      Auth__CookieSecureAlways: "false"
    extra_hosts:
      - "host.docker.internal:host-gateway"
    volumes:
      - plexmgmt-data:/app/data

volumes:
  plexmgmt-data:
```

`docker-compose.override.yml` (committed; VS uses it for F5): `ASPNETCORE_ENVIRONMENT=Development`, `Auth__CookieSecureAlways=false`, bind port `5088:8080`. Do **not** put the Plex token in this file.

`.env` (gitignored) copied from `.env.example`:

```
Plex__Token=...
```

**`launchSettings.json` profiles:**

| Profile | Use |
| --- | --- |
| `http` | Optional host Kestrel (`http://localhost:5088`) + `./data` on disk. Does not satisfy the container requirement. |
| `Docker Compose` | Default. VS Container Tools; startup project `docker-compose`. |

**Plex reachability from the web container:** PMS listens on the **host** (`32400`). Windows Docker Desktop provides `host.docker.internal`. Linux engine needs `extra_hosts: host.docker.internal:host-gateway`. `PlexOptionsValidator` still rejects `plex.direct`. If PMS is bound only to `127.0.0.1`, it is not reachable from the container — bind PMS to the LAN IP or `0.0.0.0:32400` on a trusted network.

**Tools in Compose:** run on the host against the **same** `data` folder. For a running container: copy/edit is wrong (hashes). Mount or set `Data__Root` to a host bind in override for Tools, **or** `docker compose run --rm -v plexmgmt-data:/app/data --entrypoint dotnet web RKLSoftware.PlexManagement.Tools.dll add-user ...` if Tools is published into the web image. Preferred v1: bind-mount `./data` in override so host Tools and the container share `./data`.

**What is not containerized in v1:** Plex Media Server. Operators already run PMS on the machine or NAS.

### Configuration (Plex URL and token)

Token and PMS URL live under the `Plex` section so feature flags and seed keys are independent. Binding classes in Core:

```csharp
public sealed class PlexOptions
{
    public const string SectionName = "Plex";

    public string BaseUrl { get; set; } = "";
    public string Token { get; set; } = "";
    public string ClientIdentifier { get; set; } = "rkl-plex-management";
    public string ProductName { get; set; } = "RKL Plex Management";
    public int RequestTimeoutSeconds { get; set; } = 30;
    public int IdentityTimeoutSeconds { get; set; } = 8;
    public int DeleteTimeoutSeconds { get; set; } = 60;
    public int HttpClientCeilingSeconds { get; set; } = 90;
    public int PageSize { get; set; } = 50;
}

public sealed class FeatureOptions
{
    public const string SectionName = "Features";
    public bool EnableDelete { get; set; }
}

public sealed class AuthOptions
{
    public const string SectionName = "Auth";
    public bool CookieSecureAlways { get; set; }
}

public sealed class SeedOptions
{
    public const string SectionName = "Seed";
    public string Username { get; set; } = "admin";
    public string Password { get; set; } = "";
    public string FullName { get; set; } = "Administrator";
    public string Email { get; set; } = "admin@localhost";
}

public sealed class DataOptions
{
    public const string SectionName = "Data";
    public string Root { get; set; } = "data";
}
```

`appsettings.json` (committed; empty token; fail-closed delete):

```json
{
  "Data": {
    "Root": "data"
  },
  "Plex": {
    "BaseUrl": "http://127.0.0.1:32400",
    "Token": "",
    "ClientIdentifier": "rkl-plex-management",
    "ProductName": "RKL Plex Management",
    "RequestTimeoutSeconds": 30,
    "IdentityTimeoutSeconds": 8,
    "DeleteTimeoutSeconds": 60,
    "HttpClientCeilingSeconds": 90,
    "PageSize": 50
  },
  "Features": {
    "EnableDelete": false
  },
  "Auth": {
    "CookieSecureAlways": false
  },
  "Seed": {
    "Username": "admin",
    "Password": "",
    "FullName": "Administrator",
    "Email": "admin@localhost"
  },
  "Serilog": {
    "MinimumLevel": {
      "Default": "Information",
      "Override": {
        "Microsoft": "Warning",
        "Microsoft.AspNetCore": "Warning"
      }
    }
  }
}
```

`appsettings.Development.json`: `Data:Root` = `data`, `Auth:CookieSecureAlways` = `false`.

`appsettings.Production.json`:

```json
{
  "Data": {
    "Root": "/app/data"
  },
  "Auth": {
    "CookieSecureAlways": true
  },
  "Features": {
    "EnableDelete": false
  }
}
```

Production **token** is **not** in the JSON file. Set the process environment variable `Plex__Token` (IIS site → Configuration Editor / Environment Variables, or the machine env). Nested config uses double underscore.

Development token:

```
dotnet user-secrets init --project src/RKLSoftware.PlexManagement.Web
dotnet user-secrets set "Plex:Token" "<local-pms-token>" --project src/RKLSoftware.PlexManagement.Web
```

`appsettings.example.json` is committed with empty token, `Features:EnableDelete=false`, and `Auth:CookieSecureAlways=false`. `.gitignore` excludes `*.pfx`, `logs/`, `wwwroot/dist/`, `node_modules/`, `bin/`, `obj/`.

**`PlexOptions` validation** (`IValidateOptions<PlexOptions>`, `ValidateOnStart`):

- If `BaseUrl` is empty: success (dashboard shows `not_configured`). Do not fail the process for first-run.
- If `BaseUrl` is set: absolute URI, scheme `http` or `https`, no userinfo, path empty or `/`.
- Host must **not** contain `plex.direct` (case-insensitive). Fail start with: `Plex:BaseUrl must not use plex.direct hosts. Use http://ip-or-hostname:32400.`
- Do **not** install a custom `ServerCertificateCustomValidationCallback`. Default cert validation stays on.
- v1 expected value: `http://127.0.0.1:32400` or `http://<lan-hostname>:32400`.

Empty `Token` is allowed at start (dashboard `not_configured`).

Obtain the **local server** token per [Finding an authentication token (X-Plex-Token)](https://support.plex.tv/articles/204059436-finding-an-authentication-token-x-plex-token/). This is the PMS `X-Plex-Token` for the instance at `BaseUrl`, not a plex.tv browser login cookie. Send it as a **header**, never as a query string.

**Token handling rules:**

1. Read only on the server (`IOptions<PlexOptions>.Value.Token`).
2. Send only as HTTP header `X-Plex-Token` (never `?X-Plex-Token=` — query tokens land in IIS logs, proxy logs, and PMS request logs more visibly).
3. Never include in ViewBag, `data-*` attributes, JSON to the browser, exception messages, or Serilog properties.
4. Production: `Plex__Token` environment variable on the IIS site / process. Operators paste the token on the server; committed JSON is **not** the place for the real token.
5. Do not log `HttpRequestMessage.Headers`.

`FeatureOptions` is bound from `Features` and registered as `IOptions<FeatureOptions>` (singleton options monitor). Inject it into `MediaDeleteService`, empty-trash, and the Razor `CanDelete` helper. UI and API must read the **same** options instance.

### `Program.cs` (canonical pipeline)

This is the host. There is no `Startup.cs`, no OWIN, no `Global.asax`.

```csharp
var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((ctx, services, cfg) =>
    cfg.ReadFrom.Configuration(ctx.Configuration)
       .ReadFrom.Services(services)
       .Enrich.FromLogContext()
       .WriteTo.File(
           path: Path.Combine(builder.Environment.ContentRootPath, "logs", "plexmgmt-.log"),
           rollingInterval: RollingInterval.Day,
           retainedFileCountLimit: 14,
           fileSizeLimitBytes: 10 * 1024 * 1024));

builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add<ApiExceptionFilter>();
    options.Filters.Add<JsonAntiforgeryFailureFilter>();
})
.AddJsonOptions(options =>
{
    // Browser JSON only. Do not reuse for PlexClient.
    options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "RequestVerificationToken";
});

builder.Services.AddOptions<DataOptions>()
    .BindConfiguration(DataOptions.SectionName)
    .ValidateOnStart();
builder.Services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
builder.Services.AddSingleton<IOperatorStore, JsonFileOperatorStore>();
builder.Services.AddSingleton<IAuditStore, JsonlFileAuditStore>();

var cookieSecureAlways = builder.Configuration.GetValue("Auth:CookieSecureAlways", false);

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/LogOff";
        options.AccessDeniedPath = "/Account/Login";
        options.Cookie.Name = ".RklPlexMgmt.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.Path = "/";
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = cookieSecureAlways
            ? CookieSecurePolicy.Always
            : CookieSecurePolicy.SameAsRequest;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Events = new CookieAuthenticationEvents
        {
            OnRedirectToLogin = context => WriteApiAuthJson(context, StatusCodes.Status401Unauthorized, "unauthenticated"),
            OnRedirectToAccessDenied = context => WriteApiAuthJson(context, StatusCodes.Status403Forbidden, "forbidden")
        };
    });

static Task WriteApiAuthJson(RedirectContext<CookieAuthenticationOptions> context, int status, string error)
{
    if (context.Request.Path.StartsWithSegments("/api"))
    {
        context.Response.StatusCode = status;
        context.Response.Headers.Location = string.Empty;
        return context.Response.WriteAsJsonAsync(new { error });
    }

    context.Response.Redirect(context.RedirectUri);
    return Task.CompletedTask;
}

builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

builder.Services.AddOptions<PlexOptions>()
    .BindConfiguration(PlexOptions.SectionName)
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<PlexOptions>, PlexOptionsValidator>();

builder.Services.AddOptions<FeatureOptions>()
    .BindConfiguration(FeatureOptions.SectionName)
    .ValidateOnStart();
builder.Services.AddOptions<SeedOptions>()
    .BindConfiguration(SeedOptions.SectionName);

builder.Services.AddHttpClient<IPlexClient, PlexClient>((sp, client) =>
{
    var opt = sp.GetRequiredService<IOptions<PlexOptions>>().Value;
    if (Uri.TryCreate(opt.BaseUrl, UriKind.Absolute, out var uri))
        client.BaseAddress = EnsureTrailingSlash(uri);
    client.Timeout = TimeSpan.FromSeconds(Math.Max(1, opt.HttpClientCeilingSeconds));
    client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
})
.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
{
    // Default cert validation. Do not set ServerCertificateCustomValidationCallback.
});

builder.Services.AddScoped<IMediaDeleteService, MediaDeleteService>();
builder.Services.AddScoped<IAuditService, AuditService>();

builder.Services.AddHsts(options => options.MaxAge = TimeSpan.FromDays(365));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "ShowSeason",
    pattern: "Shows/{showKey}/Season/{seasonKey}",
    defaults: new { controller = "Shows", action = "Season" });

const string notReserved = @"^(?i)(?!index$|details$|season$|create$|edit$|delete$)[^/]+$";

app.MapControllerRoute(
    name: "ShowDetails",
    pattern: "Shows/{id}",
    defaults: new { controller = "Shows", action = "Details" },
    constraints: new { id = new RegexRouteConstraint(notReserved) });

app.MapControllerRoute(
    name: "MediaDetails",
    pattern: "Media/{id}",
    defaults: new { controller = "Media", action = "Details" },
    constraints: new { id = new RegexRouteConstraint(notReserved) });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

await using (var scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<IOperatorStore>().EnsureSeededAsync();
}

app.Run();

public partial class Program { }
```

**Pipeline order is load-bearing:** `UseRouting` → `UseAuthentication` → `UseAuthorization` → endpoints. Static files before auth so `/dist/*.js` can load on the login page (login itself does not need React). Login view does not mount a React bundle.

Do **not** enable session. The auth cookie is enough.

### Authentication model

Users of this site are **operators**, not Plex viewers. PMS token authenticates *the app* to Plex. Cookie auth authenticates *the human* to the app.

**Choice: cookie authentication + JSON file user store.** No ASP.NET Identity, no roles table, no EF Core.

Each operator has exactly these fields:

| Field | Stored | Login form |
| --- | --- | --- |
| `Username` | yes (unique, case-insensitive) | yes |
| `Password` | PBKDF2 hash + salt only | yes (plaintext never persisted) |
| `FullName` | yes | no (set at seed / Tools) |
| `Email` | yes | no (set at seed / Tools) |

```csharp
public sealed class OperatorUser
{
    public string Username { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = ""; // iterations.salt.hash
    public int FailedAttempts { get; set; }
    public DateTimeOffset? LockoutUntilUtc { get; set; }
}
```

`users.json`:

```json
{ "users": [ { "username": "admin", "fullName": "Administrator", "email": "admin@localhost", "passwordHash": "100000.xxxx.yyyy", "failedAttempts": 0, "lockoutUntilUtc": null } ] }
```

`IOperatorStore` is a singleton. Reads/writes with `SemaphoreSlim` + atomic temp-file replace (`users.json.tmp` then `File.Replace`). Directory is `IOptions<DataOptions>.Root` (created on first write).

`IPasswordHasher` uses `KeyDerivation.Pbkdf2` (HMAC-SHA256, 100_000 iterations, 16-byte salt, 32-byte subkey). Verify is constant-time (`CryptographicOperations.FixedTimeEquals`).

Lockout: 5 failed attempts → 15 minutes. Stored on the user record in the JSON file.

`AccountController` is constructor-injected (`IOperatorStore`, `IPasswordHasher`). Login POST: look up username, reject if locked, verify hash, reset failures, then `HttpContext.SignInAsync` with claims:

- `ClaimTypes.NameIdentifier` = username
- `ClaimTypes.Name` = username
- `ClaimTypes.GivenName` = full name
- `ClaimTypes.Email` = email

Login view model: `Username`, `Password` only. Full name and email are not collected at login.

**PR-02 smoke test:** GET `/Account/Login` is 200 anonymous; GET `/` is 302 to login; after sign-in, GET `/` is 200. Wrong password increments `failedAttempts` in `users.json`.

Every **authenticated** user may view the app and (when `EnableDelete` is true) delete. There is no `PlexOperator` role.

v1 seeds **one** operator on first run if `users.json` is missing or `users` is empty, using `Seed:Username` / `Seed:Password` / `Seed:FullName` / `Seed:Email`. If `Seed:Password` is empty, skip seed and show a setup note on `/Account/Login` (do not hard-code a default password in source).

There is **no** `Account/ChangePassword` action and **no** `/Admin/Users` page in v1. After seed:

- Reset the admin password and add further operators with `RKLSoftware.PlexManagement.Tools`. Then clear `Seed:Password` from config.
- Tools hashes the password; operators must not paste plaintext into `users.json`.

**Operator console (`RKLSoftware.PlexManagement.Tools`)** — `net11.0` console, same `Data:Root` and hasher as the web app:

```
dotnet run --project src/RKLSoftware.PlexManagement.Tools -- add-user --user alice --password <new> --full-name "Alice Example" --email alice@local
dotnet run --project src/RKLSoftware.PlexManagement.Tools -- reset-password --user admin --password <new>
```

**Authorization**

- `FallbackPolicy` requires authenticated user.
- `[AllowAnonymous]` only on `AccountController.Login` (GET/POST).
- Mutating JSON actions: `[Authorize]` + `EnableDelete`. Cookie events turn challenge/forbid on `/api` into 401/403 JSON with **no** `Location` header.
- Unauthenticated POST → 401 JSON, not 302.

Do **not** invent a `JsonAwareAuthorizeAttribute`. Cookie events replace that MVC 5 filter.

### MVC pages vs JSON API

Primary navigation is MVC. React never owns the URL scheme.

JSON API controllers inherit `ControllerBase`, live under `Controllers/Api/`, and use `[Route("api/...")]`. They do **not** use `[ApiController]` (automatic ProblemDetails would change the `{ "error": "..." }` contract). Page controllers inherit `Controller`.

#### Page and JSON routes (canonical)

| Method | Route | Controller action | Auth | Returns |
| --- | --- | --- | --- | --- |
| GET | `/Account/Login` | `AccountController.Login` | Anonymous | Razor |
| POST | `/Account/Login` | `AccountController.Login` | Anonymous + `[ValidateAntiForgeryToken]` | Redirect |
| POST | `/Account/LogOff` | `AccountController.LogOff` | Cookie + `[ValidateAntiForgeryToken]` | Redirect |
| GET | `/` | `HomeController.Index` | Cookie | Razor + `dashboard` bundle |
| GET | `/Movies` | `MoviesController.Index` | Cookie | Razor + `movies` bundle |
| GET | `/Shows` | `ShowsController.Index` | Cookie | Razor + `shows` bundle |
| GET | `/Shows/{id}` | `ShowsController.Details` | Cookie | Razor + `showDetail` bundle |
| GET | `/Shows/{showKey}/Season/{seasonKey}` | `ShowsController.Season` | Cookie | Razor + `seasonDetail` bundle |
| GET | `/Media/{id}` | `MediaController.Details` | Cookie | Razor + `mediaDetail` bundle |
| GET | `/Audit` | `AuditController.Index` | Cookie | Razor + `audit` bundle |
| GET | `/api/status` | `StatusApiController.Get` | Cookie | JSON |
| GET | `/api/libraries` | `LibrariesApiController.Get` | Cookie | JSON |
| POST | `/api/libraries/{sectionKey}/empty-trash` | `LibrariesApiController.EmptyTrash` | Operator + `[ValidateAntiForgeryToken]` | JSON |
| GET | `/api/movies` | `MoviesApiController.Get` | Cookie | JSON |
| GET | `/api/shows` | `ShowsApiController.Get` | Cookie | JSON |
| GET | `/api/metadata/{ratingKey}` | `MetadataApiController.Get` | Cookie | JSON |
| GET | `/api/metadata/{ratingKey}/children` | `MetadataApiController.Children` | Cookie | JSON |
| GET | `/api/metadata/{ratingKey}/thumb` | `MetadataApiController.Thumb` | Cookie | image stream |
| POST | `/api/metadata/{ratingKey}/delete` | `MetadataApiController.Delete` | Operator + `[ValidateAntiForgeryToken]` | JSON |
| GET | `/api/audit` | `AuditApiController.Get` | Cookie | JSON |
| POST | `/api/csrf-smoke` | `CsrfSmokeApiController.Post` | Cookie + `[ValidateAntiForgeryToken]` | JSON (dev/test only; 404 in Production) |

#### URL → action (routing tests must cover this table)

| URL | Controller | Action | `id` / extras |
| --- | --- | --- | --- |
| `/` | `Home` | `Index` | |
| `/Movies` | `Movies` | `Index` | |
| `/Shows` | `Shows` | `Index` | |
| `/Shows/Index` | `Shows` | `Index` | default route |
| `/Shows/123` | `Shows` | `Details` | `id=123` |
| `/Shows/abc-xyz` | `Shows` | `Details` | `id=abc-xyz` |
| `/Shows/5/Season/12` | `Shows` | `Season` | `showKey=5`, `seasonKey=12` |
| `/Media/123` | `Media` | `Details` | `id=123` |
| `/Audit` | `Audit` | `Index` | |
| `/api/movies` | `MoviesApi` | `Get` | attribute route |
| `/api/metadata/1416/delete` | `MetadataApi` | `Delete` | attribute route |

Use `WebApplicationFactory` + `HttpClient` (or `EndpointDataSource`) for routing tests. There is no `RouteCollection.GetRouteData`.

#### Attribute routes on JSON controllers (exact)

```csharp
[Route("api/status")]
public sealed class StatusApiController : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) { /* ... */ }
}

[Route("api/libraries")]
public sealed class LibrariesApiController : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct) { /* ... */ }

    [HttpPost("{sectionKey}/empty-trash")]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EmptyTrash(
        string sectionKey,
        [FromBody] EmptyTrashRequest request,
        CancellationToken ct) { /* ... */ }
}

[Route("api/movies")]
public sealed class MoviesApiController : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(
        string sectionKey, int start = 0, int size = 50, string? q = null, CancellationToken ct = default) { /* ... */ }
}

[Route("api/shows")]
public sealed class ShowsApiController : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(
        string sectionKey, int start = 0, int size = 50, string? q = null, CancellationToken ct = default) { /* ... */ }
}

[Route("api/metadata")]
public sealed class MetadataApiController : ControllerBase
{
    [HttpGet("{ratingKey}/children")]
    public async Task<IActionResult> Children(string ratingKey, int start = 0, int size = 50, CancellationToken ct = default) { /* ... */ }

    [HttpGet("{ratingKey}/thumb")]
    public async Task<IActionResult> Thumb(string ratingKey, CancellationToken ct) { /* ... */ }

    [HttpPost("{ratingKey}/delete")]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(
        string ratingKey,
        [FromBody] DeleteMediaRequest request,
        CancellationToken ct) { /* ... */ }

    [HttpGet("{ratingKey}")]
    public async Task<IActionResult> Get(string ratingKey, CancellationToken ct) { /* ... */ }
}

[Route("api/audit")]
public sealed class AuditApiController : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(int start = 0, int size = 50, CancellationToken ct = default) { /* ... */ }
}

[Route("api/csrf-smoke")]
public sealed class CsrfSmokeApiController : ControllerBase
{
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Post()
    {
        if (!HttpContext.RequestServices.GetRequiredService<IHostEnvironment>().IsDevelopment())
            return NotFound();
        return new JsonResult(new { ok = true });
    }
}
```

If `[FromBody] DeleteMediaRequest request` is null (empty body / wrong content type), return 400 `{ "error": "invalid_body" }` before calling the service.

Return `new JsonResult(dto)` / `Ok(dto)` — MVC `AddJsonOptions` camelCases. Never return a PMS envelope type to the browser.

### JSON serialization (two isolated option sets)

**Browser (MVC):** configured in `AddJsonOptions` — camelCase, `JsonStringEnumConverter`, ignore nulls.

**Plex (`PlexClient` only):**

```csharp
internal static class PlexJson
{
    public static JsonSerializerOptions Options { get; } = Create();

    private static JsonSerializerOptions Create()
    {
        var o = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = false,
            PropertyNamingPolicy = null,
            DefaultIgnoreCondition = JsonIgnoreCondition.Never,
            NumberHandling = JsonNumberHandling.AllowReadingFromString
        };
        o.Converters.Add(new FlexibleStringJsonConverter());
        return o;
    }
}

/// <summary>
/// STJ does not coerce JSON numbers to string. PMS Media.id / Part.id / ratingKey
/// are often numbers. Newtonsoft did this implicitly; we must be explicit.
/// </summary>
public sealed class FlexibleStringJsonConverter : JsonConverter<string>
{
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => reader.TokenType switch
        {
            JsonTokenType.String => reader.GetString(),
            JsonTokenType.Number when reader.TryGetInt64(out var l) => l.ToString(),
            JsonTokenType.Number => reader.GetDouble().ToString(CultureInfo.InvariantCulture),
            JsonTokenType.True => "true",
            JsonTokenType.False => "false",
            JsonTokenType.Null => null,
            _ => throw new JsonException($"Cannot convert {reader.TokenType} to string.")
        };

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
        => writer.WriteStringValue(value);
}
```

Apply `[JsonConverter(typeof(FlexibleStringJsonConverter))]` on PMS id-like string properties (`id`, `ratingKey`, `key`, `parentRatingKey`, `grandparentRatingKey`) **in addition to** the options-level converter if the options-level converter is registered for `string` globally in `PlexJson.Options`. Prefer **property-level** converters for ids and do **not** register `FlexibleStringJsonConverter` globally on `string` if that would stringify every JSON string field twice — property-level is enough and safer. Tests must deserialize `{ "id": 12345 }` into `PlexMedia.Id == "12345"`.

Do **not** call `JsonSerializer.Serialize` of Plex types with MVC’s camelCase options. Do **not** set a process-wide `JsonSerializerOptions` default.

### CSRF / antiforgery (one recipe)

`AddAntiforgery(o => o.HeaderName = "RequestVerificationToken")` is in `Program.cs`.

`Views/Shared/_Layout.cshtml` (inside `<body>`, once):

```html
@Html.AntiForgeryToken()
<script src="~/dist/vendor.js"></script>
@RenderSection("scripts", required: false)
```

(`@Html.AntiForgeryToken()` still emits `input[name="__RequestVerificationToken"]` in ASP.NET Core MVC.)

React `shared/csrf.ts`:

```ts
export function antiForgeryHeaders(): HeadersInit {
  const input = document.querySelector('input[name="__RequestVerificationToken"]') as HTMLInputElement | null;
  const token = input ? input.value : '';
  return { RequestVerificationToken: token };
}
```

POSTs send `credentials: 'same-origin'`, `Content-Type: application/json`, and that header (**request token only** in the named header; the cookie is sent automatically).

Mutating JSON actions use `[ValidateAntiForgeryToken]`. Login / LogOff Razor POSTs use the same attribute (form field + cookie). Do not mix a custom header recipe on the login form.

Default antiforgery failure is an HTML 400. Convert `/api` failures to JSON with an always-run result filter:

```csharp
public sealed class JsonAntiforgeryFailureFilter : IAlwaysRunResultFilter
{
    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (context.Result is IAntiforgeryValidationFailedResult
            && context.HttpContext.Request.Path.StartsWithSegments("/api"))
        {
            context.Result = new JsonResult(new { error = "csrf" })
            {
                StatusCode = StatusCodes.Status400BadRequest
            };
        }
    }

    public void OnResultExecuted(ResultExecutedContext context) { }
}
```

**Required test:** POST `/api/csrf-smoke` without the header → **400 JSON** `{ "error": "csrf" }`, not HTML. Login’s form POST still validates the hidden field.

### React integration

Not a SPA. Each Razor view:

1. Renders layout (nav: Home, Movies, Shows, Audit; top-bar activity popout; user name, Log off).
2. Places a single mount node with **non-secret** bootstrap data.
3. Includes that page’s webpack bundle. **`vendor.js` is in `_Layout.cshtml`**, not copied into every view.

#### Webpack (`ClientApp/webpack.config.js`)

`package.json`, `webpack.config.js`, and `tsconfig.json` live under **`ClientApp/`**. Webpack writes to the Web project’s `wwwroot/dist/` folder:

```js
const path = require('path');

module.exports = {
  context: __dirname,
  entry: {
    dashboard: './src/pages/dashboard/index.tsx',
    activity: './src/pages/activityPopout/index.tsx',
    activityPage: './src/pages/activity/index.tsx',
    movies: './src/pages/movies/index.tsx',
    shows: './src/pages/shows/index.tsx',
    showDetail: './src/pages/showDetail/index.tsx',
    seasonDetail: './src/pages/seasonDetail/index.tsx',
    mediaDetail: './src/pages/mediaDetail/index.tsx',
    audit: './src/pages/audit/index.tsx'
  },
  output: {
    path: path.resolve(__dirname, '..', 'wwwroot', 'dist'),
    filename: '[name].js',
    publicPath: '/dist/'
  },
  optimization: {
    splitChunks: {
      cacheGroups: {
        vendor: {
          test: /[\\/]node_modules[\\/]/,
          name: 'vendor',
          chunks: 'all'
        }
      }
    }
  }
  // module.rules: ts-loader, css-loader, MiniCssExtractPlugin ...
};
```

| Entry | Output | Mount node | Page |
| --- | --- | --- | --- |
| `src/pages/dashboard/index.tsx` | `wwwroot/dist/dashboard.js` | `#react-dashboard` | `/` |
| `src/pages/activityPopout/index.tsx` | `wwwroot/dist/activity.js` | `#react-activity` | layout (signed-in) |
| `src/pages/activity/index.tsx` | `wwwroot/dist/activityPage.js` | `#react-activity-page` | `/Activity` |
| `src/pages/movies/index.tsx` | `wwwroot/dist/movies.js` | `#react-movies` | `/Movies` |
| `src/pages/shows/index.tsx` | `wwwroot/dist/shows.js` | `#react-shows` | `/Shows` |
| `src/pages/showDetail/index.tsx` | `wwwroot/dist/showDetail.js` | `#react-show-detail` | `/Shows/{id}` |
| `src/pages/seasonDetail/index.tsx` | `wwwroot/dist/seasonDetail.js` | `#react-season-detail` | season URL |
| `src/pages/mediaDetail/index.tsx` | `wwwroot/dist/mediaDetail.js` | `#react-media-detail` | `/Media/{id}` |
| `src/pages/audit/index.tsx` | `wwwroot/dist/audit.js` | `#react-audit` | `/Audit` |

Example Razor (`Views/Media/Details.cshtml`) — **page bundle only**; vendor is already in the layout:

```html
<div id="react-media-detail"
     data-rating-key="@Model.RatingKey"
     data-can-delete="@Model.CanDelete.ToString().ToLowerInvariant()"
     data-allow-media-deletion="@Model.AllowMediaDeletion.ToString().ToLowerInvariant()"></div>
@section scripts {
    <script src="~/dist/mediaDetail.js"></script>
}
```

Bootstrap: `document.getElementById('react-media-detail').dataset.ratingKey`. **Never** put `Plex:Token` or `Plex:BaseUrl` in `data-*`.

MSBuild (web `.csproj`) — WorkingDirectory is **ClientApp**:

```xml
<PropertyGroup>
  <ClientAppDir>$(MSBuildProjectDirectory)\ClientApp</ClientAppDir>
</PropertyGroup>
<Target Name="NpmInstall" BeforeTargets="WebpackBuild"
        Condition="!Exists('$(ClientAppDir)\node_modules')">
  <Exec Command="npm ci" WorkingDirectory="$(ClientAppDir)" />
</Target>
<Target Name="WebpackBuild" BeforeTargets="BeforeBuild">
  <Exec Command="npm run build" WorkingDirectory="$(ClientAppDir)"
        Condition="'$(Configuration)' == 'Release'" />
  <Exec Command="npm run build -- --mode development"
        WorkingDirectory="$(ClientAppDir)"
        Condition="'$(Configuration)' != 'Release'" />
</Target>
```

Dev loop: `npm run watch` in `ClientApp` + F5 Kestrel. README documents that. `UseStaticFiles` serves `wwwroot/dist`.

`shared/api.ts` is a thin `fetch` wrapper: `credentials: 'same-origin'`, JSON, CSRF header on POST, throws on non-2xx with parsed `error` field.

### Plex HTTP client (C#)

`IPlexClient` in Core; `PlexClient` in the Plex project. Registered with `AddHttpClient<IPlexClient, PlexClient>` so `IHttpClientFactory` owns the handler lifetime. **Do not** `new HttpClient()` in Autofac-style singletons.

```csharp
public interface IPlexClient
{
    Task<PlexIdentity> GetIdentityAsync(CancellationToken ct);
    Task<PlexServerInfo> GetServerInfoAsync(CancellationToken ct); // GET /
    Task<IReadOnlyList<PlexSection>> GetSectionsAsync(CancellationToken ct);
    Task<PlexPagedResult<PlexMetadataSummary>> GetSectionItemsAsync(
        string sectionKey, PlexLibraryType type, int start, int size, string? titleQuery, CancellationToken ct);
    Task<PlexPagedResult<PlexMetadataSummary>> GetRecentlyAddedAsync(
        PlexLibraryType type, int start, int size, CancellationToken ct, string? sectionKey = null);
    Task<IReadOnlyList<PlexSessionItem>> GetSessionsAsync(CancellationToken ct);
    Task<IReadOnlyList<PlexActivityItem>> GetActivitiesAsync(CancellationToken ct);
    Task<PlexMetadataDetail> GetMetadataAsync(string ratingKey, CancellationToken ct);
    Task<PlexPagedResult<PlexMetadataSummary>> GetChildrenAsync(string ratingKey, int start, int size, CancellationToken ct);
    Task DeleteMetadataAsync(string ratingKey, CancellationToken ct);
    Task DeleteMediaAsync(string ratingKey, string mediaId, CancellationToken ct);
    Task RefreshSectionAsync(string sectionKey, CancellationToken ct);
    Task EmptyTrashAsync(string sectionKey, CancellationToken ct);
    Task<PlexThumbStream> GetThumbAsync(string ratingKey, CancellationToken ct);
}

public sealed class PlexClient : IPlexClient
{
    private readonly HttpClient _http;
    private readonly PlexOptions _options;

    public PlexClient(HttpClient http, IOptions<PlexOptions> options)
    {
        _http = http;
        _options = options.Value;
    }
}
```

`HttpClient.Timeout` is the **ceiling** (`HttpClientCeilingSeconds`, 90s). Do **not** set Timeout to the identity budget (8s) — it is per-instance and would cancel deletes.

**Per-call timeouts:** wrap each send in `CancellationTokenSource.CreateLinkedTokenSource(ct)` + `CancelAfter(...)`:

| Call | `CancelAfter` |
| --- | --- |
| `GetIdentityAsync`, `GetServerInfoAsync` | `IdentityTimeoutSeconds` (8s) |
| List / children / metadata / thumb / sections | `RequestTimeoutSeconds` (30s) |
| `DeleteMetadataAsync`, `DeleteMediaAsync`, `EmptyTrashAsync`, `RefreshSectionAsync` | `DeleteTimeoutSeconds` (60s) |

`ct` is the action `CancellationToken` (request abort) from the controller.

**Retries:** `GetWithRetry` is a **private** method used only by GET helpers. One retry on `HttpRequestException` / 502 / 503. `SendAsync` for DELETE/PUT/POST **must not** go through `GetWithRetry`. Mutations are fire-once.

**Request URIs** always start with `/` (`"/identity"`, `"/library/sections"`). Combined with a `BaseAddress` that has a trailing slash, this avoids the `HttpClient` trap where `new Uri(baseWithoutSlash, "identity")` drops the last path segment. Never pass a relative URI that does not start with `/`. Never pass an absolute URI except after the thumb SSRF check below.

**Required request headers on every call:**

| Header | Value |
| --- | --- |
| `X-Plex-Token` | `PlexOptions.Token` (omit only if we ever call a truly anonymous probe — v1 always sends it when configured) |
| `X-Plex-Client-Identifier` | `PlexOptions.ClientIdentifier` |
| `X-Plex-Product` | `RKL Plex Management` |
| `X-Plex-Version` | assembly version |
| `X-Plex-Platform` | `Windows` |
| `Accept` | `application/json` |

Add the token **per request** (`request.Headers.TryAddWithoutValidation("X-Plex-Token", _options.Token)`), not on `DefaultRequestHeaders`, so a dumped default-header collection is less likely to leak it.

**PMS endpoints used in v1**

| App need | HTTP | Path | Notes |
| --- | --- | --- | --- |
| LAN reachability | GET | `/identity` | Often works **without** a valid token. Use for `Reachable` only. |
| Server info + `allowMediaDeletion` | GET | `/` | Token required. JSON `MediaContainer.allowMediaDeletion` (boolean). Also `machineIdentifier`, `version`, `friendlyName`. |
| Recently added | GET | `/library/sections/{key}/all?type=1&sort=addedAt:desc` (movies) or `/library/recentlyAdded?type=2` (shows) | Token required. Movies keep `type=movie` only (PMS global recentlyAdded often mixes seasons). TV collapsed to unique shows. |
| Now playing | GET | `/status/sessions` | Token required. Do not surface player IP in the UI. |
| Server jobs | GET | `/activities` | Token required. 404 → empty list. |
| Libraries (token check) | GET | `/library/sections` | Filter `type` = `movie` / `show`. 401 = bad token. |
| Movies in a section | GET | `/library/sections/{sectionKey}/all?type=1` | Pagination headers |
| Shows in a section | GET | `/library/sections/{sectionKey}/all?type=2` | Pagination headers |
| Title filter | GET | same + `&title={query}` | PMS substring match |
| Item detail (files, streams) | GET | `/library/metadata/{ratingKey}` | Include `Media` / `Part` / `Stream` |
| Seasons of a show | GET | `/library/metadata/{ratingKey}/children` | `type=season` |
| Episodes of a season | GET | `/library/metadata/{ratingKey}/children` | `type=episode` |
| Delete item + files | DELETE | `/library/metadata/{ratingKey}` | **Deletes files** when allow-deletion is on. No query string — PMS returns 400 for `?proxy=1`. |
| Delete one media version | DELETE | `/library/metadata/{ratingKey}/media/{mediaId}` | One file/version |
| Empty trash | PUT | `/library/sections/{sectionKey}/emptyTrash` | Metadata cleanup after files already gone |
| Optional scan | **POST** | `/library/sections/{sectionKey}/refresh` | Official method. If PMS returns 404/405, **fallback GET** the same path. Do not block empty-trash on scan completion. |
| Poster proxy | GET | PMS `thumb` from **metadata**, not from the browser | See Thumb proxy SSRF |

Pagination (mandatory; PMS logs warnings without it and may 400 in future):

- Request headers `X-Plex-Container-Start`, `X-Plex-Container-Size` (default size 50, max 100).
- Read `MediaContainer.totalSize`, `size`, `offset` from JSON body (type-filtered queries may omit the `X-Plex-Container-Total-Size` header — prefer body `totalSize`).

`title` query: pass only if the operator typed 2+ characters. Do not download the entire library into process memory.

Errors: map PMS status:

| PMS | `PlexClientException.Kind` | UI |
| --- | --- | --- |
| 401 | `Unauthorized` | “Plex token rejected. Check the Token value in Plex configuration (user-secrets or Plex__Token).” |
| 404 (GET metadata) | `NotFound` | Item gone (refresh list) |
| 400 / 403 / 500 on DELETE or PUT | `DeleteFailed` | “Plex could not delete this item. On the Plex server: Settings → Library → Allow media deletion. Logged status {code}.” |
| timeout / transport | `Unreachable` | Dashboard red |
| others | `Unexpected` | log status + body length, not body if it might contain paths we already have |

Any non-2xx DELETE/PUT is a failure. **Do not** document 403 as the allow-deletion contract. Hide/disable delete using `allowMediaDeletion` from `GET /` instead.

#### Thumb proxy SSRF

`GET /api/metadata/{ratingKey}/thumb` takes **only** `ratingKey` from the browser. Implementation:

1. `GetMetadataAsync(ratingKey)` (already authorized as this operator).
2. Read `item.Thumb`. If empty, 404.
3. Resolve: `var target = new Uri(_http.BaseAddress!, relativeOrAbsoluteThumb)`.
4. Require `target.Scheme` is `http` or `https`.
5. Require `target.Host` and `target.Port` equal `BaseAddress` host/port (ordinal ignore case for host).
6. Require `target.AbsolutePath` does not contain `..` and starts with `/library/`.
7. GET that URI with the token header; stream bytes.

Do **not** accept a free-form `thumbPath` query from React. A metadata `thumb` that is an absolute `https://evil` must fail step 5 (`HttpClient` would otherwise ignore `BaseAddress`).

### Plex JSON mapping

Plex JSON mixes attribute-style camelCase and element-style PascalCase. Use `[JsonPropertyName]` on the **PlexClient serializer only**. Keep names exactly as in PMS JSON.

Sections come back as `MediaContainer.Directory[]`. Items come back as `MediaContainer.Metadata[]`. `claimed` is a JSON boolean (`true`/`false`) under `Accept: application/json` (XML uses `0`/`1`).

`Media.id` / `Part.id` / stream ids are often JSON **numbers**. STJ will **not** coerce a number to `string`. Leave these properties as `string` and apply `FlexibleStringJsonConverter`. Do not change them to `int` (large ids and future non-numeric keys).

```csharp
public sealed class PlexEnvelope<TContainer>
{
    [JsonPropertyName("MediaContainer")]
    public TContainer? MediaContainer { get; set; }
}

public sealed class PlexIdentityContainer
{
    [JsonPropertyName("machineIdentifier")] public string? MachineIdentifier { get; set; }
    [JsonPropertyName("version")] public string? Version { get; set; }
    [JsonPropertyName("claimed")] public bool Claimed { get; set; }
}

public sealed class PlexIdentity
{
    public string? MachineIdentifier { get; set; }
    public string? Version { get; set; }
    public bool Claimed { get; set; }
}

public sealed class PlexServerInfoContainer
{
    [JsonPropertyName("machineIdentifier")] public string? MachineIdentifier { get; set; }
    [JsonPropertyName("version")] public string? Version { get; set; }
    [JsonPropertyName("allowMediaDeletion")] public bool AllowMediaDeletion { get; set; }
    [JsonPropertyName("claimed")] public bool Claimed { get; set; }
}

public sealed class PlexServerInfo
{
    public string? MachineIdentifier { get; set; }
    public string? Version { get; set; }
    public bool AllowMediaDeletion { get; set; }
}

public sealed class PlexSectionsContainer
{
    [JsonPropertyName("size")] public int Size { get; set; }
    [JsonPropertyName("Directory")] public List<PlexSection>? Directory { get; set; }
}

public sealed class PlexSection
{
    [JsonPropertyName("key")]
    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? Key { get; set; }
    [JsonPropertyName("title")] public string? Title { get; set; }
    [JsonPropertyName("type")] public string? Type { get; set; } // movie | show
    [JsonPropertyName("uuid")] public string? Uuid { get; set; }
    [JsonPropertyName("Location")] public List<PlexLocation>? Location { get; set; }
}

public sealed class PlexMetadataContainer
{
    [JsonPropertyName("size")] public int Size { get; set; }
    [JsonPropertyName("totalSize")] public int TotalSize { get; set; }
    [JsonPropertyName("offset")] public int Offset { get; set; }
    [JsonPropertyName("librarySectionID")] public int? LibrarySectionId { get; set; }
    [JsonPropertyName("librarySectionTitle")] public string? LibrarySectionTitle { get; set; }
    [JsonPropertyName("Metadata")] public List<PlexMetadataDetail>? Metadata { get; set; }
}

public sealed class PlexMetadataSummary
{
    [JsonPropertyName("ratingKey")]
    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? RatingKey { get; set; }
    [JsonPropertyName("key")]
    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? Key { get; set; }
    [JsonPropertyName("type")] public string? Type { get; set; } // movie|show|season|episode
    [JsonPropertyName("title")] public string? Title { get; set; }
    [JsonPropertyName("year")] public int? Year { get; set; }
    [JsonPropertyName("index")] public int? Index { get; set; }
    [JsonPropertyName("parentIndex")] public int? ParentIndex { get; set; }
    [JsonPropertyName("leafCount")] public int? LeafCount { get; set; }
    [JsonPropertyName("childCount")] public int? ChildCount { get; set; }
    [JsonPropertyName("duration")] public long? DurationMs { get; set; }
    [JsonPropertyName("librarySectionID")] public int? LibrarySectionId { get; set; }
    [JsonPropertyName("librarySectionTitle")] public string? LibrarySectionTitle { get; set; }
    [JsonPropertyName("thumb")] public string? Thumb { get; set; }
    [JsonPropertyName("parentRatingKey")]
    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? ParentRatingKey { get; set; }
    [JsonPropertyName("grandparentRatingKey")]
    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? GrandparentRatingKey { get; set; }
    [JsonPropertyName("parentTitle")] public string? ParentTitle { get; set; }
    [JsonPropertyName("grandparentTitle")] public string? GrandparentTitle { get; set; }
}

public sealed class PlexMetadataDetail : PlexMetadataSummary
{
    [JsonPropertyName("guid")] public string? Guid { get; set; }
    [JsonPropertyName("summary")] public string? Summary { get; set; }
    [JsonPropertyName("addedAt")] public long? AddedAtUnix { get; set; }
    [JsonPropertyName("Media")] public List<PlexMedia>? Media { get; set; }
}

public sealed class PlexMedia
{
    [JsonPropertyName("id")]
    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? Id { get; set; }
    [JsonPropertyName("duration")] public long? DurationMs { get; set; }
    [JsonPropertyName("bitrate")] public int? Bitrate { get; set; }
    [JsonPropertyName("width")] public int? Width { get; set; }
    [JsonPropertyName("height")] public int? Height { get; set; }
    [JsonPropertyName("videoCodec")] public string? VideoCodec { get; set; }
    [JsonPropertyName("audioCodec")] public string? AudioCodec { get; set; }
    [JsonPropertyName("audioChannels")] public int? AudioChannels { get; set; }
    [JsonPropertyName("container")] public string? Container { get; set; }
    [JsonPropertyName("videoResolution")] public string? VideoResolution { get; set; }
    [JsonPropertyName("videoFrameRate")] public string? VideoFrameRate { get; set; }
    [JsonPropertyName("videoProfile")] public string? VideoProfile { get; set; }
    [JsonPropertyName("Part")] public List<PlexPart>? Part { get; set; }
}

public sealed class PlexPart
{
    [JsonPropertyName("id")]
    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? Id { get; set; }
    [JsonPropertyName("file")] public string? File { get; set; }
    [JsonPropertyName("size")] public long? Size { get; set; }
    [JsonPropertyName("container")] public string? Container { get; set; }
    [JsonPropertyName("duration")] public long? DurationMs { get; set; }
    [JsonPropertyName("key")] public string? Key { get; set; }
    [JsonPropertyName("Stream")] public List<PlexStream>? Stream { get; set; }
}

public sealed class PlexStream
{
    [JsonPropertyName("id")]
    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? Id { get; set; }
    [JsonPropertyName("streamType")] public int StreamType { get; set; } // 1 video 2 audio 3 subtitle
    [JsonPropertyName("codec")] public string? Codec { get; set; }
    [JsonPropertyName("language")] public string? Language { get; set; }
    [JsonPropertyName("displayTitle")] public string? DisplayTitle { get; set; }
    [JsonPropertyName("width")] public int? Width { get; set; }
    [JsonPropertyName("height")] public int? Height { get; set; }
    [JsonPropertyName("channels")] public int? Channels { get; set; }
    [JsonPropertyName("bitrate")] public int? Bitrate { get; set; }
    [JsonPropertyName("selected")] public bool Selected { get; set; }
}
```

`GetIdentityAsync` deserializes `PlexEnvelope<PlexIdentityContainer>` with `PlexJson.Options` and maps to `PlexIdentity`. `GetServerInfoAsync` maps `PlexServerInfoContainer` → `PlexServerInfo`. `GetSectionsAsync` reads `MediaContainer.Directory`. Item list/detail/children read `MediaContainer.Metadata`.

App-facing DTOs (what JSON APIs return to React) are **flattened and camelCase via MVC `AddJsonOptions`**, no raw PMS envelope:

```csharp
public sealed class LibraryDto
{
    public string Key { get; set; } = "";
    public string Title { get; set; } = "";
    public string Type { get; set; } = ""; // movie | show
}

public sealed class LibrariesResponse
{
    public IList<LibraryDto> Items { get; set; } = [];
}

public sealed class MovieListResponse
{
    public int Total { get; set; }
    public int Start { get; set; }
    public int Size { get; set; }
    public string SectionKey { get; set; } = "";
    public string SectionTitle { get; set; } = "";
    public IList<MovieListItemDto> Items { get; set; } = [];
}

public sealed class MovieListItemDto
{
    public string RatingKey { get; set; } = "";
    public string Title { get; set; } = "";
    public int? Year { get; set; }
    public string? Duration { get; set; }
    public string? ThumbUrl { get; set; }      // /api/metadata/{id}/thumb — our origin
    public string ConfirmationDisplay { get; set; } = ""; // "Title (Year)" for later delete UX
}

public sealed class MediaDetailDto
{
    public string RatingKey { get; set; } = "";
    public string Type { get; set; } = "";
    public string Title { get; set; } = "";
    public int? Year { get; set; }
    public string ConfirmationDisplay { get; set; } = "";
    public string? LibraryTitle { get; set; }
    public int? LibrarySectionId { get; set; }
    public string? Guid { get; set; }
    public string? Duration { get; set; }
    public string? ShowTitle { get; set; }
    public string? SeasonTitle { get; set; }
    public int? SeasonIndex { get; set; }
    public int? EpisodeIndex { get; set; }
    public int? EpisodeCount { get; set; }
    public bool CanDelete { get; set; }
    public bool AllowMediaDeletion { get; set; }
    public IList<MediaVersionDto> Versions { get; set; } = [];
}

public sealed class MediaVersionDto
{
    public string MediaId { get; set; } = "";
    public string? Container { get; set; }
    public string? VideoCodec { get; set; }
    public string? AudioCodec { get; set; }
    public string? Resolution { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public int? AudioChannels { get; set; }
    public long? Bitrate { get; set; }
    public IList<MediaPartDto> Parts { get; set; } = [];
}

public sealed class MediaPartDto
{
    public string PartId { get; set; } = "";
    public string? FilePath { get; set; }     // path on the PMS host, not this web host
    public long? SizeBytes { get; set; }
    public string? SizeDisplay { get; set; }
    public string? Container { get; set; }
    public IList<MediaStreamDto> Streams { get; set; } = [];
}

public sealed class AuditListResponse
{
    public int Total { get; set; }
    public int Start { get; set; }
    public int Size { get; set; }
    public IList<AuditRowDto> Items { get; set; } = [];
}

public sealed class AuditRowDto
{
    public int Id { get; set; }
    public DateTime UtcTimestamp { get; set; }
    public string UserName { get; set; } = "";
    public string Action { get; set; } = "";
    public string RatingKey { get; set; } = "";
    public string Title { get; set; } = "";
    public string MediaType { get; set; } = "";
    public bool Success { get; set; }
    public int? PlexStatusCode { get; set; }
    public string? ErrorMessage { get; set; }
    public string? Reason { get; set; }
}
```

`ConfirmationDisplay` is computed server-side (same function the delete service uses):

- Movie: `year` present → `"{Title} ({Year})"`, else `Title`.
- Episode: `"{GrandparentTitle} - S{ParentIndex:00}E{Index:00} - {Title}"` (omit missing pieces, never emit empty).
- Reject whitespace-only titles.

### Feature flows

#### 1. Connect to PMS

The configured target is a **local Plex Media Server**. Operators set `Plex:BaseUrl` to that machine’s HTTP API (`http://ip-or-hostname:32400`) and `Plex:Token` to that server’s `X-Plex-Token`. The app does not log into plex.tv, does not discover servers, and does not use plex.direct.

Dashboard on `/` mounts `dashboard.js`, which calls `GET /api/status`. Signed-in layout also mounts `activity.js` on the top-bar activity icon.

```csharp
public sealed class PlexStatusDto
{
    public bool Configured { get; set; }          // base URL + token present
    public bool Reachable { get; set; }           // GET /identity succeeded
    public bool TokenValid { get; set; }          // GET / or /library/sections did not 401
    public bool AllowMediaDeletion { get; set; }  // from GET /  (false if unknown)
    public string? MachineIdentifier { get; set; }
    public string? Version { get; set; }
    public string? BaseUrlHost { get; set; }      // host:port only, never token
    public string? ServerName { get; set; }       // PMS friendlyName from GET /
    public string? Error { get; set; }            // unreachable | token_rejected | not_configured | null
    public IList<LibraryDto> Libraries { get; set; } = [];
    public IList<MovieListItemDto> RecentlyAddedMovies { get; set; } = [];
    public IList<MovieListItemDto> RecentlyAddedShows { get; set; } = [];
}
```

Status algorithm (do **not** treat identity-only success as authorized):

1. If BaseUrl or Token is empty → `Configured=false`, `Error=not_configured`. Stop.
2. `GET /identity` (8s). Fail → `Reachable=false`, `Error=unreachable`. Stop.
3. `Reachable=true`. Copy machine id/version from identity if present.
4. `GET /` (8s, token).
   - 401 → `TokenValid=false`, `Error=token_rejected`. Stop (do not call sections).
   - 200 → `TokenValid=true`, set `AllowMediaDeletion` from JSON, prefer this version/machine id.
   - Other non-2xx → `TokenValid=false`, `Error=unexpected`, log status.
5. If token valid: `GET /library/sections`. 401 here is also `token_rejected`. Filter movie/show into `Libraries`.

`GET /identity` is documented to work without a token on many local networks. It is a liveness probe, not a token check.

#### 2. List movies

`/Movies` → React poster grid.

- `GET /api/libraries` then pick sections with `type === "movie"` (support **multiple** movie libraries; tabs or a dropdown).
- `GET /api/movies?sectionKey=1&start=0&size=50&q=`
- Server calls `GetSectionItemsAsync(sectionKey, Movie, start, size, q)`.
- Cards: poster, title, year, link to `/Media/{ratingKey}`.
- Scroll to the bottom appends the next `start`/`size` page until `total`.
- Search box; `q` min length 2.

Expected load: hundreds to ~10k movies. 50-item pages keep PMS and app payloads small (~50–150 KB JSON). Target: first page **&lt; 2 s** after PMS responds; our overhead **&lt; 100 ms**.

#### 3. List TV shows and drill-down

`/Shows` same pattern with `type=show`.

Show row links to `/Shows/{ratingKey}`. That page:

- `GET /api/metadata/{ratingKey}` (title, summary, `childCount` / `leafCount`)
- `GET /api/metadata/{ratingKey}/children` → seasons (`index`, `title`, `leafCount`)

Season row links to `/Shows/{showKey}/Season/{seasonKey}`:

- children of the season → episodes (`index`, `title`, `duration`)
- episode title links to `/Media/{episodeRatingKey}`

Do not load all episodes of a large show on the show page. `/children` is paged (PMS defaults to ~20 if unpaged — we always send size=50). Show pages have **no Delete button**.

#### 4. File info

`/Media/{ratingKey}` is the technical inspector for **movie** and **episode** (leaf items). If the key is a show or season, the page shows counts and links down; it does not pretend a show has one file; **Delete is hidden**.

Display:

- Identity: title, year, type, library name/id, ratingKey, guid, parent/grandparent keys, `confirmationDisplay`
- Each `Media` version: container, video codec/profile, resolution (`width`×`height` + `videoResolution`), frame rate, audio codec/channels, bitrate, duration
- Each `Part`: **file path** (PMS host path), size (bytes + GiB), part id
- Each `Stream`: type, codec, language, `displayTitle`, selected flag

Banner on the page: “Paths are on the Plex server, not this web server.”

Poster: `<img src="/api/metadata/{ratingKey}/thumb">` (see Thumb proxy SSRF). If thumb fetch fails, show a placeholder. Do not cache thumbs on disk in v1 (memory cache 5 minutes keyed by ratingKey is OK).

`CanDelete` on the Razor model / DTO (same `IOptions<FeatureOptions>` instance the service uses):

```
User.Identity.IsAuthenticated
&& featureOptions.EnableDelete
&& type is movie or episode
```

If `AllowMediaDeletion` is false, still render a **disabled** Delete control with copy: “Plex has Allow media deletion turned off (Settings → Library). This app will not call DELETE.” Operators then know why, instead of a mysterious 400 later.

#### 5. Delete — semantics, confirmation, audit

**Plex does not offer a first-class “remove from library but keep the files” DELETE.** A library is the files PMS can see. If we removed metadata and left files in a library folder, the next scan would re-import them.

v1 therefore exposes **two honest operations**, plus a maintenance action:

| Mode enum | What the operator is asking | What we call | Disk effect |
| --- | --- | --- | --- |
| `MediaAndMetadata` | “Delete this item from Plex **and** delete its media file(s) on the Plex host.” | `DELETE /library/metadata/{ratingKey}` | **Deletes files** when PMS “Allow media deletion” is on. Recycle Bin vs permanent delete is a PMS-host OS concern — treat as **permanent**. |
| `MediaVersion` | “Delete **one version/file** of this item (e.g. the 720p copy), keep other versions.” | `DELETE /library/metadata/{ratingKey}/media/{mediaId}` | Deletes that version’s file(s). Item remains if other media remain. |
| *(maintenance)* `EmptyTrash` | “Files were already removed outside Plex; purge leftover metadata.” | optional `POST .../refresh` (GET fallback), then `PUT .../emptyTrash` | Does not delete remaining files. Removes items PMS already marked missing. |

**Default in the UI:** neither delete mode is pre-selected. The modal opens with **Cancel** focused, Delete button disabled, and a radio group with no default. The operator must pick a mode. Copy must say:

> Deleting from Plex **will delete the media file(s) from disk** on the Plex server if “Allow media deletion” is enabled. This application cannot delete “metadata only” while files remain in the library folder — Plex would re-add them on the next scan.

**Allowed targets**

- Movie (`type=movie`) — `MediaAndMetadata`
- Episode (`type=episode`) — same
- Season (`type=season`) — same (removes every episode in the season)
- Show (`type=show`) — same (removes every season and episode)

**Confirmation UX (React `ConfirmDeleteModal`)**

1. Operator clicks **Delete** on the media page, or **Remove movie/show** on a poster-card overflow menu (disabled if `allowMediaDeletion` is false or `canDelete` is false).
2. Modal shows `confirmationDisplay`, type, full file path(s), total size of **this item’s** parts, version count.
3. Operator selects mode. For `MediaVersion`, a list of versions with path + size; one must be selected.
4. Text field: “Type this exactly to confirm:” and show `confirmationDisplay` as the target. Compare trim + ordinal ignore-case with the **server-computed** `ConfirmationDisplay` from a fresh `GetMetadataAsync` (not a client-supplied string we blindly trust beyond the match). Reject empty/whitespace.
5. Optional `reason` (max 500 chars) stored in audit.
6. Submit disabled until the typed value matches **and** mode selected **and** (if version mode) mediaId selected.
7. POST JSON. On `DeleteFailed`, show the Allow-media-deletion copy plus logged status. On success, navigate to `/Movies` or the parent season/show.

**Request body**

```json
{
  "mode": "MediaAndMetadata",
  "confirmationTitle": "The Matrix (1999)",
  "mediaId": null,
  "reason": "Duplicate lower-quality rip"
}
```

```csharp
public sealed class DeleteMediaRequest
{
    public DeleteMode Mode { get; set; }
    public string? ConfirmationTitle { get; set; }
    public string? MediaId { get; set; }
    public string? Reason { get; set; }
}

public enum DeleteMode
{
    MediaAndMetadata = 1,
    MediaVersion = 2
}

public sealed class EmptyTrashRequest
{
    public string? ConfirmationTitle { get; set; } // must match library section title
    public bool RefreshFirst { get; set; }         // default false
    public string? Reason { get; set; }
}
```

MVC STJ with `JsonStringEnumConverter` deserializes `"MediaAndMetadata"` and also accepts numeric `1`. Omitted `mode` becomes `0` (not a defined member). The controller must 400 `{ "error": "invalid_body" }` if `[FromBody]` is null, and the service must 400 `{ "error": "invalid_mode" }` for mode `0`.

**Server algorithm (`MediaDeleteService.DeleteAsync`)** — this is the critical path. Constructor injection: `IPlexClient`, `IAuditStore`, `IOptions<FeatureOptions>` (not `PlexOptions`):

```csharp
public async Task<DeleteMediaResult> DeleteAsync(
    DeleteMediaRequest request, string ratingKey, string userId, string userName, string? clientIp, CancellationToken ct)
{
    if (request is null)
        throw new InvalidModeException(); // maps to 400 invalid_body

    if (!_features.EnableDelete)
        throw new DeleteDisabledException();

    switch (request.Mode)
    {
        case DeleteMode.MediaAndMetadata:
        case DeleteMode.MediaVersion:
            break;
        default:
            throw new InvalidModeException(); // 400 invalid_mode; no PMS call
    }

    var item = await _plex.GetMetadataAsync(ratingKey, ct); // 404 → fail
    EnsureDeletableType(item.Type); // movie | episode only

    var expected = ConfirmationDisplay.From(item);
    if (string.IsNullOrWhiteSpace(request.ConfirmationTitle) ||
        !string.Equals(expected, request.ConfirmationTitle.Trim(), StringComparison.OrdinalIgnoreCase))
        throw new ConfirmationMismatchException(expected);

    if (request.Mode == DeleteMode.MediaVersion)
        EnsureMediaIdBelongsToItem(item, request.MediaId);

    var audit = _audit.Start(userId, userName, clientIp, item, request);
    try
    {
        switch (request.Mode)
        {
            case DeleteMode.MediaAndMetadata:
                await _plex.DeleteMetadataAsync(ratingKey, ct);
                break;
            case DeleteMode.MediaVersion:
                await _plex.DeleteMediaAsync(ratingKey, request.MediaId!, ct);
                break;
            default:
                throw new InvalidModeException();
        }

        audit.MarkSuccess();
        return DeleteMediaResult.Ok();
    }
    catch (Exception ex)
    {
        audit.MarkFailure(ex);
        throw;
    }
    finally
    {
        await _audit.SaveAsync(audit, ct); // SaveChanges on the injected context
    }
}
```

`InvalidModeException` is audited as `Success=false`, `ErrorMessage=invalid_mode` when we already started an audit row; if it is thrown **before** `Start`, the controller still writes a failure audit (ratingKey + user, title empty) so probing is visible. Prefer: start a minimal audit row for `invalid_mode` / `invalid_body` / `delete_disabled` as well.

`EmptyTrashAsync` on the same service: load section by key from `GetSectionsAsync`, match `ConfirmationTitle` to section `Title` (ordinal ignore-case, trim), optional `RefreshSectionAsync` (ignore non-2xx on refresh — empty trash still proceeds), `EmptyTrashAsync`, audit `Action=EmptyTrash` with `LibrarySectionId` and title (RatingKey unused / section key stored in `RatingKey` column).

Write the audit row **even on failure** (400/403/500, timeout, mismatch). Confirmation mismatch is audited as `Success=false`, `ErrorMessage=confirmation_mismatch` so we can see probing.

**Feature flag:** `FeatureOptions.EnableDelete == false` (from `Features:EnableDelete`) makes mutating APIs return 403 `{ "error": "delete_disabled" }` and hides/disables the button. Do not read this flag from `PlexOptions`.

**No `File.Delete` in this codebase.** If PMS is remote, paths like `D:\Media\Movies\...` are not this machine’s disk.

`ApiExceptionFilter` maps domain exceptions on `/api` to the JSON error codes in the API section. Client IP: `HttpContext.Connection.RemoteIpAddress`. Do not trust `X-Forwarded-For` until `UseForwardedHeaders` is explicitly added for a reverse proxy (out of v1 default).

### Sequence: list movies

```mermaid
sequenceDiagram
  actor Op as Operator
  participant B as Browser React
  participant M as MoviesApiController
  participant P as PlexClient
  participant S as Plex Media Server

  Op->>B: GET /Movies (Razor + movies.js)
  B->>M: GET /api/movies?sectionKey=1&start=0&size=50
  Note over M: Cookie auth; no Plex token in request from browser
  M->>P: GetSectionItemsAsync
  P->>S: GET /library/sections/1/all?type=1<br/>X-Plex-Token header, Accept JSON<br/>X-Plex-Container-Start/Size
  S-->>P: MediaContainer.Metadata[]
  P-->>M: PlexPagedResult
  M-->>B: { total, items[{ ratingKey, title, year }] }
```

### Sequence: confirmed delete

```mermaid
sequenceDiagram
  actor Op as Operator
  participant B as React modal
  participant A as MetadataApiController
  participant D as MediaDeleteService
  participant DB as audit.jsonl
  participant P as PlexClient
  participant S as Plex Media Server

  Op->>B: Delete… → type confirmationDisplay → confirm
  B->>A: POST /api/metadata/1416/delete<br/>JSON body + header RequestVerificationToken + cookie
  A->>A: Authorize + FromBody + ValidateAntiForgeryToken
  A->>D: DeleteAsync
  D->>P: GET /library/metadata/1416
  P->>S: GET metadata
  S-->>D: title, files, media ids
  D->>D: ConfirmationDisplay match; type movie or episode
  D->>DB: Insert audit pending
  D->>P: DELETE /library/metadata/1416
  P->>S: DELETE (token header)
  S-->>P: 200 or 400/403/500
  D->>DB: Update audit success/failure
  A-->>B: 200 or error JSON
```

### Page-level React behavior (concise)

- **Dashboard:** PMS friendly name (not host:port), recently added movie and show posters, library table, link to movies/shows, empty-trash control per library (Operator + EnableDelete; type the library title). If unreachable, other pages show the same error string from `/api/status` or their own call.
- **Activity popout:** top-bar `bi-activity` icon (all signed-in pages) opens a popout attached to that icon with Plex status pills, version / machine id / latency, and a **Live activity** button to `/Activity`.
- **Live activity:** `/Activity` polls `GET /api/activity` (~5s) for now-playing sessions and server jobs. No player IP.
- **Movies / Shows:** poster grid; append the next `start`/`size` page on scroll. Card click → MVC URL (full navigation), not a React route.
- **Show / season:** nested tables. No delete.
- **Media:** definition list + versions table + delete button (leaf types only).
- **Audit:** table from `GET /api/audit?start&size` (default size 50, max 100; UI can request successive pages up to “last 200”). All authenticated users.

---

## API / Interface Changes

Greenfield — all interfaces are new. Canonical JSON for the browser (camelCase via MVC `AddJsonOptions`):

**`GET /api/status`** — see `PlexStatusDto`. 200 always if authenticated; failures are flags + `error`, not HTTP 502, so the dashboard can render. v1 uses **200 + flags** so React does not special-case transport vs PMS.

**`GET /api/activity`** — now-playing sessions (`GET /status/sessions`) plus server jobs (`GET /activities`). No player IP. 401 unauthenticated; PMS failures use the usual `PlexApiResults` mapping.

**`GET /api/libraries`**

- 200 `{ "items": [ { "key": "1", "title": "Movies", "type": "movie" } ] }`
- 401 `{ "error": "unauthenticated" }`
- 502 `{ "error": "plex_unreachable" }` / `{ "error": "token_rejected" }` when PMS 401

**`GET /api/movies`** / **`GET /api/shows`**

Query: `sectionKey` (required), `start` (default 0), `size` (default 50, max 100), `q` (optional). Response: `MovieListResponse` (shows reuse the same shape; item DTO title/year/leafCount as applicable).

**`GET /api/metadata/{ratingKey}`** — `MediaDetailDto`. 404 `{ "error": "not_found" }`.

**`GET /api/metadata/{ratingKey}/children`** — `{ total, start, size, items: MovieListItemDto[] }` (seasons or episodes).

**`GET /api/metadata/{ratingKey}/thumb`** — `image/jpeg` (or whatever PMS returns). 404 if no thumb or SSRF check fails. Never 302 to PMS.

**`GET /api/audit`**

Query: `start` (default 0), `size` (default 50, max 100). Auth: any authenticated user. 200 `AuditListResponse`.

**`POST /api/metadata/{ratingKey}/delete`**

Body: `DeleteMediaRequest`. CSRF header required.

- 200 `{ "ok": true, "mode": "MediaAndMetadata", "ratingKey": "1416" }`
- 400 `{ "error": "confirmation_mismatch" | "invalid_mode" | "invalid_body" | "media_id_required" | "type_not_deletable" | "csrf" }`
- 401 `{ "error": "unauthenticated" }`
- 403 `{ "error": "forbidden" | "delete_disabled" }`
- 404 `{ "error": "not_found" }`
- 502 `{ "error": "plex_unreachable" | "plex_delete_failed" }` with optional `plexStatusCode`

**`POST /api/libraries/{sectionKey}/empty-trash`**

Body: `EmptyTrashRequest`. CSRF + `[Authorize]`.

- 200 `{ "ok": true, "sectionKey": "1", "refreshed": false }`
- 400 `{ "error": "confirmation_mismatch" | "csrf" }`
- 401 / 403 as above (`delete_disabled` if flag off)
- 404 `{ "error": "section_not_found" }`
- 502 `{ "error": "plex_unreachable" | "plex_delete_failed" }`

**`POST /api/csrf-smoke`**

- 200 `{ "ok": true }` with valid anti-forgery; **400** `{ "error": "csrf" }` if the header/cookie is missing or invalid (never HTML 400). Used in PR-02 tests; in Production the action returns 404.

No token, no raw PMS XML, no file bytes in JSON responses.

---

## Data Model Changes

**No database.** Two files under `Data:Root` (default `data/`, container `/app/data`):

### `users.json`

```json
{
  "users": [
    {
      "username": "admin",
      "fullName": "Administrator",
      "email": "admin@localhost",
      "passwordHash": "100000.<saltB64>.<subkeyB64>",
      "failedAttempts": 0,
      "lockoutUntilUtc": null
    }
  ]
}
```

Username unique (ordinal ignore case). Password never stored in plaintext. Full name and email are required strings (may be empty only if Tools allowed it — v1 requires both).

### `audit.jsonl`

One JSON object per line (append-only). Fields: `id` (GUID), `utcTimestamp`, `username`, `fullName`, `clientIp`, `action`, `ratingKey`, `mediaId`, `title`, `mediaType`, `librarySectionId`, `filePaths`, `reason`, `success`, `plexStatusCode`, `errorMessage` (sanitized; never token).

**Retention:** v1 keeps forever (operator tool, low volume). Backup the `data` volume with the rest of the host.

**Concurrency:** `SemaphoreSlim` per store in-process. Single web instance in v1 (one container). Do not run two replicas against the same files.

**Seed:** `IOperatorStore.EnsureSeededAsync` if the file is missing/empty and `Seed:Password` is non-empty.

Further users and password resets: `RKLSoftware.PlexManagement.Tools` only (not a web page).

---

## Alternatives Considered

### 1. Stay on .NET Framework 4.8 + ASP.NET MVC 5

- **Pros:** Matches the original v1.0–v1.3 plan; operators who only know IIS Express + `Web.config` would recognize it.
- **Cons:** User explicitly retargeted to the latest ASP.NET MVC on .NET. Framework 4.8 is a maintenance dead end for new greenfield work (OWIN cookies, Autofac.Mvc5, no `[FromBody]`, `aspnet_regiis`).
- **Decision:** **Rejected.** Entire stack is ASP.NET Core 11 / .NET 11.

### 2. .NET 10 LTS vs .NET 11 latest

- **Pros of .NET 10:** LTS branding, possibly more hosters already patched.
- **Pros of .NET 11:** User asked for **latest**. Released 10 Nov 2026, STS, EOS 14 Nov 2028 — the **same EOS date** as .NET 10 LTS. ASP.NET Core 11, C# 15.
- **Decision:** **.NET 11 (`net11.0`)**. Recorded as a Key Decision. Moving to `net10.0` later is a TFM change only (same solution shape, same packages with a major bump down).

### 3. Minimal APIs vs MVC controllers + Razor

- **Pros of minimal APIs:** slightly less ceremony for JSON.
- **Cons:** Product is **per-page MVC views**. Razor layout, antiforgery, view models, and `MapControllerRoute` pretty URLs are first-class in MVC. Splitting pages (MVC) from JSON (minimal APIs) creates two endpoint styles for ~15 actions.
- **Decision:** **`AddControllersWithViews`**. Page controllers + `[Route("api/...")]` JSON controllers. No minimal APIs in v1.

### 4. SPA (React Router) with a JSON-only backend

- **Pros:** Snappier intra-library navigation; one JS mental model.
- **Cons:** Auth/CSRF and deep links get reimplemented; product asks for each page as an MVC view/controller; F5/back-button story is already free with MVC.
- **Decision:** Rejected as the *primary* navigation model. React may use local component state (paging, modal) only.

### 5. Cookie auth with a single shared password in configuration

- **Pros:** Tiny implementation; no user file.
- **Cons:** No per-operator audit, no lockout, password rotation is a config deploy, shared credentials leak more easily.
- **Decision:** Rejected. One JSON user file with username, hashed password, full name, and email. Not a single shared password.

### 6. Duplicate Plex catalog into a local database for faster search

- **Pros:** Instant local filter, offline browse.
- **Cons:** Sync, stale deletes, storage, and it *is* a second catalog — explicitly out of scope.
- **Decision:** Rejected. Page against PMS; 50-item pages.

### 7. Have the web host delete files via `System.IO.File` using the path Plex returned

- **Pros:** Could theoretically “keep Plex metadata” or skip `allowMediaDeletion`.
- **Cons:** Path is on the **Plex host**, often a NAS; the app pool has no rights; split-brain with Plex DB; easy to delete the wrong machine’s D:\.
- **Decision:** Rejected. **Severity: high** if ignored. All disk mutation is PMS’s job.

### 8. Third-party C# Plex SDK vs hand-rolled `HttpClient`

- **Pros:** Less XML/JSON mapping.
- **Cons:** Extra dependency, unknown maintenance, may pull more than we need; the surface we use is ~10 endpoints.
- **Decision:** Hand-rolled `IPlexClient` + `IHttpClientFactory`. Revisit only if mapping cost explodes.

### 9. Newtonsoft.Json as the default serializer

- **Pros:** Number→string coercion on `Media.id` is free; some older PMS samples use Json.NET attributes.
- **Cons:** ASP.NET Core 11 default is STJ. Two serializers in one app is how global camelCase leaks into Plex payloads.
- **Decision:** **STJ throughout.** Property-level `FlexibleStringJsonConverter` covers PMS numeric ids. No Newtonsoft package in v1.

### 10. Autofac vs built-in DI

- **Pros of Autofac:** familiar if coming from the Framework plan.
- **Cons:** Unnecessary. `AddHttpClient`, `IOptions<T>`, singleton file stores cover every registration we have.
- **Decision:** Built-in container only.

### 11. Host-only Kestrel vs Docker Compose

- **Pros of host-only:** faster F5, no Docker Desktop.
- **Cons:** User requires the project to **run inside a container**.
- **Decision:** Compose **web only** is required. Host Kestrel + `./data` is an optional inner loop. Visual Studio opens the `.sln` and F5s the `docker-compose` project.

### 12. SQL Server / ASP.NET Identity vs JSON files

- **Pros of SQL+Identity:** lockout and hashing are built in; multi-instance safe.
- **Cons:** User forbade a database and Identity. v1 is a single container.
- **Decision:** `users.json` + `audit.jsonl`. PBKDF2 via `KeyDerivation`. Cookie auth only.

---

## Security & Privacy Considerations

### Threat model (v1)

| Threat | Severity | Mitigation |
| --- | --- | --- |
| Plex token stolen from browser (XSS, React bundle, data-*) | **Critical** | Token never leaves the server. Content-Security-Policy `script-src 'self'`; React escapes titles. No `dangerouslySetInnerHTML`. |
| Plex token in git / logs / query strings | **Critical** | Header only; Serilog destructuring blacklist; empty placeholder in repo; gitignored `.env` for Compose; `dotnet user-secrets` only for optional host Kestrel; `Plex__Token` env var in Production. |
| CSRF deletes a library item | **High** | `[ValidateAntiForgeryToken]` on JSON POSTs and Razor POSTs; header `RequestVerificationToken`; `SameSite=Lax` cookie; JSON 400 `{ "error": "csrf" }` on `/api`; no CORS for other origins (do not enable `Access-Control-Allow-Origin *`). |
| Stolen operator cookie | **High** | HttpOnly cookie, 8h sliding expiry, HTTPS in production (`CookieSecurePolicy.Always` via `Auth:CookieSecureAlways`), security stamp, lockout. |
| Unauthenticated access to lists (library is private media inventory) | **High** | FallbackPolicy authenticated; lists are sensitive (paths, titles). |
| Operator CSRF/malware + valid cookie | **High** | Type-the-display-string; no bulk delete; no show delete; `Features:EnableDelete`. |
| SSRF via Plex base URL | **Medium** | Config-only URL in v1; validate scheme/host at startup; reject `plex.direct` hosts. |
| Thumb proxy as open relay / SSRF | **Medium** | Fetch `item.Thumb` from metadata for `ratingKey` only; resolved URI host/port must equal `Plex:BaseUrl`; reject `..` and non-http(s); no free-form path from React. |
| Path disclosure to unauthorized app users | **Medium** | All app users are operators; still require login. Do not expose `/api` without cookie. |
| Brute-force login | **Medium** | File-store lockout after 5 failures / 15 minutes. |
| PMS non-2xx DELETE treated as success | **Medium** | Treat any non-2xx as failure; audit `PlexStatusCode`; disable UI when `allowMediaDeletion` is false. |
| Cookie challenge returns HTML to `fetch` | **High** if omitted | `OnRedirectToLogin` / `OnRedirectToAccessDenied` write 401/403 JSON for `/api`. |

### AuthZ summary

- Browser → MVC: cookie.
- MVC → PMS: `X-Plex-Token`.
- These identities are **not** the same person. A viewer with a Plex account cannot sign into this app. An operator of this app can do whatever the **token** can do on PMS (typically admin). Protect the token like a domain admin password.

### Data handling

- Titles, file paths, and user names in `audit.jsonl`: treat as confidential (paths reveal storage layout). Restrict the `data` volume.
- No telemetry to third parties.
- Thumbnails proxied; do not persist in `wwwroot`.

### HTTP security headers (`Use(async ...)` middleware or `NWebsec`-free manual middleware in PR-11)

```
X-Content-Type-Options: nosniff
X-Frame-Options: DENY
Referrer-Policy: no-referrer
Content-Security-Policy: default-src 'self'; img-src 'self'; style-src 'self' 'unsafe-inline'; frame-ancestors 'none'
```

(Adjust CSP if a future PR adds a font CDN — v1 should not.) HTTPS + HSTS on the production site binding (`UseHsts` in non-Development).

### Logging redaction

Serilog enricher / `RequestLoggingOptions`: if a log message or URI contains `X-Plex-Token` or `Token=`, replace with `***`. Do not log full request headers. Do not include `PlexOptions.Token` in options debug dumps (`IOptions` ToString).

---

## Observability

This is a low-QPS internal tool (expected **&lt; 1 RPS**, bursts when an operator pages through a library). Full APM is optional; logs are mandatory.

### Logging (Serilog)

- File: `logs/plexmgmt-YYYYMMDD.log` under content root, 14-day retain, 10 MB roll.
- Levels: Information for auth success (user name, not password), Plex identity OK, delete success/failure. Warning for PMS 401/400/timeouts. Error for unhandled.
- Properties: `RequestId` (`TraceIdentifier`), `UserName`, `RatingKey`, `PlexStatusCode`, `ElapsedMs`.
- **Never:** token, cookie values, password fields.

### Metrics (v1, in-process is enough)

Dashboard shows:

- Last successful `/identity` UTC time and latency
- `TokenValid` and `AllowMediaDeletion`
- Last delete UTC time and success flag (from audit table)

No Prometheus in v1.

### Alerting

None automated in v1. Unreachable PMS is a red banner. Optional later: Windows Event Log write on delete failure.

### Latency targets

| Operation | Target (app + network to local PMS) |
| --- | --- |
| Login | &lt; 300 ms excluding lockout delay |
| `/api/status` | &lt; 1 s |
| Paged list 50 items | &lt; 2 s |
| Metadata detail | &lt; 1 s |
| Delete | &lt; 5 s typical; timeout 60 s (HttpClient ceiling 90 s) |
| Thumb proxy | &lt; 1 s |

---

## Rollout Plan

### Feature flags

| Flag | Default | Effect |
| --- | --- | --- |
| `Features:EnableDelete` | **`false`** in committed `appsettings.json` and example | Hides/disables delete UI and returns 403 on mutating APIs |

No LaunchDarkly; configuration is the flag store.

### Staged implementation (matches PR plan)

1. Empty site + auth — operators can log in to a stub dashboard.
2. Read-only Plex (status, movies, shows, detail) — useful even before delete exists.
3. Audit log (read-only).
4. Enable delete in a **dev** environment against a disposable PMS library (never against production media until two successful test deletes on junk files). Flag stays false in example config.
5. Empty-trash follow-up.
6. Production: `docker compose up` (or IIS in-process), `EnableDelete=false`, confirm token/`allowMediaDeletion`, junk-file rehearsal, then flip the flag. Backup the `data` volume.

### Hosting

- **Required (VS + container):** Open `RKLSoftware.PlexManagement.sln` in Visual Studio. Startup project **docker-compose**. F5. Docker Desktop running. `.env` supplies `Plex__Token`. Web is Kestrel in `aspnet:11.0`; operator files on volume `plexmgmt-data` → `/app/data`. Browser: `http://localhost:5088`.
- **Required (CLI container):** `docker compose up --build` from the repo root. Same Compose file VS uses.
- **Optional inner loop:** `dotnet run` / VS profile `http` on `http://localhost:5088` + `./data` + user-secrets. Does not replace the container path.
- **Alternate production (IIS):** IIS + **ASP.NET Core 11 Hosting Bundle**. App pool **No Managed Code**, integrated pipeline, identity **ApplicationPoolIdentity**, HTTPS binding, `Auth:CookieSecureAlways=true`, hosting model **in-process**. Generated `web.config` (do not use it for Plex settings):

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <location path="." inheritInChildApplications="false">
    <system.webServer>
      <handlers>
        <add name="aspNetCore" path="*" verb="*" modules="AspNetCoreModuleV2" resourceType="Unspecified" />
      </handlers>
      <aspNetCore processPath="dotnet"
                  arguments=".\RKLSoftware.PlexManagement.Web.dll"
                  stdoutLogEnabled="false"
                  hostingModel="inprocess" />
    </system.webServer>
  </location>
</configuration>
```

Set `Plex__Token` (and optionally `Plex__BaseUrl`) as IIS environment variables on the site. **Do not** store the token in this `web.config`.

- **Persistence:** Compose volume `/app/data` (`users.json`, `audit.jsonl`). Host inner loop uses `./data`. **No SQL Server.**
- The web container / app pool does **not** need access to media disks.

### Rollback

- Compose: `docker compose up` the previous image tag; this app is stateless aside from the `sql` volume.
- IIS: keep the previous published folder.
- Deletes **cannot be rolled back by undeploying the app**. Audit tells you what PMS already deleted. Restore files from backup / Recycle Bin on the **Plex host**, then scan.
- User/audit files: keep a copy of the `data` directory; additive JSON fields only in v1 so older apps still read the files.

### First-run checklist (README)

1. Install **Visual Studio 2022 17.14+ or VS 2026** (workloads: ASP.NET and web development, Container Tools), **Docker Desktop**, **.NET 11 SDK**. Node.js LTS is only needed for host webpack / optional Kestrel inner loop (the image builds webpack itself).
2. Clone. Copy `.env.example` to `.env`. Set `Plex__Token` to the local PMS `X-Plex-Token` ([how to find it](https://support.plex.tv/articles/204059436-finding-an-authentication-token-x-plex-token/) — header, not query string). Compose already sets `Plex__BaseUrl=http://host.docker.internal:32400` (not plex.direct). PMS must accept connections from Docker (not bind-only `127.0.0.1` if the container cannot use that loopback).
3. Open `RKLSoftware.PlexManagement.sln` in Visual Studio. Set startup project **docker-compose**. F5. (CLI: `docker compose up --build`.) Log in with the seeded admin (`Seed:Username` / `Seed:Password`).
4. Reset the seed password with Tools against the same `data` folder: `dotnet run --project src/RKLSoftware.PlexManagement.Tools -- reset-password --user admin --password <new>`. Clear `Seed:Password`. Add further operators with `add-user --user --password --full-name --email`. There is no in-app users page.
5. Confirm dashboard recently-added rails, then the top-bar activity popout: Reachable, Token valid, and whether **Allow media deletion** is on. Enable it on PMS only if operators will delete files (Settings → Library).
6. Leave `Features:EnableDelete=false` until a junk test file has been deleted successfully in a disposable library.
7. Production Compose: set `Plex__Token` in the orchestrator secret store, `Auth__CookieSecureAlways=true` behind TLS, keep `EnableDelete=false` until rehearsal. Backup the `plexmgmt-data` volume. Alternate: IIS in-process + `Plex__Token` environment variable + a durable `Data:Root` folder.

---

## Risks

| Risk | Severity | Mitigation |
| --- | --- | --- |
| Operator deletes a whole show’s files | **High** | **Show- and season-level delete omitted in v1**; no bulk API |
| PMS “Allow media deletion” off → confusing failures | **Medium** | Surface `allowMediaDeletion` from `GET /` in the activity popout and disable Delete; map any DELETE non-2xx to the same copy + log status |
| Token committed to git | **High** | Example config, user-secrets, env vars, README, code review checklist |
| Large libraries / unpaged fetch OOMs the process | **Medium** | Always send container size; never `ToList()` all movies in memory for v1 UI |
| Webpack not run / wrong WorkingDirectory → blank React mounts | **Low** | MSBuild `WorkingDirectory=ClientApp`; `output.path=../wwwroot/dist`; vendor.js in layout; README `npm run watch` |
| Losing the data volume | **High** | Named volume `plexmgmt-data`; README backup. Users and audit live only in those files. |
| PMS bound to 127.0.0.1 only | **Medium** | Container uses `host.docker.internal`; README: bind PMS to LAN/`0.0.0.0` on a trusted network |
| Token in committed Compose files | **High** | `.env` gitignored; `.env.example` empty token |
| Cookie challenge 302s `fetch` into HTML | **High** if omitted | `OnRedirectToLogin` / `OnRedirectToAccessDenied` JSON for `/api` |
| STJ fails to bind `Media.id` numbers | **High** if omitted | `FlexibleStringJsonConverter` + tests with numeric JSON ids |
| Mixed HTTP (app) + HTTP PMS on a LAN | **Low** | Expected for v1: local PMS is `http://lan-host:32400`. Production **site** should still be HTTPS. No plex.direct. |
| Stale React page after delete | **Low** | Redirect to list on success; 404 copy if they refresh detail |
| One global camelCase STJ options set used for PMS | **Medium** | Forbidden; two isolated option sets |
| .NET 11 STS vs LTS confusion at install time | **Low** | Key Decision records .NET 11; `global.json` pins 11.0.x; TFM change to net10.0 is documented as the fallback |

---

## Open Questions

1. **Persistence:** **Resolved.** No database. `users.json` + `audit.jsonl` under `Data:Root`.
2. **Password change + extra operators:** **Resolved.** v1 seeds one admin into `users.json`. Extra operators and password resets are `RKLSoftware.PlexManagement.Tools` (`add-user --user --password --full-name --email`, `reset-password`). An `/Admin/Users` page is **out of v1**.
3. **Show-level delete:** **Resolved for v1: out of scope.** Revisit only with paged `GET /library/metadata/{id}/allLeaves`, a leaf-count cap (e.g. 500), and server-side size totals.
4. **Poster proxy:** include in v1 (specified, SSRF-safe) — small enough to keep in the media-detail PR.
5. **PMS over HTTPS / plex.direct:** **Resolved.** The Plex server is a **local instance**. Connect with the **Plex API key / X-Plex-Token** over the local PMS URL (typically `http://lan-host:32400`). Do **not** add a skip-cert-validation switch. plex.direct / custom-CA HTTPS is **out of v1**. `BaseUrl` is the local server; auth is the server token, not plex.tv browser login. Startup rejects hostnames containing `plex.direct`.
6. **Empty trash from UI:** **Resolved:** dashboard button per library, type-the-library-title, audited, behind `EnableDelete` + authenticated cookie. Ships in its own PR after item delete.
7. **.NET 11 vs .NET 10 LTS:** **Resolved: .NET 11 (latest).** User asked for the latest ASP.NET MVC / .NET. .NET 11 STS EOS is 14 Nov 2028, same date as .NET 10 LTS. Moving to `net10.0` later is a TFM change only.
8. **Visual Studio + container:** **Resolved.** `.sln` opens in VS. Docker Compose is the required run path (VS F5 or `docker compose up`). **Web only** — no SQL container. Plex is not containerized.
9. **Login fields:** **Resolved.** Username, password, full name, email. Cookie auth. No ASP.NET Identity.

No open stack questions remain. Do not re-open MVC 5 / OWIN / Autofac.

---

## References

- Plex Media Server HTTP API — headers, pagination, `Accept: application/json`: [https://developer.plex.tv/pms/](https://developer.plex.tv/pms/)
- List sections: `GET /library/sections` — [https://plexapi.dev/api-reference/library/list-library-sections](https://plexapi.dev/api-reference/library/list-library-sections)
- List items: `GET /library/sections/{sectionKey}/all` — [https://plexapi.dev/api-reference/library/list-items-in-a-library-section](https://plexapi.dev/api-reference/library/list-items-in-a-library-section)
- Delete metadata item: `DELETE /library/metadata/{ratingKey}` — [https://plexapi.dev/api-reference/metadata/delete-metadata-item](https://plexapi.dev/api-reference/metadata/delete-metadata-item) (PMS also deletes associated media files when allow-deletion is on; community docs: [Plexopedia movie delete](https://www.plexopedia.com/plex-media-server/api/library/movie-delete/))
- Delete one media version: `DELETE /library/metadata/{ids}/media/{mediaItem}`
- TV seasons: `GET /library/metadata/{id}/children` — [Plexopedia TV seasons](https://www.plexopedia.com/plex-media-server/api/library/tvshows-seasons/)
- Plex Support — deleting library items also deletes media files: [https://support.plex.tv/articles/202606363-how-do-i-delete-something-from-my-library/](https://support.plex.tv/articles/202606363-how-do-i-delete-something-from-my-library/)
- Finding `X-Plex-Token`: [https://support.plex.tv/articles/204059436-finding-an-authentication-token-x-plex-token/](https://support.plex.tv/articles/204059436-finding-an-authentication-token-x-plex-token/)
- ASP.NET Core 11 cookie authentication — `AddAuthentication().AddCookie`, `CookieAuthenticationEvents`
- .NET 11 (`net11.0`) — released 10 Nov 2026, STS, support through 14 Nov 2028
- Visual Studio Container Tools / Docker Compose dcproj
- Workspace: `D:\Workspace\RKLSoftware\RKLSoftware.PlexManagement` (greenfield)

---

## PR Plan

Incremental, each PR reviewable and mergeable on its own. Production deletes stay off until PR-09 is rehearsed on junk files. The MVC 5 JSON-binder PR is gone (`[FromBody]` is built in). Antiforgery wiring lands with cookie login; `[ValidateAntiForgeryToken]` is applied on the first mutating JSON in the delete PR (csrf-smoke exists from PR-02 for tests).

### PR-01 — Solution skeleton and tooling

- **Title:** `chore: create ASP.NET Core 11 MVC solution, Docker Compose, and webpack stub`
- **Files/components:** `RKLSoftware.PlexManagement.sln`; `docker-compose.dcproj`; `docker-compose.yml` (**web only**, `plexmgmt-data` volume); `docker-compose.override.yml`; `Dockerfile`; `.dockerignore`; `.env.example` (`Plex__Token` only); `global.json` (SDK 11.0.x); `Directory.Build.props` (`net11.0`); Web + Core/Plex/Services/Tests **and** `RKLSoftware.PlexManagement.Tools` console stub; **no Data/EF project**; `.gitignore` (`.env`, `data/`, `bin`, `obj`, `wwwroot/dist`); `README.md` (Open in VS, F5 Compose); `Program.cs` (Kestrel host, `AddControllersWithViews`, static files, pretty routes, **no** `api/{controller}`); `appsettings.json` with `Data:Root`, `Plex`, `Features:EnableDelete=false`, `Auth:CookieSecureAlways=false`, `Seed` (username/password/fullName/email); `Properties/launchSettings.json` (`http` + Docker Compose); `ClientApp/package.json`, `ClientApp/webpack.config.js` (`output.path` `../wwwroot/dist`, `publicPath` `/dist/`); MSBuild webpack target with `WorkingDirectory=ClientApp`; `_Layout.cshtml` with `vendor.js` and `@Html.AntiForgeryToken()`.
- **Dependencies:** none
- **Description:** Opens in VS 2022 17.14+ / VS 2026. Set docker-compose as startup, F5, browser shows a static “Plex Management” layout from the **web container** (data volume mounted) without auth or Plex calls. CLI: `docker compose up --build`. SDK-style csproj only. No SQL.

### PR-02 — Simple cookie login (file users)

- **Title:** `feat: JSON-file operators, cookie login, 401/403 JSON for /api`
- **Files/components:** `OperatorUser`; `IOperatorStore` / `JsonFileOperatorStore`; `IPasswordHasher` / `Pbkdf2PasswordHasher`; `AddAuthentication().AddCookie` (`SameSite=Lax`, `Auth:CookieSecureAlways`, redirect events JSON for `/api`); `FallbackPolicy`; `AccountController` + `Login.cshtml` (username + password); `JsonAntiforgeryFailureFilter`; `AddAntiforgery(HeaderName=RequestVerificationToken)`; `CsrfSmokeApiController` (Development only); seed from `Seed:*` into `users.json`; **`RKLSoftware.PlexManagement.Tools`** `add-user --user --password --full-name --email` / `reset-password`. No Identity, no EF, no `/Admin/Users`. Tests: login 302 vs `/api` 401 JSON; csrf-smoke 400 JSON; lockout after 5 failures; hash never equals plaintext.
- **Dependencies:** PR-01
- **Description:** Unauthenticated pages redirect to login. Unauthenticated `/api` returns 401 JSON with no `Location`. Seeded admin can sign in. Extra operators via Tools writing `users.json`.

### PR-03 — Plex HttpClient and status API

- **Title:** `feat: IPlexClient (identity, GET /, sections) and /api/status`
- **Files/components:** `PlexOptions` + `PlexOptionsValidator` (`ValidateOnStart`, reject `plex.direct`); **no** cert-bypass handler; `IPlexClient` / `PlexClient` via `AddHttpClient` (per-call `CancelAfter`, `GetWithRetry` for GET only, relative URIs starting with `/`, token per-request header); PMS DTOs with `[JsonPropertyName]` + `FlexibleStringJsonConverter`; **separate** `PlexJson.Options` (not MVC camelCase); `StatusApiController`; tests: fake handler for `/identity`, `GET /` 401 vs 200 `allowMediaDeletion`, numeric `id` deserializes to string, token redaction, BaseAddress trailing-slash + `/identity`, `plex.direct` BaseUrl fails validation.
- **Dependencies:** PR-02
- **Description:** Distinguishes unreachable vs token rejected. Token header-only. No live PMS in CI. User-secrets documented for `Plex:Token`.

### PR-04 — Dashboard React page

- **Title:** `feat: dashboard page showing reachability, token validity, allowMediaDeletion, libraries`
- **Files/components:** `HomeController.Index`; `Views/Home/Index.cshtml`; `ClientApp/src/pages/dashboard`; `shared/api.ts`; `shared/csrf.ts` (header helper).
- **Dependencies:** PR-03
- **Description:** Razor mounts `dashboard.js`. Shows host:port (not token), version, machine id, flags, movie/show library names.

### PR-05 — Movies list

- **Title:** `feat: paged movie list from Plex movie sections`
- **Files/components:** `MoviesController`; `MoviesApiController`; `GetSectionItemsAsync` (`type=1`); movies React table; pagination + title search; `GET /api/libraries` + `LibraryDto`; link to `/Media/{id}`.
- **Dependencies:** PR-04
- **Description:** Multiple movie libraries via `sectionKey`. Enforces container pagination. Tests pagination query construction.

### PR-06 — TV shows, seasons, episodes

- **Title:** `feat: TV show list and season/episode drill-down`
- **Files/components:** `ShowsController` (Index/Details/Season); `ShowsApiController` / `MetadataApiController.Children`; `GetChildrenAsync`; React `shows`, `showDetail`, `seasonDetail`; routes already in PR-01; extra routing tests (`/Shows/Index` vs `/Shows/123`).
- **Dependencies:** PR-05
- **Description:** No client-side router. No delete on show/season pages. Episode rows link to `/Media/{id}`.

### PR-07 — Media file inspector

- **Title:** `feat: media detail page with paths, codecs, streams, SSRF-safe thumb`
- **Files/components:** `MediaController.Details`; `MetadataApiController.Get` / `Thumb`; mapper to `MediaDetailDto` including `confirmationDisplay`; React `mediaDetail`; thumb resolves metadata `Thumb` against PMS base.
- **Dependencies:** PR-05, PR-06
- **Description:** Movies and episodes show part paths and codec tables. Shows/seasons show counts and child links, no Delete. Tests reject absolute off-host thumbs.

### PR-08 — Audit log (read-only)

- **Title:** `feat: audit.jsonl file and audit page`
- **Files/components:** `DeleteAuditEntry` + `IAuditStore` / `JsonlFileAuditStore`; `AuditController`; `AuditApiController`; React `audit`; no writes except empty file.
- **Dependencies:** PR-02
- **Description:** Authenticated users can page the audit log. Independent of Plex mutations. Mergeable before delete exists.

### PR-09 — Confirmed item/version delete

- **Title:** `feat: confirmed Plex delete (movie/episode and media version)`
- **Files/components:** `IMediaDeleteService` / `MediaDeleteService` (injected `IAuditStore` + **`IOptions<FeatureOptions>`**); `POST /api/metadata/{ratingKey}/delete` with `[Authorize]` + `[ValidateAntiForgeryToken]` + `[FromBody]`; `ConfirmDeleteModal`; `Features:EnableDelete` (example remains **false**); `ConfirmationDisplay`; `JsonStringEnumConverter`. Tests: title mismatch, wrong mediaId, **omitted `mode` → 400 `invalid_mode`**, show type rejected, audit line written on failure, **no retry** on DELETE, `[FromBody]` populates request, unauthenticated POST → 401 JSON no Location, csrf missing → 400 JSON.
- **Dependencies:** PR-07, PR-08
- **Description:** Cancel is default; type the display string. Production keeps `EnableDelete=false` until junk-file rehearsal. CSRF is applied here on a real mutation (smoke existed in PR-02).

### PR-10 — Empty trash

- **Title:** `feat: empty-trash per library with title confirmation and audit`
- **Files/components:** `POST /api/libraries/{sectionKey}/empty-trash`; `EmptyTrashRequest`; `RefreshSectionAsync` POST+GET fallback (do not wait); dashboard button; audit `Action=EmptyTrash`.
- **Dependencies:** PR-09
- **Description:** Maintenance path after files were removed outside Plex. Same feature flag; any authenticated operator.

### PR-11 — Hardening and release polish

- **Title:** `chore: security headers, log redaction, Compose runbook, env-var token`
- **Files/components:** security header middleware; Serilog token redaction; README first-run (VS Open + F5 Compose, `.env`, `host.docker.internal:32400`, Tools against `data/users.json`, no Admin UI) + rollback + **backup `plexmgmt-data`**; non-root runtime user already in Dockerfile; HTTP health endpoint for Compose; 404/500 Razor pages that do not leak tokens; Production 404 for csrf-smoke; optional `web.config` ANCM sample (hosting only, alternate IIS).
- **Dependencies:** PR-10
- **Description:** Production checklist. No new features. After this PR the app is eligible for Compose (primary) or IIS in-process (alternate) against a real PMS with the delete flag still operator-controlled.
