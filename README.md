# Custom ADO.NET Data Service with Caching and Web API

An ASP.NET Core Web API (.NET 8) demonstrating a reusable data access layer built with both **connected** (`SqlConnection`, `SqlCommand`, `SqlDataReader`, `SqlTransaction`) and **disconnected** (`SqlDataAdapter`, `DataSet`) ADO.NET models, paired with configurable in-memory caching (`IMemoryCache`).

## Features

- **Parameterized CRUD Operations:** `OrderRepository` uses `SqlConnection` and `SqlCommand` with typed `SqlParameter` instances to prevent SQL injection.
- **Disconnected Data Retrieval:** `GetOrdersSummaryDataSet()` loads `Orders` and `OrderItems` into an in-memory `DataSet` via `SqlDataAdapter` for read-heavy endpoints.
- **Atomic Multi-Table Transactions:** `CreateOrderWithItems()` wraps inserts across `Orders` and `OrderItems` inside a `SqlTransaction` with automatic commit and rollback.
- **RESTful JSON Endpoints:**
  - `GET /api/orders/summary` — Cached order summary built from disconnected `DataSet`
  - `GET /api/orders/{id}` — Cached single-order lookup
  - `POST /api/orders` — Transactional multi-table order creation
  - `PUT /api/orders/{id}` — Parameterized update with cache invalidation
  - `DELETE /api/orders/{id}` — Parameterized delete with cache invalidation
- **Configurable Caching:** Expiration duration configured via `CacheSettings:ExpirationSeconds` in `appsettings.json`.

## Setup Instructions

1. **Create the Database:**
   Execute `Database/setup.sql` in SQL Server Management Studio (SSMS) or `sqlcmd` against `(localdb)\mssqllocaldb` (or update `ConnectionStrings:DefaultConnection` in `appsettings.json`).

2. **Restore & Run:**
   ```bash
   dotnet restore
   dotnet run
   ```

3. **Test with Swagger UI:**
   Navigate to `https://localhost:7150/swagger` when running in Development mode.
