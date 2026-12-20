# Azure and Local Setup

This guide covers how to run the applications as they work today and how to prepare for a later Microsoft Entra ID integration. Authentication is **not implemented** in this phase: public story reads remain anonymous, and the API has no administrator endpoints or role checks.

## Local development (working now)

### Prerequisites and Cosmos DB configuration

- Install the .NET 10 SDK, Node.js 24 (which includes npm), and Git.
- Have network access to a Cosmos DB account that contains the `Blog` database and `stories` container. The API requires this connection at startup and uses it for real story reads; local API/browser checks therefore require reachable Cosmos DB credentials and data.
- Supply the Cosmos connection string securely. Do not commit credentials, paste them into tracked files, or place secrets in React/Vite configuration.

To use the API's `Local` launch profile, copy the template only if the local file does not already exist:

```sh
cp API/appsettings.Local.json.template API/appsettings.Local.json
```

Edit `API/appsettings.Local.json` and set `ConnectionStrings:CosmosConnection` to the Cosmos connection string. The API-specific `.gitignore` excludes this local file. Alternatively, supply the setting through the environment variable `ConnectionStrings__CosmosConnection` in the shell that starts the API. The launch profile sets `ASPNETCORE_ENVIRONMENT=Local`, so ASP.NET Core loads `appsettings.Local.json`.

### Build, tests, and run the API

From the repository root:

```sh
dotnet restore API/API.csproj
dotnet build API/API.csproj
dotnet test API.Tests/API.Tests.csproj
dotnet test DataFacade.Tests/DataFacade.Tests.csproj
dotnet run --project API/API.csproj --launch-profile API
```

The `API` launch profile listens at `http://localhost:5258` and opens Swagger at `http://localhost:5258/swagger`. Keep this process running in its terminal. The test projects replace the story mediator with mocks and do not require a live Cosmos account; manually requesting stories from the running API does require a reachable database.

Use the project-scoped commands above for backend builds. `Blog2.sln` currently references a missing `web/web.esproj`, so a solution-level build fails until that stale entry is repaired.

In another terminal, check the API and public routes:

```sh
curl -i http://localhost:5258/
curl -i http://localhost:5258/api/stories
curl -i http://localhost:5258/testuser
curl -i http://localhost:5258/testadmin
```

The root should return `200`, anonymous story reads should return `200` when Cosmos is available, and the removed `/testuser` and `/testadmin` routes should return `404`.

### Run the React app

From the repository root, install the locked dependencies and create the ignored local environment file:

```sh
cd react
npm ci
```

From the `react/` directory, create or edit `.env.local` with:

```dotenv
VITE_API_ROOT=http://localhost:5258
```

The React `.gitignore` excludes `*.local`, including `.env.local`. Start Vite explicitly on the port allowed by the API's current CORS configuration:

```sh
npm run dev -- --host 127.0.0.1 --port 3000
```

Open `http://localhost:3000/` in a browser. The home page requests `http://localhost:5258/api/stories`; the API CORS allowlist currently includes `http://localhost:3000`. If you change the development port, update the API CORS allowlist to the exact new origin and restart the API.

Run the frontend checks from `react/`:

```sh
npm run lint
npm run build
```

There is no React test script in `package.json`. Vite variables are embedded in client-side code and are public; use `VITE_API_ROOT` only for non-secret configuration such as an API base URL. Never put Cosmos keys, client secrets, or credentials in `.env.local` or any `VITE_*` setting.

### Local troubleshooting

- **API reports missing Cosmos configuration:** Check that `API/appsettings.Local.json` exists and has a non-empty `ConnectionStrings:CosmosConnection`, or set `ConnectionStrings__CosmosConnection` in the API process environment.
- **Cosmos connection or query fails:** Verify the endpoint/key, network/firewall access, and that database `Blog` and container `stories` exist and contain story data. The automated API tests mock the mediator and do not validate your Cosmos account.
- **Browser shows a CORS error:** Use Vite on `http://localhost:3000`, confirm the API's origin allowlist includes that exact scheme/host/port, and restart both development processes after changing configuration.
- **React still calls the deployed API:** Confirm `react/.env.local` contains `VITE_API_ROOT=http://localhost:5258` and restart Vite; Vite reads its environment files when the dev server starts.
- **Stories fail but `/` works:** Inspect API output and Swagger at `http://localhost:5258/swagger`; the root route does not use Cosmos, while story endpoints do.

