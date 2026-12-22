# System Architecture

```mermaid
flowchart TB
  Client["Client (Swagger UI or HTTP client)"]

  subgraph API["ASP.NET Core 8 Web API"]
    Ctrl["Controllers (Products, Categories, Errors)"]
    Auth["JWT Bearer auth + Admin policy"]
    Svc["Application services"]
    Data["EF Core DbContext"]
  end

  DB[("SQL Server")]
  KC["Keycloak (local realm: ecom)"]

  Client -->|HTTP + JWT| Auth
  Auth --> Ctrl
  Ctrl --> Svc
  Svc --> Data
  Data --> DB
  API -->|validates JWT issuer/audience| KC
```

This diagram shows the current system shape.

- The API is an ASP.NET Core 8 application (`backend/Ecom/Ecom.API/Program.cs`).
- Data access uses EF Core with SQL Server (`Ecom.infrastructure/InfrastructureRegistration.cs`, connection string `EcomDatabase`).
- Authentication uses JWT bearer tokens from Keycloak (`Authentication:Authority`, `Authentication:Audience`).
- Product and category writes require the `admin` realm role (`AuthPolicies.Admin`).
- The only container defined in `docker-compose.yml` is Keycloak. SQL Server and the API run outside Docker in the documented local setup.
