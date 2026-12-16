# Mauren.Web — Plugin Specification

> **Document Scope:** This specification is completely self-contained and is designed to be read by developers and autonomous AI orchestrators with zero prior knowledge of the host application's source code. Reading only this document provides every contract, convention, runtime guarantee, packaging rule, and edge case needed to design, compile, package, and deploy a fully functional plugin for **Mauren.Web**.
>
> **Plugin Engine Baseline:** Targets **Mauren.Web** on **.NET 11 (`net11.0`)** backed by **`Mauren.Extensions.Plugins` `0.3.0`** (`Abstractions`, `Plugins`, `Hosting`, and `Endpoints`, from branch `feat/razor-config-and-clean-unloading` @ `89c9450`).

---

## 1. Overview & Plugin Capabilities

**Mauren.Web** is an ASP.NET Core Blazor Web App and Discord bot host written in **C# on .NET 11**. It dynamically loads, reloads, executes, and unloads feature extensions (**plugins**) at runtime inside isolated, collectible `AssemblyLoadContext` instances—without recompiling or restarting the host.

A compatible plugin is a compiled **.NET 11 class library / Razor Class Library** (`.dll` + `.deps.json` + dependencies) packaged into a **flat-root `.zip` archive** (or placed in a dedicated subdirectory under the host's configured plugins directory).

A plugin **MUST** provide the required entry contract and **MAY** combine any of the following optional capabilities in a single package:

| Capability | Required? | Mechanism |
| :--- | :--- | :--- |
| **Discord Interaction Modules** | **Required** | One or more `public`, non-abstract classes implementing `Discord.Interactions.IInteractionModuleBase` (typically `InteractionModuleBase<SocketInteractionContext>`). |
| **Dependency Injection (`Startup`)** | Optional | Convention-based `Startup` class exposing `void ConfigureServices(IServiceCollection)` for isolated plugin DI. |
| **Background / Hosted Services** | Optional | `IHostedService` / `BackgroundService` implementations registered in plugin DI and orchestrated by `Mauren.Extensions.Plugins.Hosting`. |
| **Minimal API HTTP Endpoints** | Optional | Convention-based `Startup` class exposing `MapEndpoints(IEndpointRouteBuilder)`, dynamically added/removed in ASP.NET Core routing. |
| **Blazor Razor Components (Pages & Widgets)** | Optional | Public `@page` (`[RouteAttribute]`) Razor components and/or non-routable child components rendered inside the host's Blazor app (`App.razor`), supporting SSR, Enhanced Navigation, and Interactive Server render modes. |
| **Static Web Assets & Scoped CSS** | Optional | Browser assets under `wwwroot/` served at `/_content/{AssemblyName}/...` and Razor Class Library CSS isolation bundles. |
| **UI Metadata & Navigation (`manifest.json`, `icon.png`)** | Optional (Recommended) | Display metadata, cover icon, and `Pages` navigation links shown in the host's **Installed Plugins** UI. |

> **No Private Host SDK Required:** Plugins do **not** reference `Mauren.Extensions.Plugins.*` or any private NuGet feed. All plugin contracts use standard public **NuGet.org** packages (`Discord.Net`, `Microsoft.Extensions.*`) and the built-in `Microsoft.AspNetCore.App` framework reference.

---

## 2. Technology Stack & Compatibility Matrix

| Component | Requirement / Value | Notes |
| :--- | :--- | :--- |
| **Language** | C# | Use `Sdk="Microsoft.NET.Sdk.Razor"` for plugins with Razor UI or static assets, or `Sdk="Microsoft.NET.Sdk"` for headless Discord/API-only plugins. |
| **Target Framework** | **`net11.0`** | Matches both **Mauren.Web** (`mcr.microsoft.com/dotnet/aspnet:11.0`) and **`Mauren.Extensions.Plugins` `0.3.0`**. |
| **Discord Library** | `Discord.Net` **`3.20.2`** | Includes `Discord.Net.Core`, `Discord.Net.Interactions`, `Discord.Net.Rest`, and `Discord.Net.WebSocket`. Match `3.20.x` and set `<ExcludeAssets>runtime</ExcludeAssets>` so host-shared assemblies preserve type identity. |
| **ASP.NET Core / Blazor** | `<FrameworkReference Include="Microsoft.AspNetCore.App" />` | Provided by the host runtime when building Minimal API endpoints, Razor components, or using `[Authorize]`. Never bundle ASP.NET Core shared-framework DLLs in the plugin ZIP. |
| **Extensions Packages** | `Microsoft.Extensions.*` **`11.0.x`** (host uses `11.0.1`) | `Configuration.Abstractions`, `DependencyInjection.Abstractions`, `FileProviders.Abstractions`, `Hosting.Abstractions`, `Logging.Abstractions`, `Options`. Set `<ExcludeAssets>runtime</ExcludeAssets>` (or rely on `Microsoft.AspNetCore.App` if already referenced). |
| **Host Web UI Stack** | Blazor Web App, **Bootstrap `5.3.9`** (`data-bs-theme="dark"`), **Bootstrap Icons `1.13.1`** | Loaded globally by the host's `App.razor` alongside `<HeadOutlet />` and `_framework/blazor.web.js`. |
| **Host OS** | Linux x64 (Docker production) & Windows x64 (local development) | Always use `Path.Combine` and exact case-sensitive filenames (`manifest.json`, `icon.png`, `wwwroot/`). |
| **Archive Format** | `.zip` (`application/zip`), **max 100 MB** (`104,857,600` bytes) | Must be flat at archive root (no enclosing wrapper folder). |

---

## 3. Plugin Entry Contract, Discovery & Assembly Loading

The host configures `IPluginLoader<Discord.Interactions.IInteractionModuleBase>` as its primary plugin contract.

### 3.1 Entry Contract & Discovery Rules

When the host loads a plugin directory (from an uploaded `.zip` extracted into `<PluginPath>/<randomSubpath>/` or a manually placed subdirectory under `<PluginPath>`):

1. **Candidate Selection:**
   - The host scans top-level files in the plugin directory (non-recursive).
   - When `IPluginLoader.ScanAsync` scans a directory containing `*.deps.json` files (standard `dotnet build` / `dotnet publish` output), it probes **only** the matching `<name>.dll` entry-point assemblies so dependency DLLs are not probed as plugins. When the host invokes `LoadAsync` across top-level `*.dll` files directly, non-plugin dependency DLLs fail discovery and are immediately unloaded and skipped.
2. **Isolated Collectible Load Context:** Each candidate assembly is loaded into a dedicated, collectible `AssemblyLoadContext` (`isCollectible: true`).
3. **Contract Type Discovery (`PluginTypeDiscoverer<IInteractionModuleBase>`):** The loader inspects loadable exported types (`GetExportedTypes()`, tolerating partial `ReflectionTypeLoadException` failures) across assemblies in the plugin's `AssemblyLoadContext` and selects types matching:
   - `typeof(Discord.Interactions.IInteractionModuleBase).IsAssignableFrom(type)` is `true`
   - `type.IsClass` is `true` and `type.IsAbstract` is `false`
4. **Hard Requirement:** Every Mauren.Web plugin **MUST** export at least one `public`, non-abstract class implementing `Discord.Interactions.IInteractionModuleBase` (even if the plugin's primary feature is a web dashboard or background worker).
   - If zero matching types are found, loading fails and the `AssemblyLoadContext` is immediately unloaded.
   - A single plugin assembly **MAY** export multiple interaction module classes; all of them are registered with `InteractionService`.

### 3.2 Plugin Identifier & Assembly Name Uniqueness

- **Runtime Plugin ID:** `Mauren.Extensions.Plugins` sets `IPluginContext.Id` to the normalized full physical path of the entry `.dll` (`Path.GetFullPath(file.PhysicalPath)`), falling back to `file.Name` only for non-physical streams. Loading the exact same file path again triggers a **reload** (the previous context is completely torn down before the replacement is announced).
- **Assembly Name Uniqueness (CRITICAL):** Static web assets (`/_content/{AssemblyName}/...`), route namespaces, and diagnostics key off the assembly filename without extension (`Path.GetFileNameWithoutExtension`). Your entry assembly **MUST** have a unique, descriptive name such as `Plugin.<FeatureName>.dll` (e.g., `Plugin.Weather.dll`, `Plugin.Audio.dll`).

### 3.3 Assembly & Native Dependency Resolution (`PluginLoadContextBase`)

When a plugin resolves a managed assembly (`AssemblyName`) or native library:

1. **Host-First Managed Resolution:** Searches `AssemblyLoadContext.Default.Assemblies` by simple assembly name (**case-insensitive**, `StringComparison.OrdinalIgnoreCase`). If already loaded in the host, **the host's assembly instance is returned**.
   - This guarantees type identity across the host/plugin boundary for shared contracts (`IInteractionModuleBase`, `SocketInteractionContext`, `DiscordSocketClient`, `IServiceCollection`, `IConfiguration`, `ILogger<T>`, `IFileProvider`, `IHostedService`, `IComponent`, `IEndpointRouteBuilder`, `HttpContext`, etc.).
2. **`.deps.json` Managed Resolution:** If not present in the host's default ALC, resolves the assembly via `AssemblyDependencyResolver.ResolveAssemblyToPath(assemblyName)` using `<PluginName>.deps.json` and loads it isolated into the plugin's ALC.
3. **Sibling-DLL Fallback:** If `.deps.json` does not resolve the assembly, probes `<pluginDirectory>/<AssemblyName>.dll`.
4. **Native / Unmanaged Library Resolution:** Resolves via `AssemblyDependencyResolver.ResolveUnmanagedDllToPath(unmanagedDllName)` (mapping `runtimes/<rid>/native/` from `<PluginName>.deps.json`) and loads via `LoadUnmanagedDllFromPath`.

### 3.4 Pluggable Loading Strategies & Disk-Unlocking Implications (`v0.3.0`)

`Mauren.Extensions.Plugins` `0.3.0` supports three built-in `IPluginLoadContextFactory` strategies (configured by the host globally or per contract) to allow clean unloading and immediate directory deletion/overwrite on Windows:

| Strategy | Factory | Locks original `.dll`/`.pdb`? | Locks original native `.dll`? | `Assembly.Location` |
| :--- | :--- | :--- | :--- | :--- |
| **Direct (default)** | `PluginLoadContextFactory` | Yes (until GC collects ALC) | Yes | Original plugin path |
| **In-Memory** | `InMemoryPluginLoadContextFactory` | **No** (loads DLL + optional PDB via streams) | Yes (OS loader requires disk path) | **`""` (empty string)** |
| **Shadow Copy** | `ShadowCopyPluginLoadContextFactory` | **No** (copies plugin folder & subdirectories to isolated temp dir) | **No** | **Temporary shadow path (ephemeral)** |

> **CRITICAL PLUGIN DESIGN RULE:** Because the host may load plugins via **In-Memory** or **Shadow Copy** loading, plugins **MUST NEVER** use `Assembly.GetExecutingAssembly().Location`, `typeof(MyType).Assembly.Location`, or `AppContext.BaseDirectory` to locate persistent data, databases, configuration files, or static assets:
> - Under **In-Memory** loading, `Assembly.Location` is `""`.
> - Under **Shadow Copy** loading, `Assembly.Location` points to a temporary shadow folder that is deleted after unload.
> - Always use injected **`IFileProvider`** (host's persistent `Content/` directory) for persistent files, **`IConfiguration`** for settings, **embedded assembly resources** (`GetManifestResourceStream`) for internal read-only templates/data, and **`wwwroot/` (`/_content/{AssemblyName}/...`)** for browser static assets.

---

## 4. Dependency Injection & `Startup` Conventions

Each loaded plugin receives its own **isolated child `IServiceProvider`** created on load and disposed asynchronously (`IAsyncDisposable` / `IDisposable`) on unload.

### 4.1 The `Startup` Class Convention

`Mauren.Extensions.Plugins` discovers plugin DI and Minimal API registrations via two convention strategies (`StartupServiceRegistrationStrategy` and `StartupEndpointRegistrationStrategy`). You may place both methods on a single `public class Startup` or split them across multiple classes whose names end with `Startup`.

#### Service Registration (`ConfigureServices`)
A class is discovered for service registration if it satisfies **all** of the following:
1. **Visibility & Kind:** `public`, non-abstract class (discovered via `GetLoadableExportedTypes()`).
2. **Class Name:** `Type.Name` ends with `"Startup"` (**case-insensitive**, e.g., `Startup`, `WeatherStartup`).
3. **Constructor:** Has a `public` constructor accepting `(IConfiguration)` *(preferred if both exist)* or a `public` parameterless constructor `()`.
4. **Method Signature:** Has a `public` method (instance **or** `static`) named **`ConfigureServices`** accepting a single `IServiceCollection` parameter and returning **`void`**.

> **CRITICAL:** `ConfigureServices` **MUST return `void`**, not `IServiceCollection`. Any other return type or parameter signature causes it to be silently skipped.

#### Endpoint Registration (`MapEndpoints`)
A class is discovered for Minimal API endpoint registration if it satisfies **all** of the following:
1. **Kind:** Non-abstract class (make it `public` if sharing the class with `ConfigureServices`).
2. **Class Name:** `Type.Name` ends with `"Startup"` (**case-insensitive**).
3. **Method Signature:** Has a `public` method (instance **or** `static`) named **`MapEndpoints`** accepting a single `IEndpointRouteBuilder` parameter.
4. **Instantiation:** If `MapEndpoints` is an instance method, the class is instantiated via `ActivatorUtilities.CreateInstance(pluginServiceProvider, type)`.
   - **Shared `Startup` Rule:** If a single `Startup` class defines *both* `ConfigureServices` and `MapEndpoints`, give it either `public Startup(IConfiguration configuration)` or `public Startup()` so both `StartupServiceRegistrationStrategy` and `ActivatorUtilities` can instantiate it. (If you need extra plugin services injected into endpoint mapping, either inject them as Minimal API handler parameters, make `MapEndpoints` `static`, or put `MapEndpoints` on a separate `EndpointsStartup` class.)

```csharp
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Plugin.Example
{
    public class Startup
    {
        private readonly IConfiguration _configuration;

        public Startup(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public void ConfigureServices(IServiceCollection services)
        {
            services.Configure<ExampleOptions>(_configuration.GetSection("PluginExample"));
            services.AddSingleton<IExampleService, ExampleService>();
            services.AddHostedService<ExampleBackgroundWorker>();
        }

        public void MapEndpoints(IEndpointRouteBuilder endpoints)
        {
            RouteGroupBuilder group = endpoints.MapGroup("/api/plugins/example");
            group.MapGet("/status", (IExampleService service) => service.GetStatus());
        }
    }
}
```

### 4.2 Child Container Construction Order (`PluginContainerFactory`)

When building a plugin's child `IServiceProvider`, `Mauren.Extensions.Plugins` executes these steps in exact order:

1. Creates an empty `ServiceCollection`.
2. **Copies host services FIRST:**
   - Default host infrastructure services (enabled by default via `IncludeDefaultHostServices = true`): `IConfiguration`, `ILoggerFactory`, `ILogger<T>`, `IHostEnvironment`, and Options infrastructure (`IOptions<T>`, `IOptionsSnapshot<T>`, `IOptionsMonitor<T>`, etc.).
   - Host services forwarded by **Mauren.Web** (explicit host service descriptors / `ForwardHostService<T>()`).
   - Resolved host **singletons** are registered as existing live instances (`services.AddSingleton(serviceType, instance)`), so they are shared with the host and **NOT disposed** when the plugin unloads.
   - Non-singleton host services have their `ServiceDescriptor` copied.
3. **Runs `Startup.ConfigureServices(services)` SECOND:**
   - Because host services are copied first, plugin `TryAdd*` calls preserve host defaults, while plugin `Add*` calls can override a service *within the plugin's own DI graph*.
   - **Web Boundary Caveat:** For HTTP endpoints and Razor component `@inject`, `CompositeServiceProvider` queries the **host's request/circuit scope FIRST** (see Sections 7.2 and 8.3). Always register plugin-specific interfaces/types rather than trying to replace host service interfaces.
4. **Registers discovered `IInteractionModuleBase` types THIRD** as **Transient** (`services.AddTransient(moduleType)`).
5. Builds the plugin's `IServiceProvider`.

### 4.3 Host Services Available for Injection

The following host services are available for constructor injection in Discord interaction modules, plugin services, hosted services, Minimal API endpoints, and Razor components:

| Service Type | Lifetime | Description |
| :--- | :--- | :--- |
| `Discord.WebSocket.DiscordSocketClient` | Singleton | Live WebSocket Discord client shared with the host. |
| `Discord.IDiscordClient` | Singleton | Interface forwarding to the same `DiscordSocketClient` singleton. |
| `Discord.Interactions.InteractionService` | Singleton | Host's Discord.Net `InteractionService`. |
| `Discord.Commands.CommandService` | Singleton | Host's Discord.Net `CommandService`. |
| `Microsoft.Extensions.Logging.ILogger<T>` / `ILoggerFactory` | Singleton | Integrated with the host's logging pipeline and `appsettings.json` log filters. |
| `Microsoft.Extensions.Configuration.IConfiguration` | Singleton | Full host configuration (`appsettings.json`, persistent `Content/appsettings.json`, environment variables). |
| `Microsoft.Extensions.Options.IOptions<T>` / `IOptionsSnapshot<T>` / `IOptionsMonitor<T>` | Standard | Full Microsoft Options infrastructure backed by host `IConfiguration`. |
| `Microsoft.Extensions.FileProviders.IFileProvider` | Singleton | `PhysicalFileProvider` rooted at the host's persistent `Content/` directory (`/app/Content` in Docker). |
| `Microsoft.Extensions.Hosting.IHostEnvironment` | Singleton | Host environment info (`ContentRootPath`, `EnvironmentName`, `ApplicationName`). |
| `Microsoft.Extensions.Hosting.IHostApplicationLifetime` | Singleton | Host application lifecycle notifications *(prefer the `stoppingToken` passed to `IHostedService.StartAsync` / `BackgroundService.ExecuteAsync` rather than registering directly on `ApplicationStopping`; see Section 5.2)*. |
| ASP.NET Core / Blazor Request & Circuit Services | Scoped (Web only) | Inside Minimal API endpoints and Razor components, host-scoped services such as `HttpContext`, `NavigationManager`, `AuthenticationStateProvider`, `IAuthorizationService`, `IAntiforgery`, and `IHttpContextAccessor` resolve directly from the host's request/circuit scope via `CompositeServiceProvider`. |

---

## 5. Background / Hosted Services (`IHostedService`) & Clean Unloading

Plugins may run long-lived background workers (queues, schedulers, Discord gateway event listeners, media pipelines, etc.) by registering `IHostedService` or `BackgroundService` implementations in `Startup.ConfigureServices`:

```csharp
services.AddHostedService<MyBackgroundWorker>();
```

### 5.1 Lifecycle & Orchestration (`Mauren.Extensions.Plugins.Hosting` `0.3.0`)

`HostedServiceManager<IInteractionModuleBase>` subscribes to `IPluginLoader<IInteractionModuleBase>` as an `IPluginLifecycleHandler` with the following guarantees:

1. **Plugin-Owned Assembly Filter (CRITICAL):** On plugin load, the manager resolves `plugin.Provider.GetServices<IHostedService>()` and starts **only** instances whose concrete `Type.Assembly` belongs to the plugin's own `AssemblyLoadContext`.
   - **Requirement:** Every plugin `IHostedService` / `BackgroundService` **MUST** be defined in an assembly loaded inside your plugin's `AssemblyLoadContext` (typically your plugin DLL), not in a host-shared assembly.
2. **Per-Plugin Linked Stopping Token (`v0.3.0`):** Each plugin gets its own `CancellationTokenSource` linked to `IHostApplicationLifetime.ApplicationStopping`. Its token is passed to `StartAsync(stoppingToken)` (and therefore into `BackgroundService.ExecuteAsync(stoppingToken)`).
3. **Serialized Load / Reload / Unload Ordering:**
   - **Load:** All `OnLoadedAsync` handlers are awaited in subscription order before `LoadAsync` returns (so hosted services have started when load completes).
   - **Reload:** Loading the same DLL path tears down the previous plugin completely (`OnUnloadingAsync` -> dispose `IServiceProvider` -> `Context.Unload()`) before announcing the replacement.
   - **Unload:**
     1. All `OnUnloadingAsync` handlers are awaited in **reverse subscription order** while the plugin's `IServiceProvider` is still live.
     2. `HostedServiceManager` cancels the plugin's linked stopping token immediately, calls `StopAsync(timeoutToken)` concurrently across all of that plugin's hosted services with a **5-second timeout** per service, and disposes the linked `CancellationTokenSource` (detaching all plugin callbacks from host shutdown).
     3. `PluginLoader` disposes the plugin's `IServiceProvider` (`IAsyncDisposable.DisposeAsync()` if supported, else `IDisposable.Dispose()`).
     4. `PluginLoader` calls `AssemblyLoadContext.Unload()`.
   - **Host Shutdown:** `HostedServiceManager` unsubscribes first and stops all running plugin hosted services concurrently (5-second timeout each); `PluginLoader` implements `IAsyncDisposable` / `IDisposable` and tears down any remaining loaded plugins on host disposal.

### 5.2 Mandatory Unload Hygiene Rules

Because plugins run in collectible `AssemblyLoadContext` instances and can be hot-unloaded or replaced at runtime, plugins **MUST**:

1. **Exit promptly within 5 seconds:** Cooperatively honor `stoppingToken` in `BackgroundService.ExecuteAsync(CancellationToken stoppingToken)` and `IHostedService.StopAsync(CancellationToken)` so shutdown finishes well within the 5-second timeout.
2. **Do not register directly on `IHostApplicationLifetime.ApplicationStopping`:** Always use the `stoppingToken` provided by `StartAsync`/`ExecuteAsync` (which is automatically linked and detached on plugin unload). Registering an un-disposed callback on `ApplicationStopping` pins the plugin's `AssemblyLoadContext` in memory until host exit.
3. **Unsubscribe host singleton events:** Unsubscribe every event delegate attached to host singletons (especially `DiscordSocketClient` events like `MessageReceived`, `UserVoiceStateUpdated`, `ButtonExecuted`, `SelectMenuExecuted`, `AutocompleteExecuted`) inside `StopAsync` / `Dispose` / `DisposeAsync`.
4. **Dispose owned resources:** Implement `IDisposable` or `IAsyncDisposable` on plugin services holding `Timer`s, `PeriodicTimer`s, `HttpClient`s, streams, file handles, sockets, or child processes (`ffmpeg`, `yt-dlp`, etc.).
5. **Clear SQLite pools:** If using `Microsoft.Data.Sqlite`, call `SqliteConnection.ClearAllPools()` during shutdown/disposal so SQLite database files are not left locked on Windows.
6. **Never root plugin types in host static state:** Do not cache plugin types, delegates, or instances in static fields of host-shared assemblies.

---

## 6. Discord Interactions Specification

### 6.1 Module Base Class & Execution Context

- Every interaction module **MUST** be a `public`, non-abstract class inheriting from:
  ```csharp
  Discord.Interactions.InteractionModuleBase<Discord.Interactions.SocketInteractionContext>
  ```
- The host constructs `new SocketInteractionContext(discordSocketClient, interaction)` for each dispatched interaction. Do **not** use `ShardedInteractionContext` or custom context types.
- `InteractionServiceConfig.DefaultRunMode` is **`RunMode.Async`**, so handlers run asynchronously off the Discord gateway thread.
- Modules are instantiated per interaction using the **plugin's isolated `IServiceProvider`**.

### 6.2 Supported Interaction Types

| Interaction Type | Attribute | Automatically Routed by Host? | Important Details |
| :--- | :--- | :--- | :--- |
| **Slash Commands** | `[SlashCommand("name", "description")]` | **Yes** | Routed via `DiscordSocketClient.SlashCommandExecuted`. Supports `[Group("name", "description")]`, `[Summary(...)]`, enums, optional parameters, and Discord.Net preconditions. |
| **Modal Submissions** | `[ModalInteraction("custom_id")]` | **Yes** | Routed via `DiscordSocketClient.ModalSubmitted`. **CRITICAL:** The host matches `ModalCommandInfo.Name == socketModal.Data.CustomId` using **exact string equality**—wildcard patterns (such as `"my_modal:*"`) are **NOT** matched! Use fixed, exact `CustomId` strings. |
| **Buttons / Select Menus** | `[ComponentInteraction(...)]` | **No** | Not subscribed in the host's `InteractionHandler`. See workaround below. |
| **Autocomplete** | `[AutocompleteCommand(...)]` | **No** | Not subscribed in the host's `InteractionHandler`. See workaround below. |
| **User / Message Context Commands** | `[UserCommand(...)]`, `[MessageCommand(...)]` | **No** | Not subscribed in the host's `InteractionHandler`. See workaround below. |

> **Workaround for Unrouted Interactions:** Because `DiscordSocketClient` and `InteractionService` are injectable singletons, a plugin needing buttons, select menus, or autocomplete can subscribe to `_socketClient.ButtonExecuted`, `_socketClient.SelectMenuExecuted`, or `_socketClient.AutocompleteExecuted` inside a plugin `BackgroundService` (and **MUST** unsubscribe when `stoppingToken` cancels or in `StopAsync`). Filter incoming `CustomId` / command names by a plugin-unique prefix so you do not interfere with other plugins.

### 6.3 Discord Client Configuration & Gateway Intents

The host initializes `DiscordSocketClient` with:
- `EnableVoiceDaveEncryption = true` (Discord DAVE end-to-end encrypted voice enabled; `libopus`, `libsodium`, and `libdave` are supplied by the host).
- Default `GatewayIntents` (`GatewayIntents.AllUnprivileged` — privileged intents `MessageContent`, `GuildMembers`, and `GuildPresences` are **NOT** enabled by default). Design features around slash-command parameters, modals, and REST/guild cache data rather than `MessageContent`.

### 6.4 Error Handling & Command Syncing

- **Automatic Error Embeds:** Failed `IResult`s or unhandled exceptions producing an `InteractionCommandError` are caught by the host's `InteractionHandler`, which sends a user-facing error embed via `RespondAsync` (if unresponded) or `FollowupAsync` (if already deferred/responded).
- **3-Second Discord Ack Window:** Call `await DeferAsync();` early for any work exceeding ~2 seconds, then reply with `await FollowupAsync(...);`.
- **Command Syncing:** The host does **not** auto-register slash commands on startup. After uploading a plugin, an administrator clicks **Sync** (Global or per-Guild, `deleteMissing: true`) in **Plugins -> Commands** (`/discord/plugins/commands`). Follow Discord's slash-command naming rules (lowercase, 1–32 chars, `^[-_\p{L}\p{N}\p{sc=Deva}\p{sc=Thai}]{1,32}$`).

---

## 7. Web Integration: Minimal API HTTP Endpoints

With **`Mauren.Extensions.Plugins.Endpoints` `0.3.0`**, plugins can expose ASP.NET Core Minimal API HTTP endpoints that are dynamically added to the host's routing table on load and removed immediately on unload (signaled via `EndpointDataSource` + `IChangeToken`).

### 7.1 Defining Endpoints

Export a non-abstract class whose name ends with `Startup` (case-insensitive) exposing `public void MapEndpoints(IEndpointRouteBuilder endpoints)` (instance or static):

```csharp
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Plugin.Example
{
    public partial class Startup
    {
        public void MapEndpoints(IEndpointRouteBuilder endpoints)
        {
            RouteGroupBuilder api = endpoints.MapGroup("/api/plugins/example")
                .RequireAuthorization("User");

            api.MapGet("/items", (IExampleService service) => Results.Ok(service.GetItems()));

            api.MapPost("/items", (CreateItemRequest request, IExampleService service) =>
            {
                service.AddItem(request.Name);
                return Results.Created($"/api/plugins/example/items", request);
            })
            .RequireAuthorization("Administrator")
            .DisableAntiforgery();
        }
    }
}
```

### 7.2 Composite Request Service Scoping (`CompositeServiceProvider`)

Every HTTP request routed to a plugin endpoint (Minimal API or Blazor SSR page) executes with a per-request `AsyncServiceScope` created from the plugin's `IServiceProvider`. For the duration of the request, `HttpContext.RequestServices` (and the ambient `PluginRequestServicesContext`) is set to a `CompositeServiceProvider`:

1. Resolves services from the **host's HTTP request scope FIRST**.
2. If not found in the host scope, falls back to the **plugin's per-request scope**.
3. Supports **keyed services** (`IKeyedServiceProvider` / `[FromKeyedServices(...)]`) and service probing (`IServiceProviderIsService`, `IServiceProviderIsKeyedService`).
4. For **`IEnumerable<T>`** (and keyed `IEnumerable<T>`): returns the host's sequence if non-empty; otherwise falls back to the plugin's scope.
5. On request completion, disposes the plugin's `AsyncServiceScope` asynchronously (`await using`) and restores the host's original `HttpContext.RequestServices`.

> **Host-First Resolution Rule:** Because the host scope is queried first, if the same service interface is registered in both the host and a plugin, endpoint parameters and Razor `@inject` receive the **host's** registration. Dependencies injected into constructors of plugin-registered services continue to resolve from the plugin's own container. Always declare plugin-specific service interfaces/types to avoid shadowing.

### 7.3 Route Namespacing, Authorization & Antiforgery

- **Route Prefixes (Avoid Collisions):** Host routes live under `/discord/*` (e.g., `/discord/configuration/*`, `/discord/connection/*`, `/discord/plugins/*`) and `/`. Prefix all plugin API routes with **`/api/plugins/<plugin-slug>/...`** (and Razor pages with **`/plugins/<plugin-slug>/...`**).
- **Endpoint Conventions (`v0.3.0`):** `MapPluginEndpoints<TContract>()` returns `PluginEndpointConventionBuilder : IEndpointConventionBuilder`, allowing the host to attach global conventions (`.RequireAuthorization(...)`, `.RequireCors(...)`, `.RequireRateLimiting(...)`, `MapGroup(...)`).
- **Host Authorization Policies:** Mauren.Web authenticates users via OpenID Connect + Cookies and defines two named policies:
  - **`"Administrator"`** — administrative operations (configuration, destructive actions, plugin management).
  - **`"User"`** — authenticated standard users.
  - Plugins may annotate endpoints with `.RequireAuthorization()`, `.RequireAuthorization("Administrator")`, `.RequireAuthorization("User")`, or `.AllowAnonymous()`.
  - *Note (Roadmap Step 4):* Custom plugin-defined `IAuthorizationPolicyProvider` / `IAuthorizationHandler` registration is not currently provided by `Mauren.Extensions.Plugins.Endpoints`. Rely on standard `[Authorize]` / `.RequireAuthorization(...)` with the host's policies or custom per-endpoint logic.
- **Antiforgery:** Mauren.Web enables `app.UseAntiforgery()`. For JSON/webhook/non-browser `POST`/`PUT`/`PATCH`/`DELETE` Minimal API endpoints that do not transmit a Blazor antiforgery token, chain **`.DisableAntiforgery()`** on the endpoint or route group.

---

## 8. Web Integration: Blazor Razor Components (Pages & Widgets)

With **`Mauren.Extensions.Plugins.Endpoints` `0.3.0`**, plugins can ship Razor Components—both **routable `@page` views** and **non-routable child components/widgets**—that dynamically register and unregister with the host's Blazor application.

### 8.1 How Host & Plugin Razor Integration Works (`v0.3.0`)

In `Mauren.Extensions.Plugins.Endpoints` `0.3.0`, Razor component support mirrors ASP.NET Core's native Blazor APIs:
- `services.AddPluginRazorComponents<IInteractionModuleBase>()` registers `IPluginComponentAssemblies`, assembly-aware `@inject` property activation (`PluginComponentPropertyActivator`), and per-circuit/per-request scope caching (`PluginComponentScopeCache`).
- `app.MapPluginRazorComponents<IInteractionModuleBase, App>()` discovers all `public`, non-abstract `IComponent` classes decorated with `[RouteAttribute]` (`@page`) across the plugin's assemblies, maps them inside the host's root `App` component (filtering via `ComponentTypeMetadata` so host pages are never duplicated), and returns a `PluginRazorComponentsEndpointConventionBuilder` supporting `.AddInteractiveServerRenderMode()`, `.RequireAuthorization(...)`, `MapGroup(...)`, etc.
- The host's `Routes.razor` passes `IPluginComponentAssemblies.Assemblies` to `<Router AdditionalAssemblies="...">` and refreshes when `Changed` fires on plugin load/reload/unload.

### 8.2 Authoring Routable Plugin Pages (`@page`)

1. **Project SDK:** Use `<Project Sdk="Microsoft.NET.Sdk.Razor">` with `<FrameworkReference Include="Microsoft.AspNetCore.App" />`.
2. **Component Requirements:**
   - Must be `public` and non-abstract (`.razor` files generate `public partial class` by default).
   - Must include `@page "/plugins/<plugin-slug>/..."` (generates `[RouteAttribute]`).
   - Do **not** include `<!DOCTYPE html>`, `<html>`, `<head>`, or `<body>` tags—your page renders inside the host's `App.razor` shell and `MainLayout`!
3. **Host Shell & Styling Context (`App.razor` & `MainLayout.razor`):**
   - Theme: **Bootstrap `5.3.9`** with `data-bs-theme="dark"` on `<html>`.
   - Icons: **Bootstrap Icons `1.13.1`** (`<i class="bi bi-..."></i>`).
   - Head injection: `<HeadOutlet />` is mounted in `<head>`, so plugins can use `<PageTitle>...</PageTitle>` and `<HeadContent>...</HeadContent>`.
   - Layout wrapper: Host `MainLayout` renders the top navigation bar and places page content inside `<div class="d-flex flex-fill">`. Wrap your page content in `<div class="container-fluid p-3">...</div>` (or a Bootstrap flex/vstack layout) so spacing aligns cleanly with host pages.
4. **Authorization:** Use standard `@attribute [Authorize]`, `@attribute [Authorize(Policy = "Administrator")]`, `@attribute [Authorize(Policy = "User")]`, or `@attribute [AllowAnonymous]`.

### 8.3 Render Modes & Assembly-Aware `@inject` DI Scoping (`v0.3.0`)

`PluginComponentPropertyActivator` automatically resolves `@inject` properties (including keyed `[Inject(Key = ...)]`) against a composite host/plugin service provider in all rendering contexts:

| Rendering Context | How `@inject` Resolves | Plugin Author Guidance |
| :--- | :--- | :--- |
| **Static SSR & Enhanced Navigation** | Per-request `CompositeServiceProvider` (host request scope first, then plugin per-request `AsyncServiceScope`). | Always works out of the box without a SignalR circuit. For mutations, use `<form method="post" @formname="unique-name" @onsubmit="HandlerAsync" data-enhance>` with `<AntiforgeryToken />` and `[SupplyParameterFromForm(FormName = "unique-name")]`. |
| **Interactive Server (`@rendermode InteractiveServer`)** | Lazily creates one plugin `AsyncServiceScope` per plugin per circuit inside `PluginComponentScopeCache`, shared across all components from that plugin in the same circuit. **Proactively evicted and disposed immediately on plugin unload**, even while the circuit stays open. | Supported when the host enables Interactive Server components (`AddInteractiveServerComponents` / `AddInteractiveServerRenderMode`). Implement `IDisposable` or `IAsyncDisposable` on interactive components that subscribe to timers or plugin singleton events so they clean up cleanly on disconnect or plugin unload. |
| **Host-Rendered Widgets & Cross-Plugin Child Components** | Looks up the component's owning plugin by `componentType.Assembly` in `PluginComponentRegistry` and binds a composite scope to the active host request or circuit scope. | Non-routable child components rendered inside host pages (e.g., via `<DynamicComponent>`) or inside another plugin's page resolve their own plugin's DI services transparently. |

### 8.4 Exposing Plugin Pages in the Host UI (`manifest.json` `Pages`)

To have **Mauren.Web** display clickable navigation links to your plugin's Razor pages in the **Pages** dropdown on the **Installed Plugins** tile (`/discord/plugins/installed`), declare them in `manifest.json`:

```json
{
  "Name": "Example Plugin",
  "Description": "Provides example commands and a web dashboard.",
  "Version": "1.0.0",
  "Pages": [
    {
      "Title": "Dashboard",
      "Path": "/plugins/example/dashboard",
      "Icon": "speedometer2"
    },
    {
      "Title": "Settings",
      "Path": "/plugins/example/settings",
      "Icon": "sliders"
    }
  ]
}
```

**Strict Host Validation Rules for `Pages` Entries:**
- `Title`: Required non-whitespace string (trimmed). Entries with missing/blank `Title` are silently filtered out.
- `Path`: Required local relative path (trimmed). **MUST start with `/` and MUST NOT start with `//`** (external URLs and protocol-relative URLs are rejected). Must match the `@page` route of your Razor component.
- `Icon`: Optional Bootstrap Icons name **without** the `bi-` prefix (e.g., `"speedometer2"`, `"music-note-beamed"`, `"gear"`). The host renders `<i class="bi bi-{Icon}"></i>`.

---

## 9. Static Web Assets & Scoped CSS

### 9.1 URL Convention & Directory Layout

Browser static assets (CSS, JavaScript, images, fonts) bundled by a plugin follow the standard ASP.NET Core Razor Class Library URL convention:

```text
/_content/{AssemblyName}/{relative-path-under-wwwroot}
```

- `{AssemblyName}` is your plugin's entry assembly name without `.dll` (e.g., for `Plugin.Greeter.dll`, the file `wwwroot/css/greeter.css` is served at `/_content/Plugin.Greeter/css/greeter.css`).
- Place all static assets under `wwwroot/` in your plugin project and ensure `wwwroot/**` is copied into the root of your publish output and `.zip` archive (see `.csproj` in Section 10.1).

### 9.2 Host vs. Library Static Asset Serving (Roadmap Step 3 Alignment)

> **Architecture Transition Note:** Mauren.Web initially implemented host-local static asset serving (`PluginStaticFileProvider`) serving `<pluginDir>/wwwroot/` at `/_content/{AssemblyName}/...`. Per **`Mauren.Extensions.Plugins` `ROADMAP.md` (Step 3 — Dynamic Static Assets & Scoped CSS)**, this responsibility is moving into **`Mauren.Extensions.Plugins.Endpoints`**, which will natively manage dynamic plugin static assets (from `wwwroot/` / `_content/{AssemblyName}` on disk and/or `ManifestEmbeddedFileProvider` embedded resources, respecting shadow-copy/in-memory disk unlocking, cache busting on reload, and 404 on unload) as well as automatic `<link rel="stylesheet">` injection for RCL CSS isolation bundles (`{AssemblyName}.styles.css` / `*.bundle.scp.css`).

**Forward-Compatible Authoring Rules (Works Today & After Step 3 Lands):**
1. Always build web/UI plugins with `<Project Sdk="Microsoft.NET.Sdk.Razor">`.
2. Always place browser assets under `wwwroot/` and copy `wwwroot/**/*` into the publish output root (`wwwroot/` inside the `.zip`).
3. Always reference plugin static assets via **`/_content/{AssemblyName}/...`** (never hardcode physical paths or custom `/static/...` endpoints unless intentionally serving dynamic/generated binary data).
4. **Styling & Scoped CSS Guidance:**
   - Prefer **Bootstrap `5.3.9` dark-theme classes** (`card`, `btn`, `table`, `alert`, `badge`, `vstack`, `hstack`, `bg-body-tertiary`, etc.) for seamless visual integration.
   - For custom CSS needed **immediately** (before Step 3's automatic scoped CSS `<link>` injection is wired into `App.razor`), place a stylesheet in `wwwroot/css/<plugin>.css` and include it from your Razor page(s) using `<HeadContent>`:
     ```razor
     <HeadContent>
         <link rel="stylesheet" href="/_content/Plugin.Greeter/css/greeter.css" />
     </HeadContent>
     ```
   - Standard Razor CSS isolation (`Component.razor.css`) is automatically compiled into RCL scoped CSS bundles (`{AssemblyName}.bundle.scp.css` / `{AssemblyName}.styles.css`) by `Microsoft.NET.Sdk.Razor` and will be automatically discovered and linked once Step 3 is enabled in the host.

---

## 10. Project File (`.csproj`), Metadata & Archive Packaging

### 10.1 Recommended `.csproj` — Full Plugin (Discord + Minimal APIs + Blazor UI + Static Assets)

```xml
<Project Sdk="Microsoft.NET.Sdk.Razor">

  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
    <AssemblyName>Plugin.Example</AssemblyName>
    <ImplicitUsings>disable</ImplicitUsings>
    <Nullable>enable</Nullable>

    <!-- REQUIRED: Generates <AssemblyName>.deps.json and stages managed/native runtime assets -->
    <EnableDynamicLoading>true</EnableDynamicLoading>
    <CopyLocalLockFileAssemblies>true</CopyLocalLockFileAssemblies>
  </PropertyGroup>

  <!-- Host ASP.NET Core & Blazor shared framework (not copied to plugin ZIP) -->
  <ItemGroup>
    <FrameworkReference Include="Microsoft.AspNetCore.App" />
  </ItemGroup>

  <!-- Host-provided packages: ExcludeAssets="runtime" avoids redundant DLLs in the plugin ZIP -->
  <ItemGroup>
    <PackageReference Include="Discord.Net" Version="3.20.2">
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
  </ItemGroup>

  <!-- Plugin-private third-party packages: include normally so runtime & native assets ARE staged -->
  <!--
  <ItemGroup>
    <PackageReference Include="Microsoft.EntityFrameworkCore.Sqlite" Version="11.0.1" />
  </ItemGroup>
  -->

  <!-- Copy metadata, icon, and static web assets into build/publish output root -->
  <ItemGroup>
    <None Update="manifest.json">
      <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
      <CopyToPublishDirectory>PreserveNewest</CopyToPublishDirectory>
    </None>
    <None Update="icon.png" Condition="Exists('icon.png')">
      <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
      <CopyToPublishDirectory>PreserveNewest</CopyToPublishDirectory>
    </None>
    <Content Update="wwwroot\**\*">
      <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
      <CopyToPublishDirectory>PreserveNewest</CopyToPublishDirectory>
    </Content>
  </ItemGroup>

</Project>
```

### 10.2 Minimal `.csproj` — Headless Plugin (Discord + Background Workers Only, No Web UI)

If your plugin does **not** expose Minimal API endpoints, Razor components, or static assets, use `Sdk="Microsoft.NET.Sdk"` without `Microsoft.AspNetCore.App` and reference only the `Microsoft.Extensions.*.Abstractions` packages you need (version `11.0.1`, with `<ExcludeAssets>runtime</ExcludeAssets>`):

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
    <AssemblyName>Plugin.HeadlessExample</AssemblyName>
    <ImplicitUsings>disable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <EnableDynamicLoading>true</EnableDynamicLoading>
    <CopyLocalLockFileAssemblies>true</CopyLocalLockFileAssemblies>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Discord.Net" Version="3.20.2">
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
    <PackageReference Include="Microsoft.Extensions.Configuration.Abstractions" Version="11.0.1">
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
    <PackageReference Include="Microsoft.Extensions.DependencyInjection.Abstractions" Version="11.0.1">
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
    <PackageReference Include="Microsoft.Extensions.FileProviders.Abstractions" Version="11.0.1">
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
    <PackageReference Include="Microsoft.Extensions.Hosting.Abstractions" Version="11.0.1">
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
    <PackageReference Include="Microsoft.Extensions.Logging.Abstractions" Version="11.0.1">
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
  </ItemGroup>

  <ItemGroup>
    <None Update="manifest.json">
      <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
      <CopyToPublishDirectory>PreserveNewest</CopyToPublishDirectory>
    </None>
    <None Update="icon.png" Condition="Exists('icon.png')">
      <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
      <CopyToPublishDirectory>PreserveNewest</CopyToPublishDirectory>
    </None>
  </ItemGroup>

</Project>
```

> **Publishing Rule:** Always publish **framework-dependent and RID-agnostic** (`dotnet publish -c Release`). Do **NOT** pass `--self-contained true` or `-r win-x64` (unless targeting a single OS), so multi-platform `runtimes/<rid>/native/` libraries remain intact and the `.zip` stays well under the 100 MB upload limit.

### 10.3 `manifest.json` Schema

Place a UTF-8 encoded `manifest.json` at the **root** of the plugin archive. Property names are matched **case-insensitively**.

```json
{
  "Name": "Example Plugin",
  "Description": "Provides example slash commands, modals, APIs, and a dashboard.",
  "Version": "1.0.0",
  "Pages": [
    {
      "Title": "Dashboard",
      "Path": "/plugins/example/dashboard",
      "Icon": "speedometer2"
    }
  ]
}
```

| Field | JSON Type | C# Type | Required? | Rules & Constraints |
| :--- | :--- | :--- | :--- | :--- |
| `Name` | `string` | `string?` | Recommended | Display name in the Web UI. Defaults to `"Not Provided"` if omitted or if `manifest.json` fails to deserialize. |
| `Description` | `string` | `string?` | Optional | Human-readable summary of the plugin. |
| `Version` | `string` | `System.Version?` | Recommended | **CRITICAL:** Deserialized directly as `.NET` `System.Version`. **MUST contain 2 to 4 dot-separated non-negative integers** (`"1.0"`, `"1.0.0"`, `"1.2.3.4"`). Single numbers (`"1"`) or SemVer suffixes (`"1.0.0-alpha"`, `"1.0.0+abc"`) **throw a deserialization exception** and discard the entire `manifest.json`! |
| `Pages` | `array` | `List<PluginPageManifest>` | Optional | Links shown in the **Pages** dropdown on the plugin tile. Each item has `Title` (required non-whitespace), `Path` (required, must start with `/` and NOT `//`), and `Icon` (optional Bootstrap Icon name without `bi-`). |

### 10.4 `icon.png` (Optional)

- **Filename:** Literally **`icon.png`** (lowercase — case-sensitive on Linux) at archive root.
- **Format:** Must be a genuine **PNG** image (the host embeds raw bytes with `data:image/png;base64,...`).
- **Recommended Aspect Ratio:** **4:3** (`aspect-ratio: 4/3; object-fit: cover;`).

### 10.5 `.zip` Archive Layout (CRITICAL)

Uploaded `.zip` archives are extracted into `<PluginPath>/<randomSubpath>/` and scanned non-recursively for top-level entry assemblies, `manifest.json`, and `icon.png`. **All top-level plugin files MUST sit directly at the archive root—NEVER inside an enclosing wrapper directory!**

#### Correct `.zip` Structure (WILL LOAD)

```text
Plugin.Greeter.zip
├── Plugin.Greeter.dll              <-- Entry assembly (at ZIP root)
├── Plugin.Greeter.deps.json        <-- Dependency manifest (at ZIP root)
├── Plugin.Greeter.pdb              <-- Optional debug symbols (loaded by In-Memory/Shadow/Direct)
├── manifest.json                   <-- Plugin metadata & Pages navigation (at ZIP root)
├── icon.png                        <-- Optional PNG cover icon (at ZIP root)
├── ThirdPartyDependency.dll        <-- Any plugin-private managed dependencies
├── wwwroot/                        <-- Optional static web assets (served at /_content/Plugin.Greeter/...)
│   └── css/
│       └── greeter.css
└── runtimes/                       <-- Optional native libraries (resolved via .deps.json)
    ├── linux-x64/
    │   └── native/
    │       └── libe_sqlite3.so
    └── win-x64/
        └── native/
            └── e_sqlite3.dll
```

#### Incorrect `.zip` Structure (WILL NOT LOAD)

```text
Plugin.Greeter.zip
└── Plugin.Greeter/                 <-- WRONG: Extra top-level wrapper folder!
    ├── Plugin.Greeter.dll          <-- Missed by non-recursive scanner
    ├── Plugin.Greeter.deps.json
    └── manifest.json
```

### 10.6 Archive Security & Manual Installation

- **Max Upload Size:** `100 MB` (`104,857,600` bytes) on `POST /discord/plugins/upload`.
- **Zip-Slip Protection:** Any entry resolving outside the target extraction folder is rejected and the temporary folder is deleted.
- **Manual Installation:** Alternatively, copy the extracted flat-root files directly into `<PluginPath>/<UniqueFolderName>/` on disk.

---

## 11. Runtime Environment, Configuration & Persistent Storage

### 11.1 Persistent Data Storage (`Content/` Directory)

- **NEVER store persistent databases or user data inside the plugin's own directory:** removing or replacing a plugin recursively deletes `<PluginPath>/<subpath>/`, and under Shadow Copy / In-Memory loading the assembly path is ephemeral or empty.
- Inject **`Microsoft.Extensions.FileProviders.IFileProvider`**, which points to the host's persistent `Content/` directory (`/app/Content` in Docker):
  ```csharp
  String contentRoot = fileProvider.GetFileInfo(String.Empty).PhysicalPath
      ?? throw new InvalidOperationException("Content root path is unavailable.");
  String pluginDataDir = Path.Combine(contentRoot, "Plugin.Greeter");
  Directory.CreateDirectory(pluginDataDir);
  String dbPath = Path.Combine(pluginDataDir, "greeter.db");
  ```

### 11.2 Configuration

- Read configuration via `IConfiguration` (injected into `Startup(IConfiguration)` or any service) or bind strongly typed options with `services.Configure<MyOptions>(configuration.GetSection("PluginExample"))` and inject `IOptions<MyOptions>` / `IOptionsMonitor<MyOptions>`.
- Administrators supply settings via `appsettings.json`, persistent `Content/appsettings.json` (`reloadOnChange: true`), or container environment variables (`PluginExample__ApiKey=...`).
- Always provide safe defaults when configuration keys are absent so the plugin never crashes on load.

### 11.3 Host Container Environment (Linux Docker Production)

The official Linux container (`mcr.microsoft.com/dotnet/aspnet:11.0`) pre-installs and exposes:
- **Native voice libraries:** `libopus` (`libopus0`), `libsodium` (`libsodium23`), `libdave` (`/usr/local/lib/libdave.so`).
- **CLI binaries on `PATH`:** `ffmpeg`, `ffprobe`, `yt-dlp`, `deno`.
- **Cache directory:** `XDG_CACHE_HOME=/opt/.cache`.

---

## 12. Complete Full-Stack Working Example (`Plugin.Greeter`)

Below is a complete, ready-to-compile plugin demonstrating **every** Mauren.Web plugin feature together: Discord slash commands & modals, DI via `Startup`, a clean-unloading `BackgroundService`, Minimal API endpoints, a routable Blazor Razor page (`@page`), a static CSS asset under `wwwroot/`, and `manifest.json` `Pages` integration.

### Directory Layout

```text
Plugin.Greeter/
├── Plugin.Greeter.csproj
├── manifest.json
├── Startup.cs
├── GreeterService.cs
├── GreeterWorker.cs
├── GreeterModule.cs
├── Pages/
│   └── Dashboard.razor
└── wwwroot/
    └── css/
        └── greeter.css
```

### `Plugin.Greeter.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk.Razor">

  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
    <AssemblyName>Plugin.Greeter</AssemblyName>
    <ImplicitUsings>disable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <EnableDynamicLoading>true</EnableDynamicLoading>
    <CopyLocalLockFileAssemblies>true</CopyLocalLockFileAssemblies>
  </PropertyGroup>

  <ItemGroup>
    <FrameworkReference Include="Microsoft.AspNetCore.App" />
  </ItemGroup>

  <ItemGroup>
    <PackageReference Include="Discord.Net" Version="3.20.2">
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
  </ItemGroup>

  <ItemGroup>
    <None Update="manifest.json">
      <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
      <CopyToPublishDirectory>PreserveNewest</CopyToPublishDirectory>
    </None>
    <None Update="icon.png" Condition="Exists('icon.png')">
      <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
      <CopyToPublishDirectory>PreserveNewest</CopyToPublishDirectory>
    </None>
    <Content Update="wwwroot\**\*">
      <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
      <CopyToPublishDirectory>PreserveNewest</CopyToPublishDirectory>
    </Content>
  </ItemGroup>

</Project>
```

### `manifest.json`

```json
{
  "Name": "Greeter",
  "Description": "Full-stack example plugin with Discord interactions, Minimal APIs, Blazor UI, and hosted services.",
  "Version": "1.0.0",
  "Pages": [
    {
      "Title": "Greeter Dashboard",
      "Path": "/plugins/greeter/dashboard",
      "Icon": "chat-heart"
    }
  ]
}
```

### `Startup.cs`

```csharp
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System;

namespace Plugin.Greeter
{
    public class Startup
    {
        private readonly IConfiguration _configuration;

        public Startup(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public void ConfigureServices(IServiceCollection services)
        {
            services.Configure<GreeterOptions>(_configuration.GetSection("PluginGreeter"));
            services.AddSingleton<IGreeterService, GreeterService>();
            services.AddHostedService<GreeterWorker>();
        }

        public void MapEndpoints(IEndpointRouteBuilder endpoints)
        {
            RouteGroupBuilder api = endpoints.MapGroup("/api/plugins/greeter")
                .RequireAuthorization("User");

            api.MapGet("/stats", (IGreeterService greeter) => Results.Ok(new
            {
                GreetingsSent = greeter.GreetingsSent,
                DefaultPrefix = greeter.DefaultPrefix
            }));

            api.MapPost("/preview", (PreviewRequest request, IGreeterService greeter) =>
                Results.Ok(new { Message = greeter.FormatGreeting(request.UserName, request.CustomMessage) }))
                .DisableAntiforgery();
        }
    }

    public sealed record PreviewRequest(String UserName, String? CustomMessage);
}
```

### `GreeterService.cs`

```csharp
using Microsoft.Extensions.Options;
using System;
using System.Threading;

namespace Plugin.Greeter
{
    public sealed class GreeterOptions
    {
        public String DefaultPrefix { get; set; } = "Hello";
    }

    public interface IGreeterService
    {
        Int64 GreetingsSent { get; }
        String DefaultPrefix { get; }
        String FormatGreeting(String userName, String? customMessage = null);
    }

    internal sealed class GreeterService : IGreeterService
    {
        private readonly IOptionsMonitor<GreeterOptions> _options;
        private Int64 _greetingsSent;

        public GreeterService(IOptionsMonitor<GreeterOptions> options)
        {
            _options = options;
        }

        public Int64 GreetingsSent => Interlocked.Read(ref _greetingsSent);

        public String DefaultPrefix => _options.CurrentValue.DefaultPrefix;

        public String FormatGreeting(String userName, String? customMessage = null)
        {
            Interlocked.Increment(ref _greetingsSent);
            String prefix = DefaultPrefix;

            return String.IsNullOrWhiteSpace(customMessage)
                ? $"{prefix}, {userName}!"
                : $"{prefix}, {userName}! {customMessage}";
        }
    }
}
```

### `GreeterWorker.cs`

```csharp
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Plugin.Greeter
{
    internal sealed class GreeterWorker : BackgroundService
    {
        private readonly ILogger<GreeterWorker> _logger;

        public GreeterWorker(ILogger<GreeterWorker> logger)
        {
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("GreeterWorker started.");

            try
            {
                // stoppingToken is linked to both plugin unload and host shutdown,
                // and detached automatically when the plugin unloads.
                await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                // Expected on plugin unload or host shutdown (must exit within 5 seconds)
            }

            _logger.LogInformation("GreeterWorker stopped.");
        }
    }
}
```

### `GreeterModule.cs`

```csharp
using Discord.Interactions;
using Microsoft.Extensions.Logging;
using System;
using System.Threading.Tasks;

namespace Plugin.Greeter
{
    public sealed class GreetModal : IModal
    {
        public String Title => "Send a Custom Greeting";

        [InputLabel("Message")]
        [ModalTextInput("greeting_message", placeholder: "Type your message...", maxLength: 200)]
        public String Message { get; set; } = String.Empty;
    }

    public sealed class GreeterModule : InteractionModuleBase<SocketInteractionContext>
    {
        private const String GreetModalId = "plugin_greeter_modal";

        private readonly ILogger<GreeterModule> _logger;
        private readonly IGreeterService _greeter;

        public GreeterModule(ILogger<GreeterModule> logger, IGreeterService greeter)
        {
            _logger = logger;
            _greeter = greeter;
        }

        [SlashCommand("greet", "Sends a greeting to you.")]
        public async Task GreetAsync([Summary(description: "Optional custom message")] String? message = null)
        {
            _logger.LogDebug("Handling /greet for user {UserId}", Context.User.Id);
            String reply = _greeter.FormatGreeting(Context.User.Username, message);
            await RespondAsync(reply, ephemeral: true);
        }

        [SlashCommand("greet-modal", "Opens a modal to compose a greeting.")]
        public async Task OpenGreetModalAsync()
        {
            await RespondWithModalAsync<GreetModal>(GreetModalId);
        }

        // Exact CustomId match (do NOT use wildcard patterns like "plugin_greeter_modal:*")
        [ModalInteraction(GreetModalId)]
        public async Task HandleGreetModalAsync(GreetModal modal)
        {
            String reply = _greeter.FormatGreeting(Context.User.Username, modal.Message);
            await RespondAsync(reply);
        }
    }
}
```

### `Pages/Dashboard.razor`

```razor
@page "/plugins/greeter/dashboard"
@using Microsoft.AspNetCore.Authorization
@using Microsoft.AspNetCore.Components
@using Microsoft.AspNetCore.Components.Forms
@using Microsoft.AspNetCore.Components.Web
@using Plugin.Greeter
@attribute [Authorize(Policy = "User")]
@inject IGreeterService Greeter

<PageTitle>Greeter Dashboard</PageTitle>

<HeadContent>
    <link rel="stylesheet" href="/_content/Plugin.Greeter/css/greeter.css" />
</HeadContent>

<div class="container-fluid p-3">
    <div class="vstack gap-3">
        <div class="card greeter-banner">
            <div class="card-body d-flex justify-content-between align-items-center">
                <div>
                    <h1 class="h4 mb-1">
                        <i class="bi bi-chat-heart me-2" aria-hidden="true"></i>Greeter Dashboard
                    </h1>
                    <p class="text-body-secondary mb-0">
                        Total greetings sent since load: <strong>@Greeter.GreetingsSent</strong>
                    </p>
                </div>
                <span class="badge text-bg-primary">Prefix: @Greeter.DefaultPrefix</span>
            </div>
        </div>

        <div class="card">
            <div class="card-header">Test Greeting Preview</div>
            <div class="card-body">
                <form method="post" @formname="greeter-preview" @onsubmit="OnPreviewAsync" data-enhance>
                    <AntiforgeryToken />
                    <div class="row g-2">
                        <div class="col-md-4">
                            <input class="form-control" name="UserName" value="@UserName" placeholder="Username" required />
                        </div>
                        <div class="col-md-6">
                            <input class="form-control" name="CustomMessage" value="@CustomMessage" placeholder="Optional message" />
                        </div>
                        <div class="col-md-2">
                            <button class="btn btn-primary w-100" type="submit">Preview</button>
                        </div>
                    </div>
                </form>

                @if (String.IsNullOrWhiteSpace(_preview) is false)
                {
                    <div class="alert alert-success mt-3 mb-0">@_preview</div>
                }
            </div>
        </div>
    </div>
</div>

@code {
    private String? _preview;

    [SupplyParameterFromForm(FormName = "greeter-preview")]
    private String UserName { get; set; } = String.Empty;

    [SupplyParameterFromForm(FormName = "greeter-preview")]
    private String? CustomMessage { get; set; }

    private void OnPreviewAsync()
    {
        if (String.IsNullOrWhiteSpace(UserName) is false)
        {
            _preview = Greeter.FormatGreeting(UserName.Trim(), CustomMessage);
        }
    }
}
```

### `wwwroot/css/greeter.css`

```css
.greeter-banner {
    border-left: 4px solid var(--bs-primary);
}
```

### Build & Package Commands

**Linux / macOS (bash):**
```bash
dotnet publish Plugin.Greeter/Plugin.Greeter.csproj -c Release -o ./publish
(cd ./publish && zip -r ../Plugin.Greeter.zip .)
```

**Windows (PowerShell):**
```powershell
dotnet publish Plugin.Greeter\Plugin.Greeter.csproj -c Release -o .\publish
Compress-Archive -Path .\publish\* -DestinationPath .\Plugin.Greeter.zip -Force
```

> Notice `.\publish\*` (not `.\publish`) and `cd ./publish && zip -r ../Plugin.Greeter.zip .` so all files sit **directly at the root of the `.zip`** without an enclosing `publish/` directory.

---

## 13. Pre-Packaging Verification Checklist

Before emitting or deploying a plugin `.zip`, verify every applicable item:

- [ ] **Target framework & SDK:** Targets `net11.0`; uses `Microsoft.NET.Sdk.Razor` + `<FrameworkReference Include="Microsoft.AspNetCore.App" />` if exposing Razor UI / Minimal APIs / static assets, or `Microsoft.NET.Sdk` for headless plugins.
- [ ] **Unique assembly name:** Entry DLL has a unique filename (`Plugin.<FeatureName>.dll`) to avoid static asset (`/_content/{AssemblyName}/...`) and diagnostic collisions.
- [ ] **Dynamic loading enabled:** `.csproj` sets `<EnableDynamicLoading>true</EnableDynamicLoading>` and `<PluginName>.deps.json` sits next to `<PluginName>.dll` at the archive root.
- [ ] **Host-provided packages excluded from runtime output:** `Discord.Net` (`3.20.2`) and `Microsoft.Extensions.*` (`11.0.x`) use `<ExcludeAssets>runtime</ExcludeAssets>`; ASP.NET Core uses `<FrameworkReference Include="Microsoft.AspNetCore.App" />`.
- [ ] **Exported Discord entry contract:** At least one `public`, non-abstract class inherits from `InteractionModuleBase<SocketInteractionContext>`.
- [ ] **`Startup` conventions (if present):** `public`, non-abstract class whose name ends with `Startup`; `ConfigureServices(IServiceCollection)` returns **`void`** and class has `(IConfiguration)` or `()` constructor; `MapEndpoints(IEndpointRouteBuilder)` is `public` (instance or static).
- [ ] **Clean unloading & disk-unlocking hygiene:** Never reads `Assembly.Location` or `AppContext.BaseDirectory`; hosted services live in the plugin's own assembly, exit within 5 seconds on `stoppingToken`, do not register directly on `IHostApplicationLifetime.ApplicationStopping`, unsubscribe host `DiscordSocketClient` events, dispose timers/streams/clients, and clear SQLite pools if used.
- [ ] **Modal IDs (if present):** `[ModalInteraction("...")]` uses an exact string ID without wildcards.
- [ ] **Web routes, auth & antiforgery (if present):** Routes are namespaced (`/plugins/<slug>/...` and `/api/plugins/<slug>/...`); authorization uses `[Authorize]` / host policies (`"Administrator"`, `"User"`); SSR `<form method="post">` includes `<AntiforgeryToken />` and `@formname`; non-browser POST/PUT/DELETE Minimal API endpoints call `.DisableAntiforgery()`.
- [ ] **Blazor components (if present):** `@page` components are `public`, non-abstract, do not emit `<html>`/`<body>` tags, style cleanly with Bootstrap `5.3.9` dark theme, and implement `IDisposable`/`IAsyncDisposable` if interactive and subscribed to events/timers.
- [ ] **Static assets (if present):** Placed in `wwwroot/`, copied into `wwwroot/` at the archive root, and referenced via `/_content/{AssemblyName}/...`.
- [ ] **`manifest.json` valid:** Valid UTF-8 JSON at archive root; `Version` has 2–4 numeric dot-separated segments (e.g., `"1.0.0"`, NO `-alpha`/`-beta` suffixes); `Pages` entries have non-empty `Title`, local `Path` starting with `/` (not `//`), and optional Bootstrap Icon name without `bi-`.
- [ ] **`icon.png` valid (if present):** Genuine PNG named literally `icon.png` (lowercase) at archive root.
- [ ] **Flat ZIP root & size:** `<PluginName>.dll`, `<PluginName>.deps.json`, `manifest.json`, `icon.png`, and `wwwroot/` sit directly at archive root (no wrapper folder), published framework-dependent and RID-agnostic, total archive size under **100 MB**.
- [ ] **Persistent storage:** All persistent files/databases are stored under the host's `Content/` directory via injected `IFileProvider`, never inside the plugin's extracted directory.
