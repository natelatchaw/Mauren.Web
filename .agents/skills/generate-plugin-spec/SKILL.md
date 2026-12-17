---
name: generate-plugin-spec
description: >-
  Generates or updates the solution-root INTERFACE.md (code-level plugin interface)
  and MANIFEST.md (plugin manifest and navigation discovery) specifications for Mauren.Web
  by inspecting both the local Mauren.Web host repository and a user-selected branch
  of the remote Mauren.Extensions.Plugins repository. Use this skill whenever the
  user asks to generate, regenerate, refresh, or update INTERFACE.md or MANIFEST.md
  after changes to Mauren.Extensions.Plugins or Mauren.Web.
---

# Generate Mauren.Web Plugin Specifications (`INTERFACE.md` & `MANIFEST.md`)

Use this procedure to produce complete, self-contained formal specifications at the solution root of `Mauren.Web` intended for autonomous AI orchestrators and developers building plugins with zero prior knowledge of the host codebase:

- **`INTERFACE.md`** — Code-level, runtime, DI, Discord, web endpoint/Razor, and `.zip` assembly interface specification.
- **`MANIFEST.md`** — Plugin manifest, JSON Schema hosting, navigation discovery, visual assets, and unload-safe projection specification.

## Reference Repository

- **Remote URL:** `https://gitlab.mauren.social/natelatchaw/mauren.extensions.plugins.git`
- **Default / Recommended Branch:** `main`
- **Target Output Files:** `INTERFACE.md` and `MANIFEST.md` in the `Mauren.Web` solution root (both referenced in `Mauren.Web.slnx`).

---

## Standard Specification Layout

Both `INTERFACE.md` and `MANIFEST.md` **MUST** follow this shared formal specification layout:

1. **H1 Title:** `# Mauren.Web — <Title> Specification`
2. **Metadata Blockquote:** Two-paragraph blockquote immediately under the H1:
   - `> **Document Scope:**` — Self-contained scope statement and cross-link to the companion spec (`MANIFEST.md` or `INTERFACE.md`).
   - `> **Specification Baseline:**` — Exact target framework (`.NET 11` / `net11.0`), `Mauren.Web` version, and `Mauren.Extensions.Plugins` version/branch/commit SHA.
3. **Section Cadence:** Numbered `## N. <Section Title>` top-level sections separated by `---` horizontal rules, with `### N.M <Subsection>` subsections.
4. **Normative Language & Formatting:** Use RFC-style uppercase keywords (**MUST**, **MUST NOT**, **SHOULD**, **MAY**, **RECOMMENDED**), structured Markdown tables for contracts/schemas, and language-tagged fenced code blocks.
5. **Closing Checklist:** End with `## N. Pre-Packaging Verification Checklist` using `- [ ] **Item:** ...` checkboxes.

---

## Step 1 — Discover Available Remote Branches

List all branches on the remote `Mauren.Extensions.Plugins` repository (use unsandboxed execution if network access is blocked inside the sandbox):

```powershell
git ls-remote --heads https://gitlab.mauren.social/natelatchaw/mauren.extensions.plugins.git
```

Parse the branch names by stripping the `refs/heads/` prefix from each line.

---

## Step 2 — Prompt the User to Select a Branch (Required User Input)

Unless the user explicitly specified a verified branch name in their initial request, **always ask the user to choose which branch of `Mauren.Extensions.Plugins` to target**:

- Use `ask_question` (single-select) when available, or a concise numbered list if not.
- Place **`(Recommended) main`** first (assuming `main` exists in the remote branch list), followed by all other discovered remote branches sorted alphabetically.
- Do **not** clone or write `INTERFACE.md` or `MANIFEST.md` until the user confirms the branch.

---

## Step 3 — Clone and Inspect the Selected `Mauren.Extensions.Plugins` Branch

Clone only the selected branch into a scratch or temporary directory **outside** the `Mauren.Web` working tree (for example, `<artifactDir>/scratch/mauren.extensions.plugins` or `$env:TEMP\mauren.extensions.plugins`):

