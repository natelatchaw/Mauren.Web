# Mauren.Web

Discord bot host and plugin-extensible Blazor web application (`net11.0`).

- **Plugin Authoring Contract:** [`INTERFACE.md`](INTERFACE.md)
- **Plugin Manifest Spec:** [`MANIFEST.md`](MANIFEST.md)
- **Engineering Roadmap:** [`ROADMAP.md`](ROADMAP.md)

---

## Navigation & Authorization

- **Admin Area (`/admin/*`):** Bot configuration, Discord connection status, and plugin management live under `/admin/*` with a responsive accordion sidebar, gated behind OIDC `Policies.Administrator` (router, Razor `_Imports.razor`, and CQRS `AuthorizationPipelineBehavior`).
- **Plugin Navbar Entrypoints:** Plugins declaring an `Entrypoint` in `plugin.json` appear in the top navbar (`PluginNavMenu`) automatically filtered by the `[Authorize]` / `[AllowAnonymous]` attributes on their target `@page` component.

---

## Container & Reverse Proxy Configuration

Mount persistent volumes at `/config` (bot configuration, `appsettings.json`, `data.json`, plugins, and DataProtection keys under `/config/DataProtection-Keys`) and `/media` (bulk persistent media storage).

### Forwarded Headers (`ASPNETCORE_FORWARDEDHEADERS_ENABLED`)

When running behind a TLS-terminating reverse proxy (e.g., Nginx Proxy Manager, Traefik, Caddy, SWAG), enable forwarded headers so OIDC `redirect_uri` generation uses `https://` and the external host:

- `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`
  - Configures `ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost`, clears default loopback-only proxy restrictions (`KnownIPNetworks` / `KnownProxies`), and skips `UseHttpsRedirection()`.
- When unset or `false` (default), forwarded headers are disabled so direct LAN/HTTP deployments cannot have `X-Forwarded-*` headers spoofed.
- You can also configure `ForwardedHeaders` directly in `/config/appsettings.json` under the `"ForwardedHeaders"` section (the environment variable overrides JSON via `PostConfigure`).

---

## OpenID Connect (OIDC) Authentication & RBAC

Authentication and role-based policies (`Administrator`, `User`) can be configured in `/config/appsettings.json` under `OpenIdConnect` or overridden with `OIDC_*` environment variables:

| Environment Variable | Description | Default / Notes |
| :--- | :--- | :--- |
| `OIDC_AUTHORITY` | OIDC issuer/provider URL | e.g., `https://auth.example.com/application/o/mauren/` |
| `OIDC_CLIENT_ID` | OIDC client ID | Required |
| `OIDC_CLIENT_SECRET` | OIDC client secret | Required |
| `OIDC_CALLBACK_PATH` | OIDC callback path | `/signin-oidc` |
| `OIDC_SIGNED_OUT_CALLBACK_PATH` | OIDC sign-out callback path | `/signout-callback-oidc` |
| `OIDC_REQUIRE_HTTPS_METADATA` | Require HTTPS for discovery metadata | `true` |
| `OIDC_GET_CLAIMS_FROM_USERINFO` | Fetch claims from UserInfo endpoint | `true` |
| `OIDC_MAP_INBOUND_CLAIMS` | Map JWT claim types to WS-Fed URIs | `false` |
| `OIDC_SCOPES` | Comma-separated scopes to append | e.g., `groups` |
| `OIDC_NAME_CLAIM` | Claim type for display name | `name` |
| `OIDC_ROLE_CLAIM` | Claim type for roles/groups | `http://schemas.microsoft.com/ws/2008/06/identity/claims/role` (set to `groups` for Authentik) |
| `OIDC_USER_ID_CLAIM` | Claim type for user ID | `sub` |
| `OIDC_USER_NAME_CLAIM` | Claim type for username | `preferred_username` |
| `OIDC_EMAIL_CLAIM` | Claim type for email | `email` |
| `OIDC_ADMIN_ROLES` | Comma-separated roles for `Administrator` policy | Empty fails closed |
| `OIDC_USER_ROLES` | Comma-separated roles for `User` policy | Admins inherit `User` automatically; empty fails closed |

### Example: Authentik behind a Reverse Proxy

```env
ASPNETCORE_FORWARDEDHEADERS_ENABLED=true
OIDC_AUTHORITY=https://auth.example.com/application/o/mauren/
OIDC_CLIENT_ID=your-client-id
OIDC_CLIENT_SECRET=your-client-secret
OIDC_SCOPES=groups
OIDC_ROLE_CLAIM=groups
OIDC_ADMIN_ROLES=authentik Admins
```

In Authentik, set the **Redirect URI** to `https://<your-mauren-domain>/signin-oidc`.
