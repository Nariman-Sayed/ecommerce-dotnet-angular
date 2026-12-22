# Entity Relationship Diagram

This diagram reflects the entities present in `backend/Ecom/Ecom.Core/Entities/Product`.

```mermaid
erDiagram
  CATEGORY ||--o{ PRODUCT : contains
  PRODUCT ||--o{ PHOTO : has

  CATEGORY {
    int Id PK
    string Name
    string Description
  }

  PRODUCT {
    int Id PK
    string Name
    string Description
    decimal OldPrice
    decimal NewPrice
    int CategoryId FK
  }

  PHOTO {
    int Id PK
    string ImageName
    int ProductId FK
  }
```

## Notes

- The current codebase only includes product-catalogue entities (`Category`, `Product`, `Photo`).
- Orders, baskets/cart, users, addresses, ratings, and delivery methods are not implemented in this repository.