```powershell
git clone --depth 1 --branch <selected-branch> --single-branch https://gitlab.mauren.social/natelatchaw/mauren.extensions.plugins.git <scratch-dir>
```

Record the checked-out commit SHA (`git -C <scratch-dir> rev-parse --short HEAD`) and inspect:

1. **Metadata & Documentation (read all `.md` files carefully):**
   - `Directory.Build.props` (`TargetFramework`, `VersionPrefix`)
   - `README.md`
   - `ROADMAP.md` (if present — pay close attention to completed vs. planned features that replace host-side implementations in `Mauren.Web`, such as static file serving, scoped CSS, endpoint/Razor configuration, or authorization)
   - `src/Mauren.Extensions.Plugins.Abstractions/README.md`
   - `src/Mauren.Extensions.Plugins/README.md`
   - `src/Mauren.Extensions.Plugins.Hosting/README.md`
   - `src/Mauren.Extensions.Plugins.Endpoints/README.md`
   - Any newly added packages under `src/`

2. **Authoritative Implementation Files (verify exact runtime contracts, never guess):**
   - **Core loader & DI (`Mauren.Extensions.Plugins`):**
     - `PluginLoader.cs` (scanning, `*.deps.json` candidate filtering, plugin ID format, reload/unload ordering, disposal)
     - `PluginContainerFactory.cs` (exact child container construction order, host singleton forwarding)
     - `PluginTypeDiscoverer.cs` (visibility and abstractness filters)
     - `PluginLoaderOptions.cs` & `PluginServiceCollectionExtensions.cs` (default host services, forwarding, loading strategies)
     - `Internal/StartupServiceRegistrationStrategy.cs` (exact `Startup` class name matching, constructor rules, `ConfigureServices` signature & return type)
     - `Internal/PluginLoadContextBase.cs`, `InMemoryPluginLoadContextFactory.cs`, `ShadowCopyPluginLoadContextFactory.cs` (assembly/native resolution order and `Assembly.Location` / disk-unlocking behavior)
   - **Hosted services (`Mauren.Extensions.Plugins.Hosting`):**
     - `HostedServiceManager.cs` (assembly ownership filter, per-plugin linked cancellation token, `StopAsync` timeout, shutdown/unload guarantees)
   - **Web endpoints, Razor components & static assets (`Mauren.Extensions.Plugins.Endpoints`):**
     - `PluginEndpointDataSource.cs`, `PluginEndpointServiceCollectionExtensions.cs`, `PluginEndpointRouteBuilderExtensions.cs`
     - `PluginRazorComponentsServiceCollectionExtensions.cs`, `PluginRazorComponentsEndpointRouteBuilderExtensions.cs`
     - `Internal/StartupEndpointRegistrationStrategy.cs` (exact `MapEndpoints` convention & `ActivatorUtilities` instantiation)
     - `Internal/CompositeServiceProvider.cs` (host-first vs. plugin-fallback scoping, keyed services, `IEnumerable<T>` rules)
     - `Internal/RazorComponentEndpointMapper.cs`, `Internal/PluginComponentRegistry.cs`, `Internal/PluginComponentPropertyActivator.cs`, `Internal/PluginComponentScopeCache.cs` (routable `@page` discovery, `<Router AdditionalAssemblies>`, Interactive Server circuit scoping & proactive unload eviction, widget/cross-plugin DI)
     - Any static asset, scoped CSS, or authorization provider classes added in newer commits

---

## Step 4 — Inspect the Local `Mauren.Web` Host Repository

Verify current host versions, contracts, routes, policies, and environment constraints directly from source:

1. **Project Versions & Frameworks:**
   - `src/Mauren.Web/Mauren.Web.csproj`
   - `src/Mauren.Discord.Infrastructure/Mauren.Discord.Infrastructure.csproj`
   - `src/Mauren.Discord.UI/Mauren.Discord.UI.csproj`
   - `src/Mauren.Web/Dockerfile` and `entrypoint.sh` (runtime container base image, native libs, pre-installed CLI binaries, `Content/` mount, `XDG_CACHE_HOME`)