## Azure preparation for future administrator sign-in

These are manual preparation instructions only. Do not change production identity settings or credentials until the later integration is implemented and the staging checks below pass.

### Before creating registrations

- Use one Microsoft Entra workforce tenant for the administrators. Record its tenant ID and use single-tenant app registrations; this design is not for visitor or multi-tenant sign-in.
- Identify the production API App Service name and confirm the deployed React origin. The repository currently allows `https://www.robertlynja.com` in API CORS; verify this is still the actual frontend origin before registering it.
- Keep the SPA and API as separate app registrations. The browser app is a public client and must not contain a client secret.

### Register the API and its permissions

1. In the Microsoft Entra admin center, go to **Entra ID → App registrations → New registration**. Register the API for **Accounts in this organizational directory only**. Save its Application (client) ID and Directory (tenant) ID.
2. In the API registration, open **Expose an API** and set the Application ID URI to `api://<API_CLIENT_ID>` (the default for a single-tenant registration).
3. Add a delegated scope named `access_as_user`, with a clear consent description. The resulting permission will be `api://<API_CLIENT_ID>/access_as_user`. In the later integration, the SPA requests this scope when asking for an API access token.
4. In the API registration, open **App roles → Create app role** and define an enabled role with **Allowed member types: Users/Groups**, **Value: `Stories.Admin`**, and a description that it grants administrator-only story management. Do not create any protected endpoints in this preparation phase.
5. After the registration is created, open its **Enterprise applications** entry and assign only the intended administrator users or groups to the `Stories.Admin` role. Verify the assignment is to the API enterprise application, not just an SPA user assignment.

### Register the React SPA

1. Create a second registration in the same tenant, with **Accounts in this organizational directory only**.
2. Under **Authentication**, add a **Single-page application (SPA)** platform and register these exact redirect URIs for the current root-page flow:
   - Local: `http://localhost:3000/`
   - Production (existing CORS origin; confirm it is still the deployed React origin): `https://www.robertlynja.com/`
3. In **API permissions**, add the API's delegated `access_as_user` scope. Grant tenant admin consent when required by the organization.
4. Use this SPA registration's client ID in the future React/MSAL configuration. Never put an API client secret, App Service secret, or other credential in a `VITE_*` variable or browser bundle.

The current React app runs at the origin root and does not have a dedicated authentication callback route. The future MSAL `redirectUri` must exactly match one of the registered values above. If the deployed frontend host or callback path changes, update both the app registration and React configuration together.

### Configure the API App Service identity provider

After the API is deployed to a staging App Service, configure its platform authentication manually:

1. In the App Service, open **Settings → Authentication → Add identity provider → Microsoft**. Choose the same workforce tenant and use the existing API app registration.
2. For the API registration's **Web** platform, add the App Service callback URI `https://<API_APP_SERVICE_NAME>.azurewebsites.net/.auth/login/aad/callback`. This callback belongs to App Service authentication; it is separate from the SPA redirect URIs above. Follow the portal's current callback value if it differs for the selected provider configuration.
3. Set the issuer to the single-tenant authority `https://login.microsoftonline.com/<TENANT_ID>/v2.0` and configure **Allowed token audiences** for the API's expected access-token `aud`. The API client ID is accepted by default; add the Application ID URI only if the tokens used by the API have that value as their audience. Confirm the value from a valid API token during the later integration rather than allowing unrelated audiences.
4. Keep any client secret required by the App Service provider in App Service settings or a Key Vault reference, not in source control or the React application. Use a staging slot and slot-sticky secret settings where applicable.
5. Set unauthenticated requests to **Allow unauthenticated access / Allow anonymous requests (no action)**. Public story endpoints must remain callable without a token. This setting does not protect administrator routes: App Service will not infer which API actions require the `Stories.Admin` role. Future .NET authorization code must protect each administrator endpoint and return `401`/`403` as appropriate.

