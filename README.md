# Ecom API

Backend API for a small e-commerce catalogue. It is built with ASP.NET Core 8 and uses SQL Server for data storage.

## What works today

- Product catalogue endpoints (list, get by id, create, update, delete).
- Category endpoints (list, get by id, create, update, delete).
- JWT bearer authentication with a local Keycloak realm.
- Admin-only writes for products and categories (admin realm role).
- Swagger UI in Development.
- Integration and unit tests.

## What is not built yet

- Orders (planned).
- Inventory/stock tracking (planned).
- Basket/cart, payments, customer accounts, ratings, and frontend.

## Architecture

The solution is a layered .NET backend:

- Ecom.API - controllers, authentication setup, Swagger setup.
- Ecom.Application - application services and DTOs.
- Ecom.Core - entities and shared DTOs.
- Ecom.infrastructure - EF Core DbContext, migrations, and file/image storage.

External services used by the current code:

- SQL Server (EF Core). Connection string name: EcomDatabase.
- Keycloak (JWT authority for local development).

See [docs/architecture.md](docs/architecture.md) and [docs/erd.md](docs/erd.md).

## Prerequisites

- .NET 8 runtime/target support, and a .NET SDK that can open `backend/Ecom/Ecom.slnx`. The projects target `net8.0`, but the `.slnx` solution format requires .NET SDK 9.0.200 or newer to build or test from the solution file (`.NET SDK 8.0.428` fails with `MSB4068`; SDKs such as `9.0.315` and `10.0.301` work).
- SQL Server reachable by the configured connection string.
- Docker (for local Keycloak).

## How to run

> SDK note: use a .NET SDK 9.0.200 or newer for `dotnet build` / `dotnet test` commands that target `backend/Ecom/Ecom.slnx`. The built projects still target `net8.0`.

### 1. Start Keycloak

From the repository root:

```bash
docker compose up -d keycloak
```

Keycloak listens on http://localhost:8080 (bound to 127.0.0.1 by docker-compose.yml). The ecom realm is imported from keycloak/realm-export.json.

### 2. Configure the API

The API reads these settings:

- ConnectionStrings:EcomDatabase (default in `backend/Ecom/Ecom.API/appsettings.json` points to `localhost\SQLEXPRESS`, database `EcomDb`, trusted connection).
- Authentication:Authority (Development default: http://localhost:8080/realms/ecom).
- Authentication:Audience (Development default: ecom-api).

For non-Development environments, provide Authentication__Authority and Authentication__Audience (startup fails if they are missing).

### 3. Run the API

```bash
dotnet run --project backend/Ecom/Ecom.API/Ecom.API.csproj
```

In Development the API starts Swagger and seeds sample data when the database is empty.

- Swagger UI: http://localhost:5262/swagger (HTTP profile) or https://localhost:7032/swagger (HTTPS profile).
- The HTTP URL comes from `backend/Ecom/Ecom.API/Properties/launchSettings.json`.

> Note: the repo does not include a SQL Server container or an automatic migration step. Make sure SQL Server is running and the EcomDb database schema is available before calling the API.

## Get a Keycloak token and call a protected endpoint

Development users from keycloak/realm-export.json:

- admin / admin-password (has admin realm role)
- customer / customer-password (has customer realm role)

Swagger UI (recommended):

1. Start Keycloak and the API.
2. Open http://localhost:5262/swagger.
3. Click **Authorize**.
4. Sign in as admin / admin-password with the ecom-frontend client (authorization code + PKCE).
5. Call a protected endpoint, for example POST /api/products or POST /api/categories.
6. Use **Authorize** > **Logout** to switch users.

Expected authorization behavior:

- No token on a protected write endpoint: 401 Unauthorized.
- Token without admin role (for example customer): 403 Forbidden.
- Token with admin role: request is authorized.

The protected write endpoints are the POST, PUT, and DELETE actions on /api/products and /api/categories. All GET endpoints are anonymous.

## How to run the tests

```bash
dotnet test backend/Ecom/Ecom.slnx
```

The test run includes unit tests and integration tests. Integration tests use an in-memory test host and a test JWT issuer; they do not require Docker, Keycloak, or SQL Server.

## Documentation

- [docs/requirements.md](docs/requirements.md) - implemented scope and known gaps.
- [docs/architecture.md](docs/architecture.md) - current system shape.
- [docs/erd.md](docs/erd.md) - current entity relationship diagram.
- [docs/api-contract.md](docs/api-contract.md) - implemented HTTP endpoints.
- [docs/keycloak-local.md](docs/keycloak-local.md) - local Keycloak and Swagger sign-in details.
- [docs/definition-of-done.md](docs/definition-of-done.md) - branch and PR conventions.

