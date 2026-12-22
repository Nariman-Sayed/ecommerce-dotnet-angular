# Ecom API

Backend API for a small e-commerce catalogue. It is built with ASP.NET Core 8 and uses SQL Server for data storage.

## What works today

- Product catalogue endpoints (list, get by id, create, update, delete).
- Category endpoints (list, get by id, create, update, delete).
- JWT bearer authentication with a local Keycloak realm.
- Admin-only writes for products and categories (dmin realm role).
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

## Documentation

- [docs/requirements.md](docs/requirements.md) - implemented scope and known gaps.
- [docs/architecture.md](docs/architecture.md) - current system shape.
- [docs/erd.md](docs/erd.md) - current entity relationship diagram.
- [docs/api-contract.md](docs/api-contract.md) - implemented HTTP endpoints.
- [docs/keycloak-local.md](docs/keycloak-local.md) - local Keycloak and Swagger sign-in details.
- [docs/definition-of-done.md](docs/definition-of-done.md) - branch and PR conventions.
