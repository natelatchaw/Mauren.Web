# Mauren.Web Discord Bot — Plugin Format Specification

> **Document Scope:** This specification is completely self-contained. It assumes zero prior knowledge of the host application, its source code, programming language, runtime, or build tooling. Any developer or autonomous agent reading only this document has every detail required to design, compile, package, and deploy a working plugin for **Mauren.Web**.

---

## 1. Overview

**Mauren.Web** is an ASP.NET Core web application and Discord bot host written in **C# on .NET**. It dynamically loads, executes, and unloads Discord bot feature extensions (**plugins**) at runtime without recompiling or restarting the host.

A compatible plugin is:

1. A compiled **.NET class library** (`.dll`) built with **C#** and **Discord.Net**, exporting one or more Discord interaction modules (`IInteractionModuleBase`).
2. Optionally accompanied by a convention-based **`Startup` class** for dependency injection and optional **`IHostedService` / `BackgroundService`** background workers.
3. Packaged alongside its `.deps.json` dependency manifest, third-party dependencies, and optional metadata (`manifest.json`, `icon.png`) into a **flat-root `.zip` archive** (or placed in a dedicated subdirectory under the host's configured plugins directory).

Plugins do **not** require any private/proprietary host SDK packages or custom NuGet feeds. All host contracts use standard public **NuGet.org** packages (`Discord.Net` and `Microsoft.Extensions.*`).

---

## 2. Technology Stack & Compatibility Matrix

| Component | Requirement / Value | Notes |
| :--- | :--- | :--- |
| **Language** | C# | Standard SDK-style class library (`Microsoft.NET.Sdk`). |
| **Target Framework** | `net11.0` (or `net10.0`) | The host solution targets **`net11.0`** (`.NET 11.0`). Plugins targeting `net10.0` also load on `.NET 11.0` via runtime roll-forward and remain compatible with `.NET 10.0` container images (`mcr.microsoft.com/dotnet/aspnet:10.0`). |
| **Discord Library** | `Discord.Net` **`3.20.2`** | Specifically `Discord.Net.Core`, `Discord.Net.Interactions`, `Discord.Net.Rest`, and `Discord.Net.WebSocket` (all included via the `Discord.Net` metapackage on NuGet.org). Match major/minor version `3.20.x` so host-shared assemblies remain binary-compatible. |
| **Extensions Packages** | `Microsoft.Extensions.*` (`11.0.0` for `net11.0`, or `10.0.0` for `net10.0`) | `Configuration.Abstractions`, `DependencyInjection.Abstractions`, `FileProviders.Abstractions`, `Hosting.Abstractions`, `Logging.Abstractions`, `Options`. |
| **Host OS** | Linux x64 (Docker production) & Windows x64 (local development) | Always use `Path.Combine` and exact case-sensitive filenames (`manifest.json`, `icon.png`). |
| **Archive Format** | `.zip` (`application/zip`), **max 100 MB** | Must be flat at archive root (no top-level wrapper folder). |

---

## 3. Plugin Entry Contract & Discovery

The host uses a dynamic plugin loader parameterized on `Discord.Interactions.IInteractionModuleBase`.

### 3.1 How the Host Scans for Plugins

When a plugin directory (either an extracted `.zip` directory or a manually placed subdirectory under the configured plugin root) is loaded:

1. The host enumerates **only top-level `*.dll` files** in that directory (non-recursive).
2. For each `.dll`, the host creates a **collectible `AssemblyLoadContext`** (`isCollectible: true`) backed by an `AssemblyDependencyResolver` initialized from that `.dll`'s physical path.
3. The host inspects `assembly.GetExportedTypes()` across assemblies loaded in that context and filters for types where:
   - `typeof(Discord.Interactions.IInteractionModuleBase).IsAssignableFrom(type)` is `true`
   - `type.IsClass` is `true`
   - `type.IsAbstract` is `false`
4. **Requirement:** A plugin assembly **MUST** export at least one `public`, non-abstract class implementing `Discord.Interactions.IInteractionModuleBase` (typically by inheriting from `Discord.Interactions.InteractionModuleBase<Discord.Interactions.SocketInteractionContext>`).
   - If zero matching types are discovered in a `.dll`, discovery throws an exception internally, the temporary `AssemblyLoadContext` is immediately unloaded, and that `.dll` is skipped. This is how dependency DLLs sitting alongside your plugin DLL are automatically ignored.
5. Every discovered module type is registered with the host's `Discord.Interactions.InteractionService` via `AddModuleAsync(type, pluginServiceProvider)`.
   - A single plugin assembly **MAY** export multiple interaction module classes; all of them will be loaded and registered.

### 3.2 Plugin Identifier & Filename Uniqueness

- The host assigns the plugin's runtime ID to the **exact filename of the entry `.dll`** (e.g., `Plugin.Weather.dll`).
- The plugin loader stores active contexts in a dictionary keyed by this filename.
- **Requirement:** Your plugin's primary assembly filename **MUST be unique** across all plugins installed in the host. Use a descriptive prefixed assembly name such as `Plugin.<FeatureName>.dll` (for example, `Plugin.Weather.dll`, `Plugin.Audio.dll`).

---

## 4. Dependency Injection & Optional `Startup` Convention

Each loaded plugin receives its own **isolated `IServiceProvider`** constructed by the host when the plugin loads and disposed when the plugin unloads.

### 4.1 The `Startup` Class Convention

If your plugin needs to register services, options, database contexts, or background workers, define a **`public`, non-abstract class** in your plugin assembly that adheres to **all** of the following exact rules:

1. **Visibility:** Must be `public` (the host discovers it via `Assembly.GetExportedTypes()`).
2. **Class Name:** `Type.Name` **MUST end with `"Startup"`** (case-sensitive — e.g., `Startup`, `WeatherStartup`, `MyPluginStartup`).
3. **Constructor:** Must have a `public` constructor matching one of these two signatures:
   - `public Startup(IConfiguration configuration)` *(preferred if both exist)*
   - `public Startup()` *(parameterless)*
4. **Method Signature:** Must have a `public` method (instance **or** `static`) named **`ConfigureServices`** with **exactly**:
   - One parameter of type `Microsoft.Extensions.DependencyInjection.IServiceCollection`
   - Return type **`void`**

> **CRITICAL:** `ConfigureServices` **MUST return `void`**, not `IServiceCollection`. Any other return type or parameter list causes the host's discovery predicate to silently ignore the class.

```csharp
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
            // Register plugin-specific services, DbContexts, HttpClients, hosted services, etc.
            services.AddSingleton<IMyService, MyService>();
            services.AddHostedService<MyBackgroundWorker>();
        }
    }
}
```

### 4.2 Service Container Construction Order

When building a plugin's `IServiceProvider`, the host performs these steps in order:

1. Creates a new empty `ServiceCollection`.
2. Discovers all exported classes matching the `Startup` convention and invokes `ConfigureServices(services)` on each.
3. Registers every discovered `IInteractionModuleBase` module class as **Transient** (`services.AddTransient(moduleType)`).
4. Copies host services into the plugin's `ServiceCollection`:
   - **Host singletons** are resolved from the host's root `IServiceProvider` and registered as the **same live singleton instances** in the plugin container.
   - **Non-singleton host services** have their `ServiceDescriptor` copied into the plugin container.
5. Builds the plugin's `IServiceProvider`.

> **Important Ordering Consequence:** Because host services are copied *after* `Startup.ConfigureServices` runs, Microsoft DI's last-registration-wins rule means a plugin **cannot** replace host singleton service interfaces (such as `IDiscordClient` or `IFileProvider`). Register your own plugin-specific interfaces and concrete types.

### 4.3 Host Services Available for Injection

The following standard host services are available for constructor injection into your interaction modules, services, and hosted services:

| Service Type | Lifetime | Description |
| :--- | :--- | :--- |
| `Discord.WebSocket.DiscordSocketClient` | Singleton | The live WebSocket Discord client shared with the host. |
| `Discord.IDiscordClient` | Singleton | Interface forwarding to the same `DiscordSocketClient` singleton. |
| `Discord.Interactions.InteractionService` | Singleton | The host's Discord.Net `InteractionService`. |
| `Discord.Commands.CommandService` | Singleton | The host's Discord.Net `CommandService`. |
| `Microsoft.Extensions.Logging.ILogger<T>` / `ILoggerFactory` | Singleton / Transient | Integrated with the host's logging pipeline and `appsettings.json` log filters. |
| `Microsoft.Extensions.Configuration.IConfiguration` | Singleton | Full host configuration (`appsettings.json`, `Content/appsettings.json`, environment variables). Also passed directly to `Startup(IConfiguration)`. |
| `Microsoft.Extensions.FileProviders.IFileProvider` | Singleton | A `PhysicalFileProvider` rooted at the host's persistent `Content/` directory (`/app/Content` in Docker). |
| `Microsoft.Extensions.Hosting.IHostEnvironment` | Singleton | Host environment info (`ContentRootPath`, `EnvironmentName`, etc.). |
| `Microsoft.Extensions.Hosting.IHostApplicationLifetime` | Singleton | Host application lifecycle cancellation tokens. |

---

## 5. Background / Hosted Services (`IHostedService`)

Plugins may run long-lived background tasks (queues, schedulers, event listeners, streaming workers, etc.) by registering `IHostedService` / `BackgroundService` implementations in `Startup.ConfigureServices`:

```csharp
services.AddHostedService<MyBackgroundWorker>();
```

### 5.1 Lifecycle & Discovery Rules

1. **Plugin-Owned Assembly Filter (CRITICAL):** On plugin load, the host resolves `provider.GetServices<IHostedService>()` and starts **only** those instances whose concrete `Type.Assembly` belongs to the plugin's own `AssemblyLoadContext`.
   - This prevents host `IHostedService`s (copied during container creation) from being started twice.
   - **Requirement:** Any `IHostedService` registered by your plugin **MUST be defined in an assembly loaded inside your plugin's `AssemblyLoadContext`** (typically your plugin's own DLL), not in a host-shared assembly.
