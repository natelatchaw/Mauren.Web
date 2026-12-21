# Mauren.Web — Engineering Roadmap & Refactoring Guide

> **Repository Baseline (as of audit)**
> - **Branch:** `release/v0.1.0` → `main`
> - **Version:** `0.1.0-preview.1` *(active release target: `0.1.0`)* | **Runtime / TFM:** `net11.0` (Blazor SSR + Enhanced Navigation, `Discord.Net 3.20.2`, `Mauren.Extensions.Plugins 0.3.1`, Linux Docker / Unraid) | **Tests:** `30` (`test/Mauren.Discord.Infrastructure.Tests/`)
> - **Projects / Modules:** `Mauren.Discord.Core`, `Mauren.Discord.Application`, `Mauren.Discord.Infrastructure`, `Mauren.Discord.UI`, `Mauren.Web`
> - **Companion Spec:** Plugin authoring contracts live in [`INTERFACE.md`](INTERFACE.md).
>
> **Versioned Roadmaps Convention:** Root `ROADMAP.md` tracks the active release. No past archives or upcoming `docs/roadmaps/v*.md` files exist yet. On release, archive this file to `docs/roadmaps/v{X.Y.Z}.md` and promote the next release roadmap to `ROADMAP.md`.

---

> **Workflow Protocol:** See [`PROTOCOL.md`](PROTOCOL.md) for how to use this roadmap with an AI orchestrator.

---

## Recommended Plan (Dependency-Ordered)

Work in this order to resolve the production `50035` command sync incident first, avoid reworking code twice, and unlock scoped DI before authorization:

1. [x] **Phase 1 — P0 Command Sync & Plugin Lifecycle Safety:**
   - [x] `BUG-01` *(root — `ModuleRepository` pre-flight validation & incident diagnostics)*
   - [x] `CONC-01` ← `BUG-01` *(serialize `ModuleRepository`, filter nested `[Group]` submodules, rollback & orphan sweep)*
   - [x] `BUG-08` ← `BUG-01` *(modal ambiguity detection)*
   - [x] `BUG-02` *(root — `PluginRepository` string keying, `.deps.json` via `ScanAsync`, 0-plugin error)*
   - [x] `CONC-02` ← `BUG-02` *(serialize `PluginRepository` lifecycle & unique entry assembly names)*
   - [x] `CONC-03` *(root — tombstone `.trashed-*` directory deletion & startup sweep)*
   - [x] `CONC-04` ← `CONC-02`, `CONC-03` *(upload deduplication & atomic upgrade)*
2. [ ] **Phase 2 — P1 Core DI, State & Lifecycle Correctness:**
   - [x] `BUG-03` *(root — `IDispatcher` Scoped lifetime, prerequisite for `FEAT-05`)*
   - [ ] `BUG-05` *(root — `OptionsProvider` safety, prerequisite for `FEAT-01`)*
   - [ ] `BUG-06` *(root — `Token.razor` `Result` check, prerequisite for `ARCH-02`)*
   - [ ] `CONC-05` *(root — singleton event leaks in `InteractionHandler` & `BotWorker`)*
   - [ ] `CONC-06` ← `CONC-05` *(`BotWorker.StopClientAsync` shutdown token)*
   - [ ] `DEVX-01` *(root — secrets/Docker hygiene)*
   - [ ] `FEAT-06` ← `DEVX-01` *(`GET /healthz` endpoint for Docker/Unraid)*
3. [ ] **Phase 3 — P1 Command Management Console & Contract Enforcement:**
   - [ ] `FEAT-01` ← `CONC-01`, `BUG-05` *(persistent `Content/commands.json` local state & runtime blocking)*
   - [ ] `FEAT-02` ← `FEAT-01` *(individual deploy/unsync & disabled-aware bulk sync)*
   - [ ] `FEAT-03` ← `FEAT-02` *(remote Discord inspection & duplicate remediation workflows)*
   - [ ] `PERF-01` *(root — consolidate `GetGuildsQuery` & eliminate N+1 `GetUsersAsync()`)*
   - [ ] `FEAT-04` ← `FEAT-03`, `PERF-01` *(plugin-grouped UI at `/discord/plugins/commands`)*
   - [ ] `ARCH-01` ← `BUG-01` *(external plugin audit & `INTERFACE.md` update)*
4. [x] **Phase 4 — P1 Admin Area & OIDC RBAC:**
   - [x] `BUG-04` *(root — fail-closed `Policies.Administrator` & OIDC role mapping)*
   - [x] `FEAT-05` ← `BUG-03`, `BUG-04` *(`/admin/*` migration, 3-layer defense-in-depth auth, user-scoped plugin navbar)*
5. [ ] **Phase 5 — P1/P2 Architecture, Cleanup & Hygiene:**
   - [ ] `ARCH-02` ← `BUG-06` *(immutable `Result` & unified validation error channel)*
   - [ ] `ARCH-03` ← `CONC-06` *(shared reactive options worker helper)*
   - [ ] `ARCH-04` ← `CONC-06` *(`BotWorkerController.SendCommandAsync` → `ValueTask`)*
   - [ ] `ARCH-05` ← `CONC-05` *(deduplicate `LoggerBindingService`)*
   - [ ] `BUG-07` ← `CONC-05` *(`InteractionCommandErrorHandler` fixes)*
   - [ ] `ARCH-07` ← `CONC-02` *(Clean Architecture boundaries: `PluginMetadata`, `IGuild` DTOs)*
   - [ ] `ARCH-08` *(root — remove orphaned folder, stray SQLite artifacts, dead code & decide `BotDbContext`)*
   - [ ] `ARCH-06` ← `ARCH-08` *(namespace pollution & duplicate `ServiceCollectionExtensions`)*
   - [ ] `DEVX-02` ← `ARCH-08` *(standardize `Mauren.Discord.UI.csproj` & Bootstrap Icons SRI hash)*
6. [ ] **Phase 6 — Automated Regression Tests & Follow-Ups:**
   - [ ] `TEST-01` ← `CONC-01`, `CONC-04`, `BUG-03`, `BUG-08`, `ARCH-02`, `FEAT-04`, `FEAT-05` *(`test/Mauren.Discord.Infrastructure.Tests/`)*
   - [ ] `FEAT-07` ← `ARCH-01` *(optional follow-up: narrow `IPluginInteractionExecutor` facade)*

