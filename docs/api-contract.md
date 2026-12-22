# API Contract (current)

This file lists the HTTP endpoints implemented in the current code.

## Authentication

- Catalogue reads are anonymous.
- Catalogue writes require a bearer token with the `admin` realm role.
- Missing or invalid token on a protected endpoint: `401 Unauthorized`.
- Authenticated token without the `admin` role: `403 Forbidden`.

## Products (`/api/products`)

| Method | Route | Auth | Notes |
|---|---|---|---|
| GET | `/api/products` | No | Returns all products. |
| GET | `/api/products/{id}` | No | Returns `404` when the product does not exist. |
| POST | `/api/products` | Yes (`admin`) | `multipart/form-data` body (`AddProductRequest`). Returns `201 Created` with the created product. |
| PUT | `/api/products/{id}` | Yes (`admin`) | `multipart/form-data` body (`UpdateProductRequest`). Returns `200 OK` with the updated product, or `404`. |
| DELETE | `/api/products/{id}` | Yes (`admin`) | Returns `204 No Content`, or `404`. |

## Categories (`/api/categories`)

| Method | Route | Auth | Notes |
|---|---|---|---|
| GET | `/api/categories` | No | Returns all categories. |
| GET | `/api/categories/{id}` | No | Returns `404` when the category does not exist. |
| POST | `/api/categories` | Yes (`admin`) | JSON body (`AddCategoryDTO`). Returns `201 Created` with the created category. |
| PUT | `/api/categories/{id}` | Yes (`admin`) | JSON body (`UpdateCategoryDTO`). Returns `200 OK` with the updated category, or `404`. |
| DELETE | `/api/categories/{id}` | Yes (`admin`) | Returns `204 No Content`, or `404`. |

## Error responses

- `GET|POST|PUT|PATCH|DELETE /errors/{statusCode}` is used by status-code page re-execution and returns a standard error payload.

## Not implemented

The API does not currently expose endpoints for orders, payments, baskets/cart, ratings, accounts, or inventory.