2. **Startup:** Each plugin hosted service is started automatically via `StartAsync(hostApplicationLifetime.ApplicationStopping)`.
3. **Shutdown & Unloading:** When a plugin is removed/unloaded (or when the host shuts down):
   - `PluginUnloaded` fires: the host removes the plugin's Discord modules from `InteractionService` and calls `StopAsync(...)` on all running plugin `IHostedService`s.
   - The host disposes the plugin's `IServiceProvider` (`IAsyncDisposable.DisposeAsync()` if implemented, otherwise `IDisposable.Dispose()`).
   - The host calls `AssemblyLoadContext.Unload()`.

### 5.2 Unload Hygiene Requirements

Because plugins run in a **collectible `AssemblyLoadContext`** and can be hot-unloaded at runtime, plugins **MUST**:

- Cooperatively honor the `CancellationToken` passed to `BackgroundService.ExecuteAsync(CancellationToken stoppingToken)` and `IHostedService.StopAsync(CancellationToken)`.
- **Unsubscribe** from any events attached to host singletons (especially `DiscordSocketClient` events such as `MessageReceived`, `UserVoiceStateUpdated`, `ButtonExecuted`, etc.) in `StopAsync` / `Dispose`. Leaving a delegate attached to `DiscordSocketClient` pins the entire `AssemblyLoadContext` in memory and prevents unloading.
- Dispose all timers, `HttpClient`s, streams, file handles, and child processes cleanly.
- If using SQLite (`Microsoft.Data.Sqlite`), clear connection pools (`SqliteConnection.ClearAllPools()`) during shutdown/disposal to avoid file-lock issues on Windows.