```mermaid
flowchart TD
    classDef done fill:#1e4620,stroke:#4caf50,color:#e8f5e9
    classDef todo fill:#1f2937,stroke:#60a5fa,color:#f3f4f6
    classDef optional fill:#2d2638,stroke:#a78bfa,color:#f3e8ff,stroke-dasharray: 4 3

    subgraph P1["Phase 1 — P0 Command Sync & Plugin Lifecycle"]
        BUG01["BUG-01: Pre-flight duplicate validation"]:::done
        CONC01["CONC-01: ModuleRepository lock & rollback"]:::done
        BUG08["BUG-08: Modal ambiguity guard"]:::done
        BUG02["BUG-02: PluginRepository keying & ScanAsync"]:::done
        CONC02["CONC-02: PluginRepository lock & dedup"]:::done
        CONC03["CONC-03: Tombstone directory deletion"]:::done
        CONC04["CONC-04: Upload dedup & atomic upgrade"]:::done
    end

    subgraph P2["Phase 2 — P1 DI, Lifecycle & Ops"]
        BUG03["BUG-03: Scoped IDispatcher"]:::done
        BUG05["BUG-05: OptionsProvider safety"]:::todo
        BUG06["BUG-06: Token.razor Result check"]:::todo
        CONC05["CONC-05: Singleton event leaks"]:::todo
        CONC06["CONC-06: BotWorker shutdown token"]:::todo
        DEVX01["DEVX-01: Secrets & Docker hygiene"]:::todo
        FEAT06["FEAT-06: GET /healthz endpoint"]:::todo
    end

    subgraph P3["Phase 3 — P1 Command Management & Contract"]
        FEAT01["FEAT-01: Local command state store"]:::todo
        FEAT02["FEAT-02: Individual deploy/unsync"]:::todo
        FEAT03["FEAT-03: Remote duplicate remediation"]:::todo
        PERF01["PERF-01: Shared GetGuildsQuery"]:::todo
        FEAT04["FEAT-04: Plugin-grouped Commands UI"]:::todo
        ARCH01["ARCH-01: External plugin audit & SPEC"]:::todo
    end

    subgraph P4["Phase 4 — P1 Admin Area & OIDC RBAC"]
        BUG04["BUG-04: Fail-closed OIDC policies"]:::done
        FEAT05["FEAT-05: /admin/* & 3-layer auth"]:::done
    end

    subgraph P5["Phase 5 — P1/P2 Architecture, Cleanup & Hygiene"]
        ARCH02["ARCH-02: Immutable Result & validation"]:::todo
        ARCH03["ARCH-03: ReactiveOptionsWorker base"]:::todo
        ARCH04["ARCH-04: SendCommandAsync ValueTask"]:::todo
        ARCH05["ARCH-05: LoggerBindingService cleanup"]:::todo
        BUG07["BUG-07: InteractionCommandErrorHandler"]:::todo
        ARCH07["ARCH-07: Clean Architecture boundaries"]:::todo
        ARCH08["ARCH-08: Dead code & stubs cleanup"]:::todo
        ARCH06["ARCH-06: Namespace & DI cleanup"]:::todo
        DEVX02["DEVX-02: RCL csproj & SRI hash"]:::todo
    end

    subgraph P6["Phase 6 — Tests & Optional Follow-Ups"]
        TEST01["TEST-01: Automated regression suite"]:::todo
        FEAT07["FEAT-07 (optional): IPluginInteractionExecutor"]:::optional
    end

    %% Command sync & management chain
    BUG01 --> CONC01
    BUG01 --> BUG08
    BUG01 --> ARCH01
    BUG05 --> FEAT01
    CONC01 --> FEAT01
    FEAT01 --> FEAT02
    FEAT02 --> FEAT03
    FEAT03 --> FEAT04
    PERF01 --> FEAT04
    ARCH01 -.-> FEAT07

    %% Plugin lifecycle chain
    BUG02 --> CONC02
    CONC02 --> CONC04
    CONC03 --> CONC04
    CONC02 --> ARCH07

    %% Auth & admin chain
    BUG03 --> FEAT05
    BUG04 --> FEAT05

    %% Error & Result chain
    BUG06 --> ARCH02

    %% Hosting, ops & hygiene chains
    CONC05 --> CONC06
    CONC05 --> ARCH05
    CONC05 --> BUG07
    CONC06 --> ARCH03
    CONC06 --> ARCH04
    DEVX01 --> FEAT06
    ARCH08 --> ARCH06
    ARCH08 --> DEVX02

    %% Verification convergence
    CONC01 --> TEST01
    CONC04 --> TEST01
    BUG03 --> TEST01
    BUG08 --> TEST01
    ARCH02 --> TEST01
    FEAT04 --> TEST01
    FEAT05 --> TEST01
```

---

## Master Index

| ID | Priority | Status | Depends On | Area / Package | Summary |
| :--- | :---: | :---: | :--- | :--- | :--- |
| `BUG-01` | **P0** | [x] | — | `Core` / `Application` / `Infrastructure` | Fix `50035` duplicate command sync with domain models, pre-flight validation & audit logging |
| `BUG-02` | **P0** | [x] | — | `Infrastructure` | Fix `PluginRepository` `IFileInfo` reference keying, `.deps.json` probing & silent 0-plugin loads |
| `BUG-03` | **P1** | [x] | — | `Application` | Fix `IDispatcher` captive dependency (`AddSingleton` → `AddScoped`) & unused `_logger` |
| `BUG-04` | **P1** | [x] | — | `Web` | Fix omitted `Policies.Administrator` throwing when `OIDC_ADMIN_ROLES` is empty |
| `BUG-05` | **P1** | [ ] | — | `Infrastructure` | Fix `OptionsProvider` in-place mutation on failed write & missing parent directory creation |
| `BUG-06` | **P1** | [ ] | — | `UI` | Fix `Token.razor` discarding `Result` from `Dispatcher.DispatchAsync` |
| `BUG-07` | **P2** | [ ] | `CONC-05` | `Infrastructure` | Fix `InteractionCommandErrorHandler` spacing, `ModuleInfo.Name` & unused `_client` |
| `BUG-08` | **P2** | [x] | `BUG-01` | `Infrastructure` | Replace `.SingleOrDefault()` in `InteractionHandler.SearchModalCommand` with ambiguity guard |
| `CONC-01` | **P0** | [x] | `BUG-01` | `Infrastructure` | Serialize `ModuleRepository`, filter nested `[Group]` submodules, atomic rollback & orphan sweep |
| `CONC-02` | **P0** | [x] | `BUG-02` | `Infrastructure` | Serialize `PluginRepository` lifecycle mutations & enforce unique entry assembly names |
| `CONC-03` | **P0** | [x] | — | `Infrastructure` | Tombstone-safe `.trashed-*` directory rename, retry & startup sweep in `PluginArchiveManager` |
| `CONC-04` | **P0** | [x] | `CONC-02`, `CONC-03` | `Application` | Deduplicate / atomically upgrade duplicate plugin archives & clean up invalid `.zip` uploads |
| `CONC-05` | **P1** | [ ] | — | `Infrastructure` | Unsubscribe singleton events in `InteractionHandler` & `BotWorker` on shutdown |
| `CONC-06` | **P1** | [ ] | `CONC-05` | `Infrastructure` | Stop passing already-cancelled `stoppingToken` into `BotWorker.StopClientAsync` |
| `ARCH-01` | **P1** | [ ] | `BUG-01` | `INTERFACE.md` / External Plugins | Audit plugins for legacy `AddModulesAsync` calls & forbid direct mutation in `INTERFACE.md` |
| `ARCH-02` | **P2** | [ ] | `BUG-06` | `Application` / `UI` | Make `Result` immutable & unify `Result` vs. `ValidationException` error channel |
| `ARCH-03` | **P2** | [ ] | `CONC-06` | `Infrastructure` | Extract shared reactive options worker helper from `BotWorker` & `PluginWorker` |
| `ARCH-04` | **P2** | [ ] | `CONC-06` | `Infrastructure` | Simplify `BotWorkerController.SendCommandAsync` from `ValueTask<ValueTuple>` to `ValueTask` |
| `ARCH-05` | **P2** | [ ] | `CONC-05` | `Infrastructure` | Deduplicate `LoggerBindingService` handlers & throw `ArgumentOutOfRangeException` |
| `ARCH-06` | **P2** | [ ] | `ARCH-08` | `Web` / `Application` / `Infrastructure` | Fix third-party/global namespace pollution & merge duplicate `ServiceCollectionExtensions` |
| `ARCH-07` | **P2** | [ ] | `CONC-02` | `Core` / `Application` / `UI` | Decouple `PluginMetadata.Icon` from `IFileInfo` & map `Discord.IGuild` to pure DTOs |
| `ARCH-08` | **P2** | [ ] | — | Solution-Wide | Remove orphaned folder, stray SQLite artifacts, dead code & decide on `BotDbContext` |
| `PERF-01` | **P1** | [ ] | — | `Application` / `UI` | Consolidate duplicate `GetGuildsQuery` & remove N+1 `GetUsersAsync()` calls |
| `FEAT-01` | **P1** | [ ] | `CONC-01`, `BUG-05` | `Core` / `Application` / `Infrastructure` | Persistent local command state (`Content/commands.json`) & runtime blocking |
| `FEAT-02` | **P1** | [ ] | `FEAT-01` | `Application` / `Infrastructure` | Individual command deploy/unsync & disabled-aware bulk sync |
| `FEAT-03` | **P1** | [ ] | `FEAT-02` | `Application` | Remote Discord command inspection & cross-scope duplicate remediation workflows |
| `FEAT-04` | **P1** | [ ] | `FEAT-03`, `PERF-01` | `UI` | Nested plugin-grouped command management UI at `/discord/plugins/commands` |
| `FEAT-05` | **P1** | [x] | `BUG-03`, `BUG-04` | `Web` / `UI` / `Application` | Migrate admin area to `/admin/*`, enforce 3-layer OIDC RBAC & user-scoped plugin nav |
| `FEAT-06` | **P1** | [ ] | `DEVX-01` | `Web` | Add anonymous `GET /healthz` endpoint for container health monitoring |
| `FEAT-07` | **P2** | [ ] | `ARCH-01` | `Web` / `INTERFACE.md` | *(Optional)* Narrow `IPluginInteractionExecutor` facade for unrouted plugin interactions |
| `TEST-01` | **P2** | [ ] | `CONC-01`, `CONC-04`, `BUG-03`, `BUG-08`, `ARCH-02`, `FEAT-04`, `FEAT-05` | `Test` | Create `test/Mauren.Discord.Infrastructure.Tests/` covering Phases 1–6 invariants |
| `DEVX-01` | **P1** | [ ] | — | Docker / Git | Ensure `Content/data.json` is excluded & simplify `Dockerfile` config copy |
| `DEVX-02` | **P2** | [ ] | `ARCH-08` | `UI` / `Web` | Standardize `Mauren.Discord.UI.csproj` (`ImplicitUsings`, `wwwroot`) & add SRI hash in `App.razor` |

