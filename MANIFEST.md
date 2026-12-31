# Mauren.Web — Plugin Manifest & Navigation Discovery Specification

> **Document Scope:** Formal specification for plugin manifest discovery, metadata schemas, visual assets, host navigation integration, and unload-safe projection. Companion code-level and runtime interface specification: [`INTERFACE.md`](INTERFACE.md).
>
> **Specification Baseline:** Targets **Mauren.Web** (`v0.1.0-preview.6`) on **.NET 11 (`net11.0`)** backed by **`Mauren.Extensions.Plugins` `0.3.1`** (`Abstractions`, `Plugins`, `Hosting`, and `AspNetCore`).

---

## 1. Overview & Purpose

The **Mauren.Web** plugin manifest provides an ASP.NET Core / Blazor host application with structured plugin metadata—such as a primary navigation entry point (`title`, `icon`, main route), optional per-route labels and icons, provenance metadata (`id`, `version`, `author`, publish date), and visual assets—so the host can discover and render plugin navigation links and tiles without hardcoding route conventions such as `/plugins/{pluginId}/index`.

---

## 2. Architectural & Dependency Constraints

### 2.1 Library & Packaging Boundaries

- **No Engine Contract Changes:** The manifest system **MUST NOT** add new contracts or types to `Mauren.Extensions.Plugins` or `Mauren.Extensions.Plugins.Abstractions`.
- **No Shared Contracts Assembly:** Plugin authors **MUST NOT** be required to reference a shared C# contracts assembly or a host NuGet package. **Mauren.Web** is an open-source host deployed as a Docker container application rather than a NuGet library.
- **Bundled Assets vs. Persistent Runtime Storage:** The manifest (`plugin.json`), cover `icon.png`, and `wwwroot/` static assets are read-only files packaged inside the plugin archive. Any runtime-written data **MUST** use the host's explicit keyed `IFileProvider` services—**`"config"`** (`/config`, fast cache/appdata for lightweight configuration, JSON state, and SQLite databases) vs. **`"media"`** (`/media`, bulk array storage for large/persistent media files). See [`INTERFACE.md`](INTERFACE.md#111-persistent-data-storage-config-vs-media-keyed-ifileproviders) for usage details.

### 2.2 Host Integration & Unload Safety

- **Lifecycle Hooks:** Host manifest discovery leverages existing `Mauren.Extensions.Plugins` / `Mauren.Extensions.Plugins.AspNetCore` lifecycle hooks (`IPluginLifecycleHandler<TContract>`, `IPluginLoader<TContract>`, `IPluginComponentAssemblies`) and reacts dynamically to plugin load, reload, and unload events.
- **Collectible Unload Safety (CRITICAL):** Parsed manifest values **MUST** be projected into plain host DTOs/records containing primitives, strings, and relative paths only. The host **MUST NEVER** retain strong references to plugin `Assembly`, `Type`, or `AssemblyLoadContext` instances so collectible load contexts can garbage-collect cleanly on unload.

---

## 3. Manifest Format & Schema Distribution

### 3.1 File Format & Placement

- **Encoding & Placement:** The manifest is a UTF-8 encoded JSON file placed directly at the **root** of the plugin archive (non-recursive discovery). Property names are matched **case-insensitively**.
- **Filename:** **`plugin.json`** (lowercase — case-sensitive on Linux), chosen for built-in .NET `System.Text.Json` support and natural extensibility, with JSON Schema / XSD support as needed.

### 3.2 Schema Hosting & Extensibility

- **Repository Source of Truth:** The authoritative JSON Schema (Draft-07) is committed at [`schemas/plugin.schema.json`](schemas/plugin.schema.json) alongside the host application.
- **Public Schema Hosting & Versioning:** CI workflows (`.github/workflows/pages-schemas.yml` and `.gitlab-ci.yml`) validate and publish versioned snapshots keyed to `<VersionPrefix>` and optional `<VersionSuffix>` in `Directory.Build.props` (`schemas/v<VersionPrefix>[-<VersionSuffix>]/plugin.schema.json` and `schemas/latest/plugin.schema.json`) and automatically stamp `"$id"` to match each published URL via GitHub Pages / GitLab Pages so external plugin authors can reference `"$schema"` in their IDE without taking a host NuGet dependency.
- **Minimal Required Surface:** Required fields are kept minimal. Richer fields (per-route metadata, provenance such as version/author/publish date, and images/assets) are optional with sensible fallbacks and unknown-field tolerance (`additionalProperties: true`).

---

## 4. Manifest Schema & Field Definitions

### 4.1 Example Manifest