---

## 6. Discord Interactions Specification

### 6.1 Module Base Class & Execution Context

- Every interaction module **MUST** be a `public` non-abstract class inheriting from:
  ```csharp
  Discord.Interactions.InteractionModuleBase<Discord.Interactions.SocketInteractionContext>
  ```
- The host constructs `new SocketInteractionContext(discordSocketClient, interaction)` for every dispatched interaction. Do **not** use `ShardedInteractionContext` or custom context types.
- The host configures `InteractionServiceConfig.DefaultRunMode = RunMode.Async`, so command handlers execute asynchronously off the Discord gateway thread.
- Modules are instantiated per interaction using the **plugin's isolated `IServiceProvider`** (so constructor injection resolves both plugin-registered services and host singletons).

### 6.2 Supported Interaction Types

Look closely at what the host's `InteractionHandler` routes automatically vs. what requires manual handling:

| Interaction Type | Attribute | Automatically Routed by Host? | Important Details |
| :--- | :--- | :--- | :--- |
| **Slash Commands** | `[SlashCommand("name", "description")]` | **Yes** | Routed via `DiscordSocketClient.SlashCommandExecuted`. Supports `[Group("name", "description")]` command groups, `[Summary(...)]`, enums, optional parameters, and Discord.Net preconditions. |
| **Modal Submissions** | `[ModalInteraction("custom_id")]` | **Yes** | Routed via `DiscordSocketClient.ModalSubmitted`. **CRITICAL:** The host matches `ModalCommandInfo.Name == socketModal.Data.CustomId` using **exact string equality** — wildcard patterns (such as `"my_modal:*"`) are **NOT** matched by the host's lookup! Use fixed, exact `CustomId` strings. |
| **Buttons / Select Menus** | `[ComponentInteraction(...)]` | **No** | Not currently subscribed in the host's `InteractionHandler`. See note below if needed. |
| **Autocomplete** | `[AutocompleteCommand(...)]` | **No** | Not currently subscribed in the host's `InteractionHandler`. |
| **User / Message Context Commands** | `[UserCommand(...)]`, `[MessageCommand(...)]` | **No** | Not currently subscribed in the host's `InteractionHandler`. |

