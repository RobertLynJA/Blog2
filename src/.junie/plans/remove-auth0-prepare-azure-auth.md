---
sessionId: session-261220-094303-kozf
---

# Requirements

### Outcome
- Remove Auth0 integration and the `/testuser` and `/testadmin` routes. Keep `/` and public story reads working without Auth0 settings.
- Write a step-by-step Azure and local-development guide for the existing .NET API and React app.
- Prepare for administrator sign-in with Microsoft Entra ID and Azure App Service; actual Azure/React/.NET authentication integration is a later phase.

### Boundaries
- Do not expose replacement admin endpoints or claim authentication works in this phase. Public story endpoints remain anonymous.
- Do not provision or modify live Azure/Auth0 resources; provide manual instructions and a safe cutover checklist instead.
- Assume administrators are provisioned in a single Entra tenant; do not design visitor sign-in.

# Technical Design

### Current implementation
- `API/Program.cs` requires Auth0 settings, configures JWT authentication and the `Admin` policy, and registers the Auth0 client; `API/Controllers/SiteController.cs` contains both protected test routes.
- `API/User/UserManager.cs` and `API/Data/Auth0/` implement an otherwise unused Auth0 management client. React has no Auth0 dependency; `react/src/pages/HomePage.tsx` anonymously fetches `VITE_API_ROOT/api/stories`.
- The API requires a Cosmos connection for `Blog/stories`. `API/Properties/launchSettings.json` uses `http://localhost:5258`; the CORS allowlist permits `http://localhost:3000`.

### Changes
- Remove the test routes and Auth0 startup validation, middleware, policy, configuration, client types, and dependencies. Keep Cosmos configuration and existing public controllers intact. Remove `RestSharp` and `JwtBearer` only after confirming they have no remaining consumers.
- Create `docs/azure-and-local-setup.md` and link it from `react/README.md`. Separate **working now** instructions from **future integration** instructions.
- Document single-tenant Entra app registrations for the SPA and API, a delegated API scope, an API app role and administrator assignment, exact local and deployed SPA redirect URIs, and App Service identity provider/audience configuration. Public APIs require App Service's allow-unauthenticated setting; explain that it delegates route authorization to future API code, rather than protecting admin routes automatically. Warn against switching live settings before staging and cutover checks.
- Document local prerequisites: .NET 10 SDK, Node 24, a reachable Cosmos DB with `Blog/stories`, and a securely supplied `ConnectionStrings__CosmosConnection`. Explain copying the local template or using environment configuration without committing credentials; start the API with its `API` launch profile and run Vite on port 3000 with `VITE_API_ROOT=http://localhost:5258` in ignored `react/.env.local`. Include build, test, browser, API and troubleshooting commands, and explain Vite variables are public.
- Document the future SPA authorization-code-with-PKCE flow and API bearer validation both locally and in Azure. The API must validate issuer, audience, signature and lifetime and enforce the assigned administrator role; App Service adds validation in Azure. Do not rely on client-supplied identity headers. Include local redirect/CORS configuration, staged deployment checks, and credential rotation/decommission guidance after verifying no other Auth0 consumers.
- Explicitly state that App Service authentication has no local emulator, and that authenticated local requests, role checks and end-to-end sign-in are not available until the later integration.

### Future data flow
```mermaid
graph LR
React -->|sign in and request token| Entra
React -->|bearer token| AppService
AppService -->|validated request| API
React -->|local bearer token| LocalAPI
API -->|validate token and admin role| Entra
LocalAPI -->|validate token and admin role| Entra
```

### References
- [App Service identity provider configuration](https://learn.microsoft.com/en-us/azure/app-service/configure-authentication-provider-aad)
- [App Service authentication and anonymous requests](https://learn.microsoft.com/en-us/azure/app-service/overview-authentication-authorization)
- [App Service authentication and local development limitations](https://learn.microsoft.com/en-us/azure/app-service/tutorial-auth-aad)

# Testing

### Automated checks
- Extend `API.Tests` with HTTP-level coverage: the root remains available, removed routes return 404, and anonymous story reads reach the existing mocked story handler without Auth0 configuration. Supply a test Cosmos setting and substitute data dependencies rather than requiring a live database.
- Run the existing API and DataFacade test projects, and run React lint and build. Check that tracked source and configuration no longer contain active Auth0 references.
- Check the documented local commands and configuration against the actual profiles and scripts. Where credentials, a Cosmos instance or an Azure tenant are unavailable, clearly record which live checks could not be run.

### Deferred integration checks
- The guide should describe future local and Azure checks for anonymous story access, valid administrator access, missing/invalid tokens, wrong audience and authenticated non-admin denial; these are not claimed as passing in this phase.

# Delivery Steps

### ✓ Step 1: Remove protected Auth0 routes and middleware
The API exposes no Auth0-protected test routes and retains public endpoints.

- Remove `/testuser` and `/testadmin` from `API/Controllers/SiteController.cs`.
- Remove Auth0-specific JWT authentication, authorization policy and middleware from `API/Program.cs` while preserving story and root routing.
- Add HTTP-level tests for removed routes, root access and anonymous story reads using mocked dependencies.

### ✓ Step 2: Remove Auth0 configuration and client code
The backend builds and starts without Auth0 settings or client dependencies.

- Remove Auth0 startup validation and options binding from `API/Program.cs`, and remove its configuration sections from `API/appsettings.json` and `API/appsettings.Local.json.template`.
- Delete the unused Auth0 user manager, interface, models and options; remove unused `RestSharp` and `JwtBearer` package references from `API/API.csproj`.
- Run API and DataFacade tests and check for remaining active Auth0 references; retain the required Cosmos connection setting.

### ✓ Step 3: Document Azure preparation and future integration
The guide explains how to prepare Entra and App Service without enabling unfinished administrator access.

- Add the Azure section of `docs/azure-and-local-setup.md` with tenant prerequisites, app registrations, SPA redirects, delegated scope, API role assignment, App Service settings and manual cutover guidance.
- Describe future React bearer-token acquisition and consistent .NET validation locally and in Azure, including the anonymous-access and authorization boundary.
- Mark all implementation and authenticated verification as deferred, and link to current Microsoft documentation.

### ✓ Step 4: Document runnable local project setup
Developers can follow the guide to run the existing anonymous React and .NET applications locally.

- Add prerequisites, secure Cosmos configuration, .NET launch and verification steps, and React install, `VITE_API_ROOT`, port 3000, build and lint instructions to the guide.
- Link the guide from `react/README.md` and distinguish current behavior from future local Entra testing.
- Validate commands and project settings where available; record checks blocked by missing external resources.