2. **Host Pipeline, Auth & Routing:**
   - `src/Mauren.Web/Program.cs` (plugin registrations, middleware order, antiforgery, upload size limit, endpoint mapping)
   - `src/Mauren.Web/DependencyInjection.cs` and `src/Mauren.Discord.Application/Policies.cs` (OIDC auth & authorization policy names)
   - `src/Mauren.Web/Components/App.razor`, `Routes.razor`, `MainLayout.razor` (Bootstrap & Bootstrap Icons versions, theme attributes, `<HeadOutlet>`, `<Router>`)
   - `src/Mauren.Discord.UI/Routes.cs` (host route prefixes to avoid colliding with)
3. **Discord & Plugin Infrastructure:**
   - `src/Mauren.Discord.Infrastructure/ServiceCollectionExtensions.cs` & `DiscordNetServiceCollectionExtensions.cs` (`DiscordSocketConfig`, `InteractionServiceConfig`, `DefaultRunMode`, DAVE voice encryption)
   - `src/Mauren.Discord.Infrastructure/Interactions/InteractionHandler.cs` (which interaction types are auto-routed vs. require manual subscription, exact modal `CustomId` matching)
   - `src/Mauren.Discord.Infrastructure/Plugins/PluginRepository.cs`, `PluginArchiveManager.cs`, `Modules/ModuleRepository.cs` (scanning, extraction, zip-slip protection, deletion)
   - `src/Mauren.Discord.Core/PluginMetadata.cs`, `src/Mauren.Discord.Application/Features/Plugins/PluginMetadataViewModel.cs`, `src/Mauren.Discord.UI/Features/Plugins/Components/PluginTile.razor` (`plugin.json` schema, `System.Version` parsing, `Pages` validation, `icon.png` data URI rules)
   - Any host-side shims (e.g., `src/Mauren.Web/PluginStaticFileProvider.cs` if still present) — reconcile them against what `Mauren.Extensions.Plugins.Endpoints` now provides natively vs. what remains on `ROADMAP.md`

---

## Step 5 — Write / Update `INTERFACE.md` & `MANIFEST.md`

Write or update both formal specifications at the solution root following the **Standard Specification Layout** above. Ensure every claim is backed by the inspected code:

### `INTERFACE.md` (Code-Level & Runtime Interface)

