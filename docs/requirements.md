# E-Commerce Backend Requirements

This document describes the current implemented scope of this repository. It is based on the code in `backend/Ecom`.

## Goal

Provide a small catalogue API with products and categories, protected by JWT authentication for write operations.

## Actors

### Anonymous user

- Can read products and categories.

### Admin user (Keycloak realm role: `admin`)

- Can create, update, and delete products and categories.

## Implemented behavior

| Area | Status | Evidence |
|---|---|---|
| Product read endpoints | Implemented | `backend/Ecom/Ecom.API/Controllers/ProductsController.cs` (`GET /api/products`, `GET /api/products/{id}`) |
| Category read endpoints | Implemented | `backend/Ecom/Ecom.API/Controllers/CategoriesController.cs` (`GET /api/categories`, `GET /api/categories/{id}`) |
| Product/category writes require admin role | Implemented | `Authorize(Policy = AuthPolicies.Admin)` on write actions; `AuthPolicies.AdminRole = "admin"` |
| JWT bearer auth configured | Implemented | `backend/Ecom/Ecom.API/Program.cs` (`AddAuthentication().AddJwtBearer`, authority/audience config) |
| SQL Server persistence via EF Core | Implemented | `backend/Ecom/Ecom.infrastructure/InfrastructureRegistration.cs` (`UseSqlServer`, `EcomDatabase`) |
| Local Keycloak realm for development | Implemented | `docker-compose.yml`, `keycloak/realm-export.json` |
| Swagger UI in Development | Implemented | `backend/Ecom/Ecom.API/Program.cs` (`UseSwagger`, `UseSwaggerUI`, OAuth client `ecom-frontend`) |

## Not implemented (planned)

- Orders.
- Inventory/stock tracking.
- Baskets/cart.
- Payments.
- Customer accounts/profile.
- Ratings.
- Frontend.

These items are not exposed by the current API and should not be described as implemented features.

## Known gaps / notes

- The repository does not include a SQL Server Docker service. SQL Server must be available separately.
- The API seeds sample data only in Development when the database is empty (`DbInitializer`).
- Startup fails outside Development when `Authentication:Authority` or `Authentication:Audience` is missing.