```json
{
  "$schema": "https://natelatchaw.github.io/Mauren.Web/schemas/v0.1.0-preview.6/plugin.schema.json",
  "Name": "Example Plugin",
  "Description": "Provides example slash commands, modals, APIs, and a dashboard.",
  "Version": "1.0.0",
  "Icon": "./icon.png",
  "Entrypoint": "/plugins/example/dashboard",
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

### 4.2 Root Properties

| Field | JSON Type | Host C# Type | Requirement | Rules & Constraints |
| :--- | :--- | :--- | :--- | :--- |
| `Name` | `string` | `string?` | Recommended | Display name in the Web UI. Defaults to `"Not Provided"` if omitted or if the manifest fails to deserialize. |
| `Description` | `string` | `string?` | Optional | Human-readable summary of the plugin. |
| `Version` | `string` | `System.Version?` | Recommended | **CRITICAL:** Deserialized directly as `.NET` `System.Version`. **MUST contain 2 to 4 dot-separated non-negative integers** (`"1.0"`, `"1.0.0"`, `"1.2.3.4"`). Single numbers (`"1"`) or SemVer suffixes (`"1.0.0-alpha"`, `"1.0.0+abc"`) **throw a deserialization exception** and discard the entire manifest. |
| `Icon` | `string` | `Uri?` | Optional | Cover icon reference: either a plugin-scoped relative image path (e.g. `"./icon.png"`, `"assets/logo.webp"`) resolved to a `data:` URI, or an `https://` URL. Defaults to `"icon.png"` at the archive root if omitted. |
| `Entrypoint` | `string` | `string?` | Optional | Local relative route to the plugin's primary entry point page (trimmed; **MUST start with `/` and MUST NOT start with `//`**). Used by the **Open** link on the **Installed Plugins** tile (`/admin/plugins/installed`) and in the top navbar (filtered automatically by the target `@page`'s `[Authorize]`/`[AllowAnonymous]` attributes). |
| `Pages` | `array` | `IReadOnlyList<PluginPageMetadata>` | Optional | Additional navigation links exposed by the plugin manifest. |

### 4.3 `Pages` Entry Validation Rules

Each item in `Pages` represents a routable Blazor `@page` component exposed by the plugin and is subject to strict host validation:

| Property | Requirement | Rules & Constraints |
| :--- | :--- | :--- |
| `Title` | **Required** | Non-whitespace string (trimmed). Entries with a missing or blank `Title` are silently filtered out. |
| `Path` | **Required** | Local relative path (trimmed). **MUST start with `/` and MUST NOT start with `//`** (external URLs and protocol-relative URLs are rejected). Must match the `@page` route of the target Razor component. |
| `Icon` | Optional | Bootstrap Icons name **without** the `bi-` prefix (e.g., `"speedometer2"`, `"music-note-beamed"`, `"gear"`). The host renders `<i class="bi bi-{Icon}"></i>`. |

---

## 5. Visual Assets & Cover Icon

- **Manifest `Icon` Property (Optional):** Accepts either a **plugin-scoped relative path** (e.g. `"./plugin-name-icon.png"`, `"assets/logo.webp"`) or an **`https://` URL** (`"https://example.com/icon.png"`).
- **Default Fallback (`icon.png`):** When `Icon` is omitted or whitespace, the host probes for **`icon.png`** (lowercase — case-sensitive on Linux) at the archive root.
- **Supported Local Formats:** `.png` (`image/png`), `.jpg`/`.jpeg` (`image/jpeg`), `.webp` (`image/webp`), and `.gif` (`image/gif`), encoded by the host as `data:<mime>;base64,...` (max **2 MB**).
- **Recommended Aspect Ratio:** **4:3** (`aspect-ratio: 4/3; object-fit: cover;`).

---

## 6. Path & Metadata Security

- **Route & Asset Path Validation:** All relative paths declared in the manifest (including `Entrypoint`, `Pages[].Path`, and `Icon`) **MUST** be validated to prevent path traversal (`..`), rooted paths (`/` or drive letters), protocol-relative redirects (`//`), and unsafe URI schemes (`http://`, `file://`, `javascript:`, `data:`). Remote `Icon` values **MUST** use `https://`.
- **Untrusted Metadata Handling:** Third-party manifest strings (names, descriptions, titles, icons, and metadata) **MUST** be treated as untrusted input and rendered safely by the host UI.

---

## 7. Project Packaging (`.csproj`)

Include the manifest and optional `icon.png` in your plugin `.csproj` so they are copied to both build and publish output roots:

```xml
<ItemGroup>
  <None Update="plugin.json">
    <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
    <CopyToPublishDirectory>PreserveNewest</CopyToPublishDirectory>
  </None>
  <None Update="icon.png" Condition="Exists('icon.png')">
    <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
    <CopyToPublishDirectory>PreserveNewest</CopyToPublishDirectory>
  </None>
</ItemGroup>
```

---

## 8. Pre-Packaging Verification Checklist

Before emitting or deploying a plugin `.zip`, verify every applicable manifest item:

- [ ] **Valid UTF-8 JSON at archive root:** Manifest sits directly at the `.zip` root (never inside an enclosing wrapper folder).
- [ ] **Valid `Version`:** Contains 2–4 numeric dot-separated segments (e.g., `"1.0.0"`, with no `-alpha`/`-beta` suffixes).
- [ ] **Valid `Entrypoint` (if present):** Local path starting with `/` (not `//`).
- [ ] **Valid `Pages` entries (if present):** Non-empty `Title`, local `Path` starting with `/` (not `//`), and optional Bootstrap Icon name without `bi-`.
- [ ] **Valid `Icon` / `icon.png` (if present):** Either a valid `https://` URL or a plugin-scoped relative `.png`/`.jpg`/`.jpeg`/`.webp`/`.gif` file (≤ 2 MB), or lowercase `icon.png` at the archive root.
