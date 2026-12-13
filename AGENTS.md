# AGENTS.md

Short orientation for working on **StartSCH** (the BME & Schönherz Dormitory news/events aggregator by Kir-Dev). See [README.md](README.md) for full setup and contributor docs.

## Stack & Layout
- `StartSCH.slnx`: .NET 10 solution (`global.json` pins SDK 10.x).
- `StartSch/`: ASP.NET Core + Blazor (mostly static SSR, selective Interactive Server/WASM), EF Core (SQLite in dev, PostgreSQL in prod, NodaTime), Lit web components + Material Web (`@material/web`), bundled with Bun.
  - `Program.cs`: DI, auth (AuthSCH OIDC / dev login fallback), dual DB wiring (`SqliteDb` / `PostgresDb`), modules, background tasks.
  - `Components/Pages/`, `Components/Shared/`, `Components/Layout/`: Blazor UI (Hungarian user-facing copy).
  - `Data/`: EF Core entities (`Page`, `Category`, `Event`, `Post`, `Interest`, `User`, `BackgroundTask`), `Db.cs`, `SqlQueries.cs`, and `Migrations/{Sqlite,Postgres}/`.
  - `Modules/`: Sync modules (`SchPincer`, `Cmsch`, `CinemaCity`, `EtkBmeHu`, `PortalVikBmeHu`, `SchBody`, `VikBmeHu`, `VikHk`), enabled via `StartSch:EnabledModules:*`.
  - `Services/`: `AuthorizationService`, `EventService`, `PostService`, `InterestService`, `FontCache`, `IcsService`, `PersonalCalendarService`, etc.
  - `js/`, `css/`: TypeScript (Lit components, signals, HTMX) and Material 3 design tokens (`css/tokens/`).
- `StartSch.Wasm/`: Shared Razor components (`Card`, `Heading`, personal calendar UI) and helpers (`DateFormatter`) used on both server and client.
- `StartSch.Tests/`: MSTest unit tests.

## Common Commands
- Run locally (SQLite, no config needed; `dotnet build` automatically runs `bun install` + `bun run build`):
  - `cd StartSch && dotnet run` (default HTTP URL from `Properties/launchSettings.json`: `http://localhost:5264`)
  - Hot reload: `dotnet watch` + `bun watch` in two terminals.
- Build & test:
  - `dotnet build StartSCH.slnx`
  - `dotnet test StartSCH.slnx` (note: `DateFormatterTests` checks Hungarian abbreviated day names and is sensitive to host ICU/CLDR versions).
- EF Core migrations (always generate **both** providers; migrations apply automatically on startup):
  - `cd StartSch`
  - `dotnet ef migrations add --context SqliteDb <Name>`
  - `dotnet ef migrations add --context PostgresDb <Name>`

## Key Conventions & Gotchas
- **Material Symbols font subsetting (`StartSch/Services/FontCache.cs`)**: Every `<md-icon>` name used in Razor/TS must be listed in `FontCache.FontRequests` **in strict alphabetical order** (Google Fonts CSS2 API rejects unsorted `icon_names`).
- **Typography (`StartSch/css/base.css`)**: Base body/heading styles intentionally default to ugly monospace so missing typography stands out. Always wrap prose in `.html-content` or apply `.typescale-*` classes (`css/typescale.css`).
- **Fragment links (`<base href="/"/>`)**: `DocumentLayout.razor` sets `<base href="/"/>`, so in-page anchors must include the path (e.g., `/contribute#kir-dev`, not `#kir-dev`).
- **Database lifetimes**: Inject `Db` in static SSR pages/controllers; inject `IDbContextFactory<Db>` in interactive Blazor components. Use NodaTime `Instant` (UTC everywhere).
- **UI components**: Prefer M3 color tokens (`css/tokens/md-sys-col.css` — supports light & dark mode) and `<expressive-button>` (`README.md` documents size/shape/color classes and `trailing-icon`).
- **PRs & AI policy**: Keep PRs small, focused, and squash-mergeable. Follow [How to Write a Git Commit Message](https://cbea.ms/git-commit/). Every submitted line must be clean, idiomatic, and maintainable.