---

## 1. Bugs & Correctness Defects

### [x] `BUG-01` (`P0`) — Fix `50035: APPLICATION_COMMANDS_DUPLICATE_NAME` with Pre-Flight Validation & Diagnostics
- **Files & Symbols:**
  - `src/Mauren.Discord.Core/CommandMetadata.cs` *(create)*
  - `src/Mauren.Discord.Application/Abstractions/Modules/IModuleRepository.cs` (`GetLoadedCommandsAsync`, `ValidateCommandsAsync`)
  - `src/Mauren.Discord.Infrastructure/Modules/ModuleRepository.cs` (`SyncCommandsAsync`)
- **Problem / Current Behavior:**
  - Clicking **Sync** (Guild or Global) on `/discord/plugins/commands` flows through `Commands.razor` (`SyncCommandsAsync`) → `SyncPluginsCommandHandler` → `ModuleRepository<TContract>.SyncCommandsAsync` → `InteractionService.RegisterCommandsToGuildAsync(guildId, deleteMissing: true)` and returns:
    ```text
    The server responded with error 50035: Invalid Form Body
    Inner Errors: APPLICATION_COMMANDS_DUPLICATE_NAME: Application command names must be unique
    ```
  - Global vs. Guild overlap does **not** trigger `50035` (that causes visual duplicates, handled by `FEAT-03`). `50035` guarantees `_moduleDefs` emits **≥2 top-level commands of the same `ApplicationCommandType` (`Slash`, `User`, `Message`) with the same case-insensitive name**.
  - **All 6 OS-agnostic pathways producing duplicates in production:**
    1. Host + plugin double registration via `InteractionService.AddModulesAsync` (skips `_typedModuleDefs.ContainsKey`, observed in `Plugin.Audio`'s legacy `PluginRegistrationService`).
    2. Duplicate side-by-side plugin uploads under fresh `Path.GetRandomFileName()` directories (distinct `RuntimeType`s bypass `ContainsKey`).
    3. Nested `[Group]` submodule double registration (`PluginTypeDiscoverer` returns `IsNestedPublic` types).
    4. Cross-plugin / intra-plugin top-level command name collisions silently accepted on load.
    5. Tracking leaks and unsynchronized state in `ModuleRepository` and `PluginRepository`.
    6. Windows direct ALC file locks leaving partial zombie directories *(mitigated in `0.3.1` via `UseShadowCopying()`; tombstone delete tracked in `CONC-03`)*.
  - **Immediate production diagnostic checklist (before code changes land):**
    1. Inspect `/app/Content/Plugins` on the production `mauren-content` volume for multiple subdirectories containing the same `Plugin.*.dll`.
    2. Verify whether any deployed plugin calls `InteractionService.AddModulesAsync` / `AddModuleAsync` in a hosted service or `Startup`.
    3. Check installed plugins for overlapping top-level command/group names or `public` nested `[Group]` classes.
- **Architectural Design Direction & Learning Topics:**
  - Add `LoadedCommandMetadata` (`Name`, `CommandType`, `GroupName`, `ModuleName`, `AssemblyName`, `PluginId`, `IsTrackedByHost`) and `CommandConflict` (`CommandName`, `CommandType`, `Sources`).
  - Verify `DiscordSocketClient` is logged in/connected before calling Discord REST.
  - Detect & reconcile untracked modules (`_interactionService.Modules.Where(m => !m.IsSubModule)` vs. `_providers.Keys`).
  - Pre-validate duplicates mirroring Discord.Net's projection (`IsSlashGroup`, standalone `SlashCommandInfo` + `IgnoreGroupNames`, `ContextCommandInfo`) grouped by `(CommandType, Name)` (`StringComparer.OrdinalIgnoreCase`). Log full conflict table and abort before calling Discord REST.
  - Emit sync audit log with exact command count and names pushed to Guild or Global.
- **Acceptance Criteria:**
  - Duplicate top-level commands fail locally before Discord REST with exact command name(s) and owning plugin/module(s).
  - Unconnected Discord client fails fast with a clear error message.
  - Every sync logs exact command count and names pushed.

### [x] `BUG-02` (`P0`) — Fix `PluginRepository` Reference-Equality Keying, `.deps.json` Selection & Silent Failures
- **Files & Symbols:**
  - `src/Mauren.Discord.Infrastructure/Plugins/PluginRepository.cs` (`_registry`, `LoadAsync`)
- **Problem / Current Behavior:**
  1. `_registry` uses `ConcurrentDictionary<IFileInfo, PluginRegistration>` (reference equality), allowing duplicate registrations that break `GetMetadata(pluginId)`'s `.SingleOrDefault()`.
  2. `LoadAsync(subpath)` manually probes every `*.dll` instead of using `.deps.json`-guided entry-point selection.
  3. Loading 0 valid plugins silently succeeds.
- **Architectural Design Direction & Learning Topics:**
  - Replace `_registry` with `ConcurrentDictionary<String, PluginRegistration>` keyed by normalized `pluginId`.
  - In `Mauren.Extensions.Plugins` `0.3.1`, `IPluginLoader<TContract>.ScanAsync(fileProvider, subpath)` already handles `.deps.json` filtering natively, and `IPluginContext<TContract>` exposes `EntryAssembly`, `SourceFile`, and `LoadedAt` (plus `IPluginLoader.TryGetPlugin`).
  - Throw/fail when `LoadAsync(subpath)` discovers 0 valid plugins.
- **Acceptance Criteria:**
  - Normalized `String` keying prevents duplicate `_registry` entries.
  - Bundled dependency DLLs are not probed as plugin candidates.
  - Empty/invalid plugin directories fail explicitly rather than silently succeeding.

### [x] `BUG-03` (`P1`) — Fix `IDispatcher` Captive Dependency Bug (`AddSingleton` → `AddScoped`)
- **Files & Symbols:**
  - `src/Mauren.Discord.Application/Extensions/ServiceCollectionExtensions.cs` (line 33)
  - `src/Mauren.Discord.Application/Dispatcher.cs`
- **Problem / Current Behavior:**
  - `services.AddSingleton<IDispatcher, Dispatcher>()` binds `Dispatcher` to the root `IServiceProvider`. Any `Scoped` service injected into a handler, validator, or `IPipelineBehavior` (such as `ICurrentUser`, `IAuthorizationService` for `FEAT-05`, or `DbContext`) throws `InvalidOperationException: Cannot resolve scoped service from root provider`.
  - `_logger` field in `Dispatcher.cs:17` is unused.
- **Architectural Design Direction & Learning Topics:**
  - Change to `services.AddScoped<IDispatcher, Dispatcher>()` so dispatchers match HTTP/circuit request scope.
  - Remove or use `_logger`.
- **Acceptance Criteria:**
  - Handlers and pipeline behaviors can resolve scoped services (`ICurrentUser`, `IAuthorizationService`) without root-provider exceptions.

### [x] `BUG-04` (`P1`) — Fix Missing `Policies.Administrator` Registration & OIDC Group Claim Mapping
- **Files & Symbols:**
  - `src/Mauren.Web/DependencyInjection.cs` (lines 160–173)
- **Problem / Current Behavior:**
  - `Policies.Administrator` is currently omitted when `roleMappings.Administrator` is empty, throwing `InvalidOperationException` at runtime on any `[Authorize(Policy = "Administrator")]` or `<AuthorizeView Policy="Administrator">`.
- **Architectural Design Direction & Learning Topics:**
  - Always register `Policies.Administrator` (fail-closed: `RequireAssertion(_ => false)` + startup warning when `adminRoles.Length == 0`) and `Policies.User` (admins inherit user access).
  - When `GetClaimsFromUserInfoEndpoint = true` and `MapInboundClaims = false`, map `claimMapping.RoleClaimType` (handling both string and JSON array payloads) so Authentik/Keycloak/Authelia/Entra ID groups populate `IsInRole(...)`.
- **Acceptance Criteria:**
  - Empty `OIDC_ADMIN_ROLES` fails closed cleanly with a startup warning and zero runtime exceptions.
  - Both single-string and JSON-array OIDC group/role claims evaluate correctly.

### [ ] `BUG-05` (`P1`) — Fix `OptionsProvider<TOptions>` Mutation & Missing Directory Edge Cases
- **Files & Symbols:**
  - `src/Mauren.Discord.Infrastructure/Configuration/OptionsProvider.cs` (lines 117–122, 176–204)
- **Problem / Current Behavior:**
  - `UpdateAsync` mutates `_optionsMonitor.CurrentValue` in-place; if `SaveChangesInternalAsync` fails partway, in-memory options remain dirty/out-of-sync with disk.
  - Empty `if (fileInfo.Exists is false) { }` dead block (lines 176–179); if the parent directory of `Content/data.json` does not exist yet, `new FileStream(temporaryPath, ...)` throws `DirectoryNotFoundException`.
- **Architectural Design Direction & Learning Topics:**
  - Call `Directory.CreateDirectory(Path.GetDirectoryName(physicalPath)!)` before writing `temporaryPath`.
  - Clone or reload on failure so failed writes do not corrupt in-memory state.
- **Acceptance Criteria:**
  - Writing to a missing parent directory creates it safely.
  - A simulated write failure leaves in-memory options consistent with disk.

### [ ] `BUG-06` (`P1`) — Check Returned `Result` in `Token.razor`
- **Files & Symbols:**
  - `src/Mauren.Discord.UI/Features/Configuration/Token.razor` (line 102)
- **Problem / Current Behavior:**
  - `await Dispatcher.DispatchAsync(command);` discards the returned `Result`, displaying `"Token updated successfully."` even when the handler returned `Result.Failure(...)`.
- **Architectural Design Direction & Learning Topics:**
  - Inspect `result.IsSuccess` and surface `result.Error` when failed.
- **Acceptance Criteria:**
  - Failed token updates show an error alert instead of a false success banner.

### [ ] `BUG-07` (`P2`) — Fix `InteractionCommandErrorHandler` Formatting, Module Name & Unused Field
- **Files & Symbols:**
  - `src/Mauren.Discord.Infrastructure/Interactions/InteractionCommandErrorHandler.cs` (lines 62, 98, 119–120)
- **Problem / Current Behavior:**
  1. Lines 119–120 concatenate `"Something went wrong."` + `"Check the logs..."` with no space.
  2. Line 98 passes `commandInfo.Module` (`ModuleInfo` object) instead of `commandInfo.Module.Name`.
  3. Line 62 injects unused `_client`.
- **Architectural Design Direction & Learning Topics:**
  - Add missing space, pass `commandInfo.Module.Name`, and remove unused `_client`.
- **Acceptance Criteria:**
  - Error embeds display clean spacing and module name with no unused fields.

### [x] `BUG-08` (`P2`) — Harden `InteractionHandler.SearchModalCommand` Against Duplicate Modals
- **Files & Symbols:**
  - `src/Mauren.Discord.Infrastructure/Interactions/InteractionHandler.cs` (lines 175–186)
- **Problem / Current Behavior:**
  - Uses `.SingleOrDefault()`, which throws an opaque `InvalidOperationException` when duplicate modal handlers exist.
- **Architectural Design Direction & Learning Topics:**
  - Replace `.SingleOrDefault()` with explicit ambiguity detection and logging of the colliding modal modules.
- **Acceptance Criteria:**
  - Duplicate modal matches log the colliding modules instead of throwing an opaque exception.

---

## 2. Concurrency, Lifecycle & Clean-Unload Hardening

### [x] `CONC-01` (`P0`) — Serialize `ModuleRepository`, Filter Nested Submodules, Atomic Rollback & Orphan Sweep
- **Files & Symbols:**
  - `src/Mauren.Discord.Infrastructure/Modules/ModuleRepository.cs` (`LoadModulesAsync`, `UnloadModulesAsync`, `SyncCommandsAsync`)
- **Problem / Current Behavior:**
  - Shared mutable state (`_registry`, `_providers`, `_interactionService`) is unsynchronized.
  - Nested `public` `[Group]` types are added both by parent `ModuleClassBuilder.BuildSubModules` and directly by `LoadModulesAsync`.
  - Partial failure/cancellation after `AddModuleAsync` leaves orphaned modules.
  - Rogue `AddModulesAsync` modules remain pinned in `_interactionService` after unload.
- **Architectural Design Direction & Learning Topics:**
  - Guard all mutations with a single `SemaphoreSlim _syncLock = new(1, 1)`.
  - Filter nested types: `!t.IsNested || !typeof(IInteractionModuleBase).IsAssignableFrom(t.DeclaringType)`.
  - Idempotent reload guard: unload existing modules if `_registry.ContainsKey(pluginContext.Id)`.
  - Atomic rollback on failed `TryAdd` or mid-loop exception/cancellation.
  - Load-time collision warning logging.
  - On unload, scan `_interactionService.Modules` for any remaining `ModuleInfo` originating from the unloading plugin's assemblies, warn, and remove.
- **Acceptance Criteria:**
  - Nested `public` `[Group]` submodules register once, never twice.
  - Partial load failure leaves zero leaked entries in `_providers` or `_interactionService`.
  - Rogue `AddModulesAsync` modules are warned and removed on unload.

### [x] `CONC-02` (`P0`) — Serialize `PluginRepository` Lifecycle & Enforce Unique Entry Assembly Names
- **Files & Symbols:**
  - `src/Mauren.Discord.Infrastructure/Plugins/PluginRepository.cs` (`InitializeAsync`, `LoadAsync`, `UnloadAsync`, `UnloadAllAsync`)
- **Problem / Current Behavior:**
  - Concurrent startup scan and upload/remove calls can race and duplicate entries.
  - No uniqueness check prevents two copies of the same entry assembly name from loading side-by-side.
- **Architectural Design Direction & Learning Topics:**
  - Guard lifecycle methods with a `SemaphoreSlim`.
  - Track active entry assembly names (`Path.GetFileNameWithoutExtension` / `EntryAssembly.GetName().Name`); on startup prefer the canonical complete/newest folder and warn on skipped duplicates (`INTERFACE.md` Section 3.2).
- **Acceptance Criteria:**
  - Concurrent startup scan and upload/remove never duplicate `_registry` entries.
  - Duplicate plugin folders with the same entry assembly name load only once with a warning.

### [x] `CONC-03` (`P0`) — Tombstone-Safe Directory Deletion in `PluginArchiveManager`
- **Files & Symbols:**
  - `src/Mauren.Discord.Infrastructure/Plugins/PluginArchiveManager.cs` (`DeleteArchiveAsync`)
  - `src/Mauren.Discord.Infrastructure/Plugins/PluginRepository.cs` (`InitializeAsync`)
- **Problem / Current Behavior:**
  - Direct `Directory.Delete(recursive: true)` can leave partial zombie directories on Windows or transient lock failures that reload on restart.
- **Architectural Design Direction & Learning Topics:**
  - Atomically rename `<subpath>` → `.deleting-<subpath>` before `Directory.Delete(recursive: true)`.
  - Retry briefly with backoff, ignore `.deleting-*` in `InitializeAsync()`, and sweep leftover `.deleting-*` folders on startup.
- **Acceptance Criteria:**
  - Plugin removal cleans up disk cleanly on both Linux Docker and Windows with no zombie reloads.

### [x] `CONC-04` (`P0`) — Deduplicate & Atomically Upgrade Duplicate Plugin Uploads
- **Files & Symbols:**
  - `src/Mauren.Discord.Application/Features/Plugins/UploadPluginCommandHandler.cs`
- **Problem / Current Behavior:**
  - Always extracts into a fresh `Path.GetRandomFileName()` directory with zero assembly-name deduplication; invalid `.zip` uploads leave stray directories.
- **Architectural Design Direction & Learning Topics:**
  - Inspect entry assembly name(s) of the uploaded archive; if already installed, perform an atomic upgrade (unload + tombstone-delete old subpath, then load new subpath) or reject with a clear conflict error.
  - If 0 valid plugins load, delete the extracted directory and return `Result.Failure(...)`.
- **Acceptance Criteria:**
  - Uploading the same plugin `.zip` twice replaces (or rejects) cleanly rather than loading two side-by-side ALCs.
  - Invalid/empty `.zip` uploads fail cleanly and leave no stray directories.

### [ ] `CONC-05` (`P1`) — Unsubscribe Singleton Event Leaks in `InteractionHandler` & `BotWorker`
- **Files & Symbols:**
  - `src/Mauren.Discord.Infrastructure/Interactions/InteractionHandler.cs` (lines 42–51)
  - `src/Mauren.Discord.Infrastructure/Hosting/BotWorker.cs` (lines 64–65)
- **Problem / Current Behavior:**
  - `InteractionHandler.ExecuteAsync` subscribes to `_socketClient` and `_interactionService` events and returns `Task.CompletedTask` immediately without unsubscribing.
  - `BotWorker` subscribes `_client.LoggedIn` / `_client.LoggedOut` in its constructor and never unsubscribes.
- **Architectural Design Direction & Learning Topics:**
  - Adopt `ConnectionStatusTracker`'s `try { await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken); } finally { unsubscribe }` pattern in both services.
- **Acceptance Criteria:**
  - All event delegates detach cleanly on host shutdown.

### [ ] `CONC-06` (`P1`) — Stop Passing Cancelled `stoppingToken` into `BotWorker.StopClientAsync`
- **Files & Symbols:**
  - `src/Mauren.Discord.Infrastructure/Hosting/BotWorker.cs` (lines 198–202)
- **Problem / Current Behavior:**
  - `finally { await StopClientAsync(stoppingToken); }` runs when `stoppingToken` is already cancelled and calls `StopAsync`/`LogoutAsync` even if the client never logged in.
- **Architectural Design Direction & Learning Topics:**
  - Pass `CancellationToken.None` (or a bounded shutdown timeout token) and guard against `LoginState.LoggedOut`.
- **Acceptance Criteria:**
  - Graceful shutdown logs out cleanly when logged in and skips logout when already logged out.

---

## 3. Architecture, Project Structure, Namespacing & API Consistency

### [ ] `ARCH-01` (`P1`) — Audit External Plugins & Update `INTERFACE.md` Contract
- **Files & Symbols:**
  - `INTERFACE.md` (Sections 4.3, 6.1, 6.4, 13)
  - External plugin repos (e.g., `Plugin.Audio`)
- **Problem / Current Behavior:**
  - Legacy self-registration services (e.g., `Plugin.Audio.PluginRegistrationService` calling `InteractionService.AddModulesAsync`) conflict with host-owned registration.
- **Architectural Design Direction & Learning Topics:**
  - Remove legacy self-registration hosted services from external plugins and verify `<ExcludeAssets>runtime</ExcludeAssets>` on `Discord.Net` and `Microsoft.Extensions.*`.
  - Explicitly forbid calling `InteractionService.AddModuleAsync`, `AddModulesAsync`, `RemoveModuleAsync`, or `RegisterCommands*` in `INTERFACE.md`.
- **Acceptance Criteria:**
  - No deployed plugin mutates `InteractionService` directly.
  - `INTERFACE.md` documents the prohibition explicitly.

### [ ] `ARCH-02` (`P2`) — Make `Result` Immutable & Unify Validation Error Channel
- **Files & Symbols:**
  - `src/Mauren.Discord.Application/Abstractions/Messaging/Result.cs` (lines 8–9, 23)
  - `src/Mauren.Discord.Application/Abstractions/Messaging/ValidationBehavior.cs`
  - Razor pages (`Token.razor`, `Installed.razor`, `Upload.razor`)
- **Problem / Current Behavior:**
  - `Result` / `Result<T>` expose `public set;`, allowing mutation after creation.
  - `ValidationBehavior` throws `ValidationException` while handlers return `Result.Failure(...)`, forcing pages to handle two error channels.
- **Architectural Design Direction & Learning Topics:**
  - Make `Result` / `Result<T>` immutable (`init` or private setters, optionally carrying `IReadOnlyList<ValidationError>? ValidationErrors`).
  - Standardize validation errors onto one consistent channel.
- **Acceptance Criteria:**
  - `Result` cannot be mutated after creation and UI pages handle errors consistently.

### [ ] `ARCH-03` (`P2`) — Deduplicate Reactive Options Worker Pattern
- **Files & Symbols:**
  - `src/Mauren.Discord.Infrastructure/Hosting/BotWorker.cs` (lines 146–196)
  - `src/Mauren.Discord.Infrastructure/Hosting/PluginWorker.cs` (lines 43–102)
- **Problem / Current Behavior:**
  - ~90 lines of identical `Channel<String>` + `IObserver<BotOptions>` + drain-latest-value boilerplate are duplicated.
- **Architectural Design Direction & Learning Topics:**
  - Extract a small generic base class or helper (`OptionsChangeChannel<TOptions, TValue>` or `ReactiveOptionsWorker<TOptions, TKey>`).
- **Acceptance Criteria:**
  - Both workers share one coalescing options change loop.

### [ ] `ARCH-04` (`P2`) — Simplify `BotWorkerController.SendCommandAsync` Return Type
- **Files & Symbols:**
  - `src/Mauren.Discord.Application/Abstractions/IBotWorkerController.cs`
  - `src/Mauren.Discord.Infrastructure/Hosting/BotWorkerController.cs` (line 21)
- **Problem / Current Behavior:**
  - Returns `ValueTask<ValueTuple>` (`return ValueTuple.Create();`) instead of plain `ValueTask`.
- **Architectural Design Direction & Learning Topics:**
  - Change signature to `ValueTask SendCommandAsync(SetBotWorkerStatusCommand command, CancellationToken cancellationToken = default)`.
- **Acceptance Criteria:**
  - No `ValueTuple` boilerplate remains.

### [ ] `ARCH-05` (`P2`) — Deduplicate `LoggerBindingService` & Fix Unknown `LogSeverity` Handling
- **Files & Symbols:**
  - `src/Mauren.Discord.Infrastructure/LoggerBindingService.cs` (lines 80–161)
- **Problem / Current Behavior:**
  - `OnClientLog`, `OnCommandLog`, and `OnInteractionLog` duplicate identical 20-line bodies.
  - `LogMessageExtensions.Convert` throws `NotImplementedException` instead of `ArgumentOutOfRangeException`.
  - Uses manual `TaskCompletionSource<Object>` instead of `Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken)`.
- **Architectural Design Direction & Learning Topics:**
  - Collapse into a single `LogTo(ILogger logger, LogMessage value)` helper, throw `ArgumentOutOfRangeException`, and simplify shutdown wait.
- **Acceptance Criteria:**
  - Single log helper and standard exception/shutdown pattern.

### [ ] `ARCH-06` (`P2`) — Fix Namespace Pollution & Consolidate Duplicate `ServiceCollectionExtensions`
- **Files & Symbols:**
  - `src/Mauren.Web/Extensions.AppDomain.cs` (line 3 — `namespace System`)
  - `src/Mauren.Discord.Infrastructure/DiscordNetConfig.cs` (line 1 — `namespace Discord.Net`)
  - `src/Mauren.Discord.Infrastructure/LoggerBindingService.cs` (line 148 — `namespace Discord`)
  - `src/Mauren.Discord.Infrastructure/DependencyInjection/*` & `ServiceCollectionExtensions.cs`
  - `src/Mauren.Discord.Application/ServiceCollectionExtensions.cs` & `Extensions/ServiceCollectionExtensions.cs` (lines 23, 57)
- **Problem / Current Behavior:**
  - Solution classes pollute `System`, `Discord.Net`, and `Discord` namespaces.
  - `AppDomainExtensions.BaseDirectoryWithPath` is unused and creates directories as a side effect.
  - Two `ServiceCollectionExtensions` classes exist in `Mauren.Discord.Application` with stale XML docs and an inverted comment on line 57.
- **Architectural Design Direction & Learning Topics:**
  - Move or remove misplaced classes; standardize public host-entry extensions in `Microsoft.Extensions.DependencyInjection` and internal wiring in `Mauren.Discord.Infrastructure.DependencyInjection`.
  - Merge or rename `CqrsServiceCollectionExtensions` and fix XML docs/comments.
- **Acceptance Criteria:**
  - Zero solution types declared in `System`, `Discord`, or `Discord.Net` namespaces.
  - No duplicate `ServiceCollectionExtensions` class names in `Mauren.Discord.Application`.

### [ ] `ARCH-07` (`P2`) — Strengthen Clean Architecture Boundaries (`Core` & `Application`)
- **Files & Symbols:**
  - `src/Mauren.Discord.Core/PluginMetadata.cs`
  - `src/Mauren.Discord.Application/*`
  - `src/Mauren.Discord.UI/*`
- **Problem / Current Behavior:**
  - `PluginMetadata.Icon` couples `Core` to `Microsoft.Extensions.FileProviders.IFileInfo`.
  - `Mauren.Discord.Application` references `Discord.Net.Core` and returns `IEnumerable<IGuild>` directly to Blazor UI.
- **Architectural Design Direction & Learning Topics:**
  - Replace `IFileInfo` with a plain `String? IconRelativePath` or byte/stream abstraction if keeping `Core` dependency-free.
  - Map `IGuild` to pure Application DTOs (`GuildSummary`) inside handlers.
- **Acceptance Criteria:**
  - `Mauren.Discord.UI` does not need `@using global::Discord` just to render guild dropdowns.

### [ ] `ARCH-08` (`P2`) — Remove Orphaned Folder, Stray Artifacts & Dead Code
- **Files & Symbols:**
  - `src/Mauren.Extension.Plugins.AspNetCore/` *(delete)*
  - `src/Mauren.Web/Plugin.Audio.db`, `Plugin.Audio.db-shm`, `Plugin.Audio.db-wal` *(delete + gitignore)*
  - `src/Mauren.Discord.Infrastructure/Persistence/BotDbContext.cs` & `Microsoft.EntityFrameworkCore` package
  - `Mauren.Discord.Core.csproj` (`Interfaces/`, `Services/`), `Mauren.Discord.Infrastructure.csproj` (`Persistence/Configurations/`)
  - `src/Mauren.Discord.Infrastructure/Interactions/InteractionHandler.cs` (dead `#if DEBUG` / `#else`, commented blocks, empty `catch` blocks)
- **Architectural Design Direction & Learning Topics:**
  - Remove unused artifacts and empty `<Folder>` entries; add `*.db`, `*.db-shm`, `*.db-wal` to `.gitignore` and `.dockerignore`.
  - Either remove empty `BotDbContext` + EF Core dependency or intentionally design a SQLite-backed `BotDbContext` under `Content/`.
  - Log exceptions in `InteractionHandler` instead of swallowing them.
- **Acceptance Criteria:**
  - Repository contains no orphaned project folders, stray SQLite files, or empty `catch` blocks.

---

## 4. Performance & Allocation Optimizations

### [ ] `PERF-01` (`P1`) — Consolidate Duplicate `GetGuildsQuery` & Eliminate N+1 `GetUsersAsync()`
- **Files & Symbols:**
  - `src/Mauren.Discord.Application/Features/Connection/GetGuildsQuery*.cs` & `GuildMetadataViewModel.cs` (lines 34–46)
  - `src/Mauren.Discord.Application/Features/Plugins/GetGuildsQuery*.cs` & `GuildMetadataViewModel.cs` (lines 34–46)
- **Problem / Current Behavior:**
  - `GetGuildsQuery`, `GetGuildsQueryHandler`, and `GuildMetadataViewModel` are copy-pasted in both `Connection` (`Cover`) and `Plugins` (`IconUrl`).
  - Both `AsViewModel()` methods call `await guild.GetUsersAsync()` sequentially per guild just to count non-bot members—even on `/discord/plugins/commands` where only `Id` and `Name` are needed. Without `GatewayIntents.GuildMembers`, this is both slow (N+1) and inaccurate.
- **Architectural Design Direction & Learning Topics:**
  - Consolidate into one shared query returning a clean DTO (`GuildSummary` with `Id`, `Name`, `IconUrl`, `MemberCount` from `SocketGuild.MemberCount` / `ApproximateMemberCount`).
- **Acceptance Criteria:**
  - Single shared `GetGuildsQuery` and zero `GetUsersAsync()` calls when listing guilds.

---

## 5. Planned Feature Initiatives

### [ ] `FEAT-01` (`P1`) — Persistent Local Command State (`Content/commands.json`) & Runtime Blocking
- **Target Package:** `Mauren.Discord.Core`, `Mauren.Discord.Application`, `Mauren.Discord.Infrastructure`
- **Goal:**
  - Persist local command disable state and scope preferences across plugin upgrades and container restarts (`{AssemblyName}:{CommandType}:{TopLevelName}` and optional `:{SubcommandName}`).
- **Architectural Design Direction & Learning Topics:**
  - Create `src/Mauren.Discord.Core/CommandState.cs`, `ICommandStateStore.cs`, and `CommandStateStore.cs` (atomic persistence via `IOptionsProvider<CommandManagementOptions>`).
  - Model: `CommandManagementOptions` (`Dictionary<String, CommandOverrideEntry>`) with `IsDisabledLocally`, `DisabledReason`, `DisabledAt`, `ScopePolicy`, and `AllowedGuildIds`.
  - Enforce in `InteractionHandler.cs:88-101`: check `_commandStateStore.IsDisabled(moduleInfo, slashCommandInfo)` before `ExecuteCommandAsync` and reply ephemerally if disabled.
- **Acceptance Criteria:**
  - Disabling a command/subcommand persists across restarts and short-circuits runtime execution ephemerally.

### [ ] `FEAT-02` (`P1`) — Individual Command Deploy, Unsync & Disabled-Aware Bulk Sync
- **Target Package:** `Mauren.Discord.Application`, `Mauren.Discord.Infrastructure`
- **Goal:**
  - Support deploying/undeploying individual top-level commands or `[Group]` modules (Global or Guild) and bulk-syncing only enabled commands.
- **Architectural Design Direction & Learning Topics:**
  - `DeployCommandAsync`: reject if locally disabled; use `AddModulesToGuildAsync` / `AddModulesGloballyAsync` for `[Group]` modules and `AddCommandsToGuildAsync` / `AddCommandsGloballyAsync` for standalone commands (`deleteMissing: false`).
  - `UndeployCommandAsync(..., disableLocally)`: query remote commands via REST, match `(Type, Name)` or exact Snowflake `commandId`, call `DeleteAsync()`, and optionally set `IsDisabledLocally = true`.
  - **Discord.Net pitfall:** Do **not** call `AddModulesToGuildAsync(..., deleteMissing: true)` followed by `AddCommandsToGuildAsync(..., deleteMissing: true)` (the second wipes the first). Upsert both with `deleteMissing: false`, then delete any remote command not in the enabled set.
- **Acceptance Criteria:**
  - Individual unsync removes only that command from the targeted scope.
  - Disabling one command inside a multi-command module preserves its siblings on bulk sync.

### [ ] `FEAT-03` (`P1`) — Remote Discord Inspection & Cross-Scope Duplicate Remediation Workflows
- **Target Package:** `Mauren.Discord.Application` (`Features/Plugins/`)
- **Goal:**
  - Correlate local loaded commands, plugin metadata, local overrides, and live Discord REST commands to detect cross-scope (`Global + Guild`) duplicates and orphaned remote commands.
- **Architectural Design Direction & Learning Topics:**
  - Add `GetCommandManagementViewQuery` returning `CommandManagementViewModel` (`PluginGroups`, `UntrackedCommands`, `OrphanedRemoteCommands`, `LocalCollisions`, `CrossScopeDuplicateCount`).
  - Add mutation commands: `DeployCommandCommand`, `UndeployCommandCommand`, `SetCommandLocalStateCommand`, `RemediateCommandScopeCommand` (`MoveGlobalToGuild` deploys to guild **before** deleting Global for zero downtime, `MoveGuildToGlobal`, `RemoveGlobalKeepGuild`, `RemoveGuildKeepGlobal`), `RemediatePluginDuplicatesCommand`, `SyncPluginCommandsCommand`, `UnsyncPluginCommandsCommand`.
- **Acceptance Criteria:**
  - `MoveGlobalToGuild` aborts before deleting Global if guild deploy fails.
  - Orphaned remote commands are surfaced and individually deletable.

### [ ] `FEAT-04` (`P1`) — Nested Plugin-Grouped Command Management UI (`/discord/plugins/commands`)
- **Target Package:** `Mauren.Discord.UI` (`Features/Plugins/`)
- **Goal:**
  - Render commands grouped beneath their parent plugin with nested `[Group]` subcommands, SSR-safe actions, and duplicate remediation banners.
- **Architectural Design Direction & Learning Topics:**
  - Create `PluginCommandGroup.razor` (`<details open>` / Bootstrap `5.3.9`), `CommandRow.razor` (badges & per-command action menu), and `OrphanedCommandsCard.razor`.
  - Update `Commands.razor`: persist selected guild via `[SupplyParameterFromQuery] UInt64? GuildId` + hidden form inputs, unique `@formname` + `<AntiforgeryToken />` on every `<form method="post" data-enhance>`, and top-level danger/warning alerts for local `50035` collisions and `Global + Guild` duplicates.
- **Acceptance Criteria:**
  - Commands group cleanly under parent plugins with indented subcommands.
  - Actions work reliably under Blazor SSR + Enhanced Navigation.

### [x] `FEAT-05` (`P1`) — Admin Area Migration (`/admin/*`), 3-Layer OIDC RBAC & User-Scoped Main Site
- **Target Package:** `Mauren.Web`, `Mauren.Discord.UI`, `Mauren.Discord.Application`, `Mauren.Discord.Infrastructure`, `Mauren.Discord.Core`
- **Goal:**
  - Move `Configuration`, `Connection`, and `Plugins` UI into an OIDC-protected `/admin/*` area, free `/` for user-scoped features, and show the **Admin** navbar link **only** to Administrators.
- **Architectural Design Direction & Learning Topics:**
  - Wire Blazor auth in `Program.cs`: `AddCascadingAuthenticationState()`, `AddCurrentUser<CurrentUser>()`, `AddScoped<IRequestAuthorizer, RequestAuthorizer>()`, `LoginPath = "/auth/login"`, `AccessDeniedPath = "/access-denied"`, `GET /auth/login`, `POST /auth/logout`, and `AccessDenied.razor`.
  - Migrate `Routes.Root` from `/discord` → `/admin` (100 MB upload middleware follows `Routes.Plugins.Upload` automatically).
  - **3-layer defense-in-depth:** (1) `<AuthorizeRouteView>` in `Routes.razor`, (2) `@attribute [Authorize(Policy = Policies.Administrator)]` in admin feature `_Imports.razor`, (3) `AuthorizationPipelineBehavior` + `[AuthorizePolicy]` inside CQRS dispatcher (`BUG-03`).
  - Consolidated navbar: `AdminNavMenu.razor` (single **Admin** link gated by `<AuthorizeView Policy="@Policies.Administrator">`) + responsive offcanvas `AdminLayout.razor` / `SidebarPane.razor` with `AccordionMenu.razor`; `PluginNavMenu.razor` + `GetUserPluginsQuery` + `PluginPageAuthorizationScanner` for user-scoped plugin entrypoints.
  - Replaced `/` redirect with user-facing `Home.razor`.
- **Acceptance Criteria:**
  - Anonymous users see no Admin link and are challenged to OIDC login on `/admin/*`.
  - Signed-in non-admins never receive the Admin link in HTML and receive `403` / `/access-denied` on `/admin/*` or admin commands.
  - Admins see the Admin link and can access both `/admin/*` and user pages.

### [ ] `FEAT-06` (`P1`) — Container Health Check Endpoint (`GET /healthz`)
- **Target Package:** `Mauren.Web` (`Program.cs`)
- **Goal:**
  - Expose a lightweight `.AllowAnonymous()` `GET /healthz` endpoint returning HTTP 200 with host + Discord connection readiness metadata for Docker/Unraid monitoring.
- **Acceptance Criteria:**
  - `GET /healthz` responds anonymously without redirecting to OIDC login.

### [ ] `FEAT-07` (`P2`) — Narrow `IPluginInteractionExecutor` Facade *(Optional Follow-Up)*
- **Target Package:** `Mauren.Web`, `INTERFACE.md`
- **Goal:**
  - If plugins need `ExecuteCommandAsync` for unrouted interactions (buttons/select menus/autocomplete per `INTERFACE.md` Section 6.2), expose a host-owned `IPluginInteractionExecutor` without exposing `AddModuleAsync` / `AddModulesAsync` / `RegisterCommands*`.
- **Acceptance Criteria:**
  - Plugins can execute unrouted interactions without access to `InteractionService` registration APIs.

---

## 6. Testing & Verification Gaps

### [ ] `TEST-01` (`P2`) — Automated Regression Test Suite (`test/Mauren.Discord.Infrastructure.Tests/`)
- **Files & Symbols:**
  - `test/Mauren.Discord.Infrastructure.Tests/Mauren.Discord.Infrastructure.Tests.csproj` *(created & added to `Mauren.Web.slnx`; `57` tests passing across Phase 1 & Phase 4)*
- **Problem / Current Behavior:**
  - `test/` now contains Phase 1 unit tests and Phase 4 authorization/dispatcher/plugin-entrypoint tests (`Authorization/AuthorizationAndDispatcherTests.cs`, `Authorization/ForwardedHeadersEnvironmentShimTests.cs`, `Plugins/UserPluginAuthorizationTests.cs`), with remaining Phases 2, 3, and 5 areas still pending automated tests.
- **Architectural Design Direction & Learning Topics:**
  - Cover:
    1. **`ModuleRepository`:** pre-flight duplicate rejection; rogue `AddModulesAsync` detection, reconciliation & unload cleanup; nested `[Group]` filtering; atomic rollback; `SemaphoreSlim` concurrency.
    2. **Command Management & Local State:** `ICommandStateStore` persistence & key stability; runtime short-circuit; disabled-aware bulk sync; `MoveGlobalToGuild` deploy-before-delete; remote correlation & orphans.
    3. **`PluginRepository` & `PluginArchiveManager`:** normalized string keying; `.deps.json` selection; duplicate assembly-name rejection/upgrade; `.deleting-*` ignore + startup sweep; invalid `.zip` cleanup.
    4. **OIDC RBAC & Admin Area:** fail-closed `Policies.Administrator`; `Policies.User` admin inheritance; Admin navbar link gating; `/admin/*` & `AuthorizationPipelineBehavior` enforcement.
    5. **CQRS & Infrastructure:** Scoped `IDispatcher`; `Result` immutability; modal ambiguity resilience.
- **Acceptance Criteria:**
  - `dotnet test` runs cleanly in CI and locally with deterministic tests across all 5 areas.

---

## 7. Code Style, Tooling & CI/CD Polish

### [ ] `DEVX-01` (`P1`) — Secrets & Container Build Hygiene
- **Files & Symbols:**
  - `.gitignore`, `.dockerignore`
  - `src/Mauren.Web/Dockerfile` (lines 82–84)
- **Problem / Current Behavior:**
  - Local `src/Mauren.Web/Content/data.json` holds a live Discord bot token and must never enter git or Docker images.
  - `Dockerfile:82-84` copies `appsettings*.json` into `Content/` and back at build time, which is masked by the runtime `/app/Content` volume mount.
- **Architectural Design Direction & Learning Topics:**
  - Verify `src/Mauren.Web/Content/` is strictly excluded in both `.gitignore` and `.dockerignore`.
  - Simplify `Dockerfile` config copy so runtime precedence is explicit.
- **Acceptance Criteria:**
  - Neither git status nor Docker build context includes local `Content/` secrets or test plugins.

### [ ] `DEVX-02` (`P2`) — Standardize `Mauren.Discord.UI.csproj` & Add Bootstrap Icons SRI Hash
- **Files & Symbols:**
  - `src/Mauren.Discord.UI/Mauren.Discord.UI.csproj` (lines 6, 25–38)
  - `src/Mauren.Web/Components/App.razor` (line 12)
- **Problem / Current Behavior:**
  - `Mauren.Discord.UI.csproj` uses `<ImplicitUsings>enable</ImplicitUsings>` (every other project uses `disable`) and redundant `<CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>` on `wwwroot/img/*`.
  - Bootstrap Icons CDN `<link>` in `App.razor:12` is missing an `integrity="sha384-..."` attribute.
- **Architectural Design Direction & Learning Topics:**
  - Set `<ImplicitUsings>disable</ImplicitUsings>`, remove redundant `CopyToOutputDirectory`, and add SRI hash (or self-host via LibMan).
- **Acceptance Criteria:**
  - Consistent `.csproj` settings across the solution and verified SRI hash on all CDN assets.

---

## 8. Completed Milestones (Archive)

<details>
<summary><strong>v0.1.0 Completed Work (click to expand)</strong></summary>

- [x] **Upgraded `Mauren.Extensions.Plugins.*` to `0.3.1`**
  - Replaced `Mauren.Extensions.Plugins.Endpoints` `0.2.0` with `Mauren.Extensions.Plugins.AspNetCore` `0.3.1` in `Mauren.Web.csproj`.
  - Split `AddPluginRazorComponents<IInteractionModuleBase>()` / `MapPluginRazorComponents<IInteractionModuleBase, App>()` from `AddPluginEndpoints` / `MapPluginEndpoints` in `Program.cs`.
  - Renamed `AddHostedServiceManager<IInteractionModuleBase>()` → `AddPluginHostedServices<IInteractionModuleBase>()`.
- [x] **Configured Shadow-Copy Plugin Loading & Explicit Host Service Forwarding (`ARCH` / `CONC`)**
  - Replaced `options.HostServiceDescriptors = services;` (now `internal` in `0.3.1`) with explicit `ForwardHostService<T>()` allow-listing (`DiscordSocketClient`, `IDiscordClient`, `IFileProvider`, `IHostApplicationLifetime`) — omitting raw `InteractionService` — and enabled `.UseShadowCopying()` in `Program.cs`.
- [x] **Retired Custom `PluginStaticFileProvider.cs`**
  - Switched from custom `application.UsePluginStaticAssets<IInteractionModuleBase>()` middleware (which had a missing `: IDisposable` bug) to native `builder.MapPluginStaticAssets<IInteractionModuleBase>()` and injected `IPluginStaticAssets` into `App.razor`.
  - Deleted `src/Mauren.Web/PluginStaticFileProvider.cs`.

- [x] **Configured `v0.1.0` Release Versioning (`DEVX`)**
  - Added root `Directory.Build.props` with `<VersionPrefix>0.1.0</VersionPrefix>` across all solution projects.
  - Updated `.github/workflows/docker-image.yml` to build and publish SemVer Docker tags (`{{version}}`, `{{major}}.{{minor}}`) on `v*.*.*` git tags.

</details>