1. **Header & Baseline** — Self-contained scope (with cross-link to `MANIFEST.md`) and exact `.NET` TFM / `Mauren.Extensions.Plugins` version/branch/commit SHA baseline.
2. **Overview & Plugin Capabilities** — Required entry contract (`IInteractionModuleBase`) vs. optional capabilities (DI, hosted services, Minimal APIs, Blazor Razor components, static assets/scoped CSS, UI metadata via `MANIFEST.md`).
3. **Technology Stack & Compatibility Matrix** — Exact TFM, `Discord.Net` version, `Microsoft.Extensions.*` version, `Microsoft.AspNetCore.App`, host UI stack (Bootstrap/Icons/theme), OS targets, archive format & size limit.
4. **Plugin Entry Contract, Discovery & Assembly Loading** — Candidate selection (`*.deps.json` + `*.dll`), `IInteractionModuleBase` discovery, plugin ID vs. assembly name uniqueness, `PluginLoadContextBase` resolution order, and loading strategies (`Direct`, `InMemory`, `ShadowCopy`) with explicit warnings against `Assembly.Location` / `AppContext.BaseDirectory`.
5. **Dependency Injection & `Startup` Conventions** — Exact `Startup` rules for both `ConfigureServices` and `MapEndpoints`, exact child container build order, and the complete table of injectable host services.
6. **Background / Hosted Services (`IHostedService`) & Clean Unloading** — Assembly ownership filter, linked per-plugin stopping token, shutdown timeout, lifecycle ordering, and mandatory unload hygiene checklist.
7. **Discord Interactions Specification** — `InteractionModuleBase<SocketInteractionContext>`, auto-routed vs. unrouted interactions, exact modal `CustomId` rule, intents, DAVE voice, error handling, and command syncing.
8. **Web Integration: Minimal API HTTP Endpoints** — `Startup.MapEndpoints`, `CompositeServiceProvider` host-first resolution (including keyed services & `IEnumerable<T>`), route namespacing, host conventions, OIDC policies, and antiforgery handling.
9. **Web Integration: Blazor Razor Components (Pages & Widgets)** — `@page` and non-routable widgets, host shell/layout/styling, Static SSR vs. Interactive Server (`@rendermode InteractiveServer`), `<Router AdditionalAssemblies>`, assembly-aware `@inject` DI scoping & proactive unload scope eviction, and a cross-reference to `MANIFEST.md` for exposing pages in host UI.
10. **Static Web Assets & Scoped CSS** — `/_content/{AssemblyName}/...` URL convention, `wwwroot/` packaging, RCL CSS isolation bundles, and accurate status of host vs. library serving (aligned with `ROADMAP.md` and `Mauren.Extensions.Plugins.AspNetCore`).
11. **Project File (`.csproj`), Metadata & Archive Packaging** — Ready-to-use `.csproj` templates (full `Microsoft.NET.Sdk.Razor` and headless `Microsoft.NET.Sdk`), cross-reference to `MANIFEST.md` for manifest/icon rules, flat-root `.zip` structure, and zip-slip/size constraints.
12. **Runtime Environment, Configuration & Persistent Storage** — Persistent storage via injected `IFileProvider` (`Content/`), configuration sources, and pre-installed Docker native libraries/CLI tools.
13. **Complete Full-Stack Working Example (`Plugin.Greeter`)** — End-to-end, compilable reference plugin exercising all current features (cross-referencing `MANIFEST.md` for the manifest), plus bash and PowerShell publish/zip commands.
14. **Pre-Packaging Verification Checklist** — Concise checklist an AI orchestrator can run before packaging a `.zip` (cross-referencing `MANIFEST.md` for manifest/icon checks).

### `MANIFEST.md` (Plugin Manifest & Navigation Discovery)

1. **Header & Baseline** — Self-contained scope (with cross-link to `INTERFACE.md`) and exact host/plugin-engine baseline.
2. **Overview & Purpose** — Navigation entry point, per-route metadata, provenance metadata, and visual asset discovery without hardcoded host route conventions.
3. **Architectural & Dependency Constraints** — Zero changes to `Mauren.Extensions.Plugins` / `Abstractions`, no shared host contracts NuGet package, lifecycle hook integration, and collectible unload safety (plain DTO projection with no `Assembly`/`Type`/`AssemblyLoadContext` references).
4. **Manifest Format & Schema Distribution** — Encoding/placement, filename (`plugin.json`), public schema hosting (`$schema`), minimal required fields, and unknown-field tolerance.
5. **Manifest Schema & Field Definitions** — Example JSON, root properties table (`System.Version` parsing rules, fallbacks), and strict `Pages` entry validation rules (`Title`, `Path`, `Icon`).
6. **Visual Assets & Cover Icon (`icon.png`)** — Exact filename, PNG format, data URI embedding, and recommended aspect ratio.
7. **Path & Metadata Security** — Relative path traversal prevention, `//`/external URL rejection, and safe handling of untrusted metadata.
8. **Project Packaging (`.csproj`) & Pre-Packaging Verification Checklist** — `.csproj` `<None Update="...">` copy rules and manifest/icon verification checklist.

---

## Step 6 — Verify & Clean Up

Before finishing:

1. **Cross-check accuracy:** Confirm every version number, API signature, attribute, policy name, route prefix, and manifest/icon constraint in `INTERFACE.md` and `MANIFEST.md` matches the inspected source files.
2. **Check solution link:** Verify both `INTERFACE.md` and `MANIFEST.md` are listed under `/Solution Items/` in `Mauren.Web.slnx`.
3. **Verify working tree:** Run `git status --short` to ensure no cloned files or temporary directories were written inside the `Mauren.Web` repository.
4. **Report to the user:** State the selected `Mauren.Extensions.Plugins` branch and short commit SHA, and concisely summarize the updates made to `INTERFACE.md` and `MANIFEST.md`.