App Service authentication runs in Azure and can add a platform-level token validation boundary, but this project will also validate the bearer token in the API. Do not authorize requests from client-supplied identity headers such as `X-MS-CLIENT-PRINCIPAL`; validate the presented bearer token and claims in trusted API code.

### Future request and authorization flow

The later implementation should use MSAL's authorization-code-with-PKCE flow in React. The SPA requests the delegated API scope and sends the resulting API access token as `Authorization: Bearer <token>` to the API. The .NET API must validate the signature using the tenant's signing metadata, issuer/tenant, audience, and token lifetime, then enforce the required `scp` scope and the `Stories.Admin` role for administrator-only actions. The API performs the same token validation locally and in Azure; App Service adds its own validation in Azure.

For local authenticated development, the future MSAL redirect URI is `http://localhost:3000/`, and the API runs at `http://localhost:5258`. The API's CORS allowlist must include the exact local SPA origin `http://localhost:3000`; production must likewise allow only the confirmed frontend origin. CORS is not authentication or authorization. The current API has no Entra bearer validation, so authenticated local requests, role enforcement, and end-to-end sign-in are **not available until the later integration**. App Service authentication has no local emulator; do not treat local runs as a test of Easy Auth.

```mermaid
graph LR
React -->|sign in and request token| Entra
React -->|bearer token| AppService
AppService -->|validated request| API
React -->|local bearer token| LocalAPI
API -->|validate token and admin role| Entra
LocalAPI -->|validate token and admin role| Entra
```

### Staging and safe cutover checklist

Do not switch live settings until the later integration is deployed and all checks pass against staging:

- Confirm anonymous story reads continue to succeed both locally and through the staging App Service.
- Confirm an assigned administrator can access an administrator-only action and an authenticated non-admin is denied with `403`.
- Confirm missing or invalid tokens and tokens with the wrong issuer, audience, signature, or lifetime are rejected on protected actions with `401`.
- Confirm the SPA uses only the intended single-tenant authority and exact redirect URI; verify API CORS rejects unlisted origins.
- Confirm App Service allows anonymous requests for public routes while the API's own role policy protects admin routes; verify no code relies on identity headers supplied by the browser.
- Deploy and verify the staging slot first, review App Service authentication/audience and secret settings, then use the approved slot-swap or release process. Keep a rollback path and do not change production before approval.

After verifying that no other service, deployment, or operator workflow consumes Auth0, rotate or revoke the old Auth0 credentials and remove them from any remaining secret stores and deployment configuration. Do not revoke shared credentials based only on this repository's cleanup.

### Microsoft references

- [Configure Microsoft Entra authentication for App Service](https://learn.microsoft.com/en-us/azure/app-service/configure-authentication-provider-aad)
- [App Service authentication, authorization, and anonymous requests](https://learn.microsoft.com/en-us/azure/app-service/overview-authentication-authorization)
- [App Service authentication tutorial and platform behavior](https://learn.microsoft.com/en-us/azure/app-service/tutorial-auth-aad)
- [Microsoft identity platform authorization code flow and SPA PKCE redirects](https://learn.microsoft.com/en-us/entra/identity-platform/v2-oauth2-auth-code-flow)
- [Expose a web API scope](https://learn.microsoft.com/en-us/entra/identity-platform/quickstart-configure-app-expose-web-apis)
- [Add app roles and receive them in tokens](https://learn.microsoft.com/en-us/entra/identity-platform/howto-add-app-roles-in-apps)
- [Access-token claims and audience validation](https://learn.microsoft.com/en-us/entra/identity-platform/access-token-claims-reference)
- [Verify scopes and app roles in a protected API](https://learn.microsoft.com/en-us/entra/identity-platform/scenario-protected-web-api-verification-scope-app-roles)