> **Workaround for Unrouted Interactions:** Because `DiscordSocketClient` and `InteractionService` are injectable singletons, a plugin that needs button/select-menu/autocomplete events may subscribe to `_socketClient.ButtonExecuted`, `_socketClient.SelectMenuExecuted`, or `_socketClient.AutocompleteExecuted` inside a plugin `BackgroundService` (and MUST unsubscribe in `StopAsync`).

### 6.3 Discord Client Configuration & Gateway Intents

The host initializes `DiscordSocketClient` with:

- `EnableVoiceDaveEncryption = true` (Discord DAVE end-to-end encrypted voice is enabled; `libopus`, `libsodium`, and `libdave` are provided by the host).
- Default `GatewayIntents` (`GatewayIntents.AllUnprivileged` — **privileged intents** `MessageContent`, `GuildMembers`, and `GuildPresences` are **NOT** enabled by default). Design commands around slash-command parameters, modals, and REST/guild cache data rather than relying on `MessageContent` or full member presence events.

### 6.4 Error Handling & Command Syncing

- **Automatic Error Embeds:** If a command returns a failed `IResult` or throws an unhandled exception that produces an `InteractionCommandError`, the host's `InteractionHandler` automatically sends a user-facing error embed using `RespondAsync` (if the interaction has not yet been responded to) or `FollowupAsync` (if already deferred/responded).
- **3-Second Discord Ack Window:** For operations taking longer than ~2 seconds, call `await DeferAsync();` early and reply with `await FollowupAsync(...);`.
- **Command Registration (Sync):** The host does **not** automatically register slash commands on startup. After uploading/installing a plugin, an administrator clicks **Sync** (Global or per-Guild, with `deleteMissing: true`) in the host Web UI (`Plugins → Commands`). Ensure all slash command names follow Discord's naming rules (lowercase, 1–32 chars, `^[-_\p{L}\p{N}\p{sc=Deva}\p{sc=Thai}]{1,32}$`).

---

## 7. Assembly Loading, Dependencies & `.csproj` Rules

### 7.1 How `PluginLoadContext` Resolves Assemblies

When your plugin requests a managed assembly (`AssemblyName`) or native library:

1. **Host-First Managed Resolution:** The loader first searches `AssemblyLoadContext.Default.Assemblies` for an already-loaded assembly whose simple name (`AssemblyName.Name`) matches. If found, **the host's assembly instance is returned**.
   - This guarantees type identity for shared contracts like `IInteractionModuleBase`, `SocketInteractionContext`, `DiscordSocketClient`, `IServiceCollection`, `IConfiguration`, `ILogger<T>`, `IFileProvider`, and `IHostedService`.
2. **Plugin-Local Managed Resolution:** If not found in the host's default ALC, the loader resolves the assembly path via `AssemblyDependencyResolver.ResolveAssemblyToPath(assemblyName)` (using `<PluginName>.deps.json`) and loads it isolated into the plugin's `PluginLoadContext`.
3. **Native / Unmanaged Library Resolution:** Resolved via `AssemblyDependencyResolver.ResolveUnmanagedDllToPath(unmanagedDllName)` (which maps to `runtimes/<rid>/native/` via `<PluginName>.deps.json`) and loaded via `LoadUnmanagedDllFromPath`.

### 7.2 Required `.csproj` Configuration

Your plugin `.csproj` **MUST** include `<EnableDynamicLoading>true</EnableDynamicLoading>` so MSBuild generates `<PluginName>.deps.json` and stages dependencies for dynamic loading:

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <!-- Use net11.0 (matches host solution) or net10.0 (also compatible with .NET 10 container) -->
    <TargetFramework>net11.0</TargetFramework>
    <AssemblyName>Plugin.Example</AssemblyName>
    <ImplicitUsings>disable</ImplicitUsings>
    <Nullable>enable</Nullable>

    <!-- REQUIRED: Generates .deps.json and stages runtime/native assets for AssemblyDependencyResolver -->
    <EnableDynamicLoading>true</EnableDynamicLoading>
    <CopyLocalLockFileAssemblies>true</CopyLocalLockFileAssemblies>
  </PropertyGroup>

  <!-- Host-provided packages: ExcludeAssets="runtime" keeps the plugin ZIP small and avoids redundant DLLs -->
  <ItemGroup>
    <PackageReference Include="Discord.Net" Version="3.20.2">
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
    <PackageReference Include="Microsoft.Extensions.Configuration.Abstractions" Version="11.0.0">
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
    <PackageReference Include="Microsoft.Extensions.DependencyInjection.Abstractions" Version="11.0.0">
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
    <PackageReference Include="Microsoft.Extensions.FileProviders.Abstractions" Version="11.0.0">
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
    <PackageReference Include="Microsoft.Extensions.Hosting.Abstractions" Version="11.0.0">
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
    <PackageReference Include="Microsoft.Extensions.Logging.Abstractions" Version="11.0.0">
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
  </ItemGroup>

  <!-- Plugin-private third-party packages: include normally (runtime assets ARE copied & listed in .deps.json) -->
  <!--
  <ItemGroup>
    <PackageReference Include="Microsoft.EntityFrameworkCore.Sqlite" Version="11.0.0" />
  </ItemGroup>
  -->

  <!-- Copy plugin metadata & optional icon into build/publish output root -->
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

> **Publishing Tip:** Publish **framework-dependent and RID-agnostic** (`dotnet publish -c Release` — do **NOT** pass `--self-contained true` or `-r win-x64` unless you only ever target one OS). Framework-dependent publishing keeps `runtimes/<rid>/native/` folders for both Linux and Windows and keeps the archive well under the 100 MB limit.

---

## 8. Metadata, Assets & Archive Packaging Format

### 8.1 `manifest.json` (Optional, Strongly Recommended)

Place a UTF-8 encoded `manifest.json` file at the **root** of the plugin archive. Property names are matched **case-insensitively**.

```json
{
  "Name": "Example Plugin",
  "Description": "Provides example slash commands and modals.",
  "Version": "1.0.0"
}
```

| Field | JSON Type | C# Type | Required? | Rules & Constraints |
| :--- | :--- | :--- | :--- | :--- |
| `Name` | `string` | `string?` | Recommended | Display name shown in the Web UI. Defaults to `"Not Provided"` if omitted or if `manifest.json` fails to parse. |
| `Description` | `string` | `string?` | Optional | Short human-readable summary of the plugin. |
| `Version` | `string` | `System.Version?` | Recommended | **CRITICAL:** Deserialized directly as `.NET` `System.Version`. **MUST contain 2 to 4 dot-separated non-negative integers** (`"1.0"`, `"1.5"`, `"1.0.0"`, or `"1.2.3.4"`). Single numbers (`"1"`) or SemVer pre-release/build tags (`"1.0.0-alpha"`, `"1.0.0+abc"`) will **throw a deserialization exception** and cause the entire `manifest.json` to be discarded! |

### 8.2 `icon.png` (Optional)

- **Filename:** Must be literally **`icon.png`** (lowercase — case-sensitive on Linux) at the root of the plugin archive.
- **Format:** Must be a valid **PNG** image. The host reads its raw bytes and embeds it in the UI with the hardcoded data URI prefix `data:image/png;base64,...` (JPEG/SVG/WebP renamed to `icon.png` will not render reliably).
- **Recommended Aspect Ratio:** **4:3** (the UI renders the cover image with `aspect-ratio: 4/3; object-fit: cover;`).

### 8.3 `.zip` Archive Layout (CRITICAL)

When uploaded via the Web UI (`Plugins → Upload Plugins`), the host extracts the `.zip` into a newly generated random subdirectory `<PluginPath>/<randomSubpath>/`, then scans **only the immediate files** inside `<randomSubpath>/` for `*.dll`, `manifest.json`, and `icon.png`.

**All top-level plugin files MUST sit directly at the root of the `.zip` archive — NEVER wrapped inside a top-level folder!**

#### Correct `.zip` Structure (WILL LOAD)

```text
Plugin.Example.zip
├── Plugin.Example.dll              <-- Entry assembly (at ZIP root)
├── Plugin.Example.deps.json        <-- Dependency manifest (at ZIP root)
├── Plugin.Example.pdb              <-- Optional debug symbols
├── manifest.json                   <-- Plugin metadata (at ZIP root)
├── icon.png                        <-- Optional PNG cover icon (at ZIP root)
├── ThirdPartyDependency.dll        <-- Any plugin-private managed dependencies
└── runtimes/                       <-- Optional native libraries (if used by dependencies)
    ├── linux-x64/
    │   └── native/
    │       └── libe_sqlite3.so
    └── win-x64/
        └── native/
            └── e_sqlite3.dll
```

#### Incorrect `.zip` Structure (WILL NOT LOAD)

```text
Plugin.Example.zip
└── Plugin.Example/                 <-- WRONG: Extra wrapper directory!
    ├── Plugin.Example.dll          <-- Ignored by non-recursive scanner
    ├── Plugin.Example.deps.json
    └── manifest.json
```

### 8.4 Archive Constraints & Security

- **Max Upload Size:** `100 MB` (`104,857,600` bytes).
- **Zip-Slip Protection:** Every entry's resolved path must remain strictly inside the extraction directory; entries with `../` traversal are rejected and the extraction folder is deleted.
- **Manual Installation Alternative:** Instead of uploading a `.zip`, an administrator can place the extracted files into `<PluginPath>/<FolderName>/` on disk (where `<FolderName>` is any unique directory name directly under `<PluginPath>`).

---

## 9. Runtime Environment & Persistent Storage

### 9.1 Persistent Data Storage (`Content/` Directory)

- **Do NOT store persistent databases or user data inside your plugin's own directory:** when a plugin is removed or replaced via the UI, the host recursively deletes the plugin's extracted subdirectory (`Directory.Delete(targetDirectory, recursive: true)`).
- Instead, inject **`Microsoft.Extensions.FileProviders.IFileProvider`** (which points to the host's persistent `Content/` directory, mounted at `/app/Content` in Docker) or read paths from **`IConfiguration`**.
  - Example: obtain the physical root path of `Content/` via `fileProvider.GetFileInfo(string.Empty).PhysicalPath` or resolve specific files via `fileProvider.GetFileInfo("MyPlugin/data.db").PhysicalPath` (ensure the subdirectory exists before opening/creating files).

### 9.2 Plugin Configuration

- Plugins can read settings from `IConfiguration` (injected into `Startup(IConfiguration)` or any service).
- Administrators can supply plugin configuration via the host's `appsettings.json`, persistent `Content/appsettings.json`, or container environment variables (standard ASP.NET Core `__` hierarchy separator, e.g., `MyPlugin__ApiKey=...`).
- Always provide safe defaults when configuration keys are absent so the plugin does not crash on load.

### 9.3 Host Container Environment (Linux Production)

When running inside the host's official Linux Docker container, the following native libraries and CLI tools are pre-installed and available on `PATH` / standard library paths:

- **Native voice libraries:** `libopus`, `libsodium`, `libdave` (for Discord voice & DAVE E2EE).
- **CLI binaries on `PATH`:** `ffmpeg`, `ffprobe`, `yt-dlp`, `deno`.
- **Cache directory:** `XDG_CACHE_HOME=/opt/.cache`.

---

## 10. Complete Minimal Working Example

Below is a complete, ready-to-compile plugin implementing a slash command, a modal interaction, DI service registration via `Startup`, and a clean `BackgroundService`.

### Directory Layout

```text
Plugin.Greeter/
├── Plugin.Greeter.csproj
├── manifest.json
├── Startup.cs
├── GreeterService.cs
├── GreeterWorker.cs
└── GreeterModule.cs
```

### `Plugin.Greeter.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
    <AssemblyName>Plugin.Greeter</AssemblyName>
    <ImplicitUsings>disable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <EnableDynamicLoading>true</EnableDynamicLoading>
    <CopyLocalLockFileAssemblies>true</CopyLocalLockFileAssemblies>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Discord.Net" Version="3.20.2">
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
    <PackageReference Include="Microsoft.Extensions.Configuration.Abstractions" Version="11.0.0">
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
    <PackageReference Include="Microsoft.Extensions.DependencyInjection.Abstractions" Version="11.0.0">
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
    <PackageReference Include="Microsoft.Extensions.Hosting.Abstractions" Version="11.0.0">
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
    <PackageReference Include="Microsoft.Extensions.Logging.Abstractions" Version="11.0.0">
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

### `manifest.json`

```json
{
  "Name": "Greeter",
  "Description": "Example plugin demonstrating slash commands, modals, DI, and hosted services.",
  "Version": "1.0.0"
}
```

### `Startup.cs`

```csharp
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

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
            services.AddSingleton<IGreeterService, GreeterService>();
            services.AddHostedService<GreeterWorker>();
        }
    }
}
```

### `GreeterService.cs`

```csharp
using System;

namespace Plugin.Greeter
{
    public interface IGreeterService
    {
        String FormatGreeting(String userName, String? customMessage = null);
    }

    internal sealed class GreeterService : IGreeterService
    {
        public String FormatGreeting(String userName, String? customMessage = null) =>
            String.IsNullOrWhiteSpace(customMessage)
                ? $"Hello, {userName}!"
                : $"Hello, {userName}! {customMessage}";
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
                await Task.Delay(Timeout.InfiniteTimeSpan, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                // Expected during plugin unload or host shutdown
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

> Notice `.\publish\*` (not `.\publish`) and `cd ./publish && zip -r ../Plugin.Greeter.zip .` — this places all files **directly at the root of the `.zip`** without an enclosing `publish/` directory.

---

## 11. Pre-Packaging Verification Checklist

Before uploading or deploying a plugin `.zip`, verify every item below:

- [ ] **Unique assembly name:** Entry DLL has a unique filename (e.g., `Plugin.<Name>.dll`).
- [ ] **Dynamic loading enabled:** `.csproj` sets `<EnableDynamicLoading>true</EnableDynamicLoading>` and `<PluginName>.deps.json` is present next to `<PluginName>.dll`.
- [ ] **Discord.Net compatibility:** Targets `Discord.Net` `3.20.2` (compatible with host runtime).
- [ ] **Exported module contract:** At least one `public`, non-abstract class inherits from `InteractionModuleBase<SocketInteractionContext>`.
- [ ] **`Startup` signature (if present):** Class is `public`, non-abstract, name ends with `"Startup"` (case-sensitive), has a `public` `(IConfiguration)` or `()` constructor, and has a `public` method `void ConfigureServices(IServiceCollection services)` (returning `void`).
- [ ] **Hosted services (if present):** Concrete `IHostedService` / `BackgroundService` classes live in the plugin's own assembly, honor `CancellationToken`, and unsubscribe any host `DiscordSocketClient` event handlers on shutdown.
- [ ] **Modal IDs (if present):** `[ModalInteraction("...")]` uses an exact string ID without wildcards.
- [ ] **`manifest.json` valid:** Valid UTF-8 JSON at archive root; `Version` uses 2–4 numeric dot-separated segments (e.g. `"1.0.0"`, no `-alpha`/`-beta` suffixes).
- [ ] **`icon.png` valid (if present):** Actual PNG file named exactly `icon.png` (lowercase) at archive root.
- [ ] **Flat ZIP root:** `<PluginName>.dll`, `<PluginName>.deps.json`, `manifest.json`, and `icon.png` are directly at the root of the `.zip` (no wrapper folder), and total archive size is under **100 MB**.
- [ ] **Persistent storage:** Long-lived data is written under the host's `Content/` directory (via `IFileProvider`), not inside the plugin's extracted directory.

