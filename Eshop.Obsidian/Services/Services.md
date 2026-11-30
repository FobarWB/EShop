---
type: index
verified: 2026-11-26
---

# Services

[Home](../Home.md)

Each bounded context has its own PostgreSQL database, owner role and schema of the same name, with its own DbContext
(#77, #78), and an application role `<name>_app` the services connect as (#86): `catalog` (ProductApi and CategoryApi),
`cart`, `ordering`, `customer`, `notification`; no role may connect to another's database ([DatabasePerService](../Decisions/DatabasePerService.md)).
Ports and database setup are in [AGENTS.md](../../AGENTS.md).

- [ProductApi](ProductApi.md): products CRUD; owns the stock (reservation, #76).
- [CategoryApi](CategoryApi.md): categories CRUD.
- [ShoppingCart](ShoppingCart.md): carts and cart items per user.
- [OrderApi](OrderApi.md): checkout (lines from the client, priced from its product replica) and the user's orders;
  confirms them on the stock answer.
- [CustomerApi](CustomerApi.md): the signed-in user's phone and saved shipping addresses; the accounts of guest orders.
- [NotificationService](NotificationService.md): worker that emails the buyer on the order events from RabbitMQ.
- [ClientApp](ClientApp.md): Angular SPA that calls the five APIs.

## Messaging

OrderApi publishes `order.placed`, `order.confirmed`, `order.rejected`, `order.cancelled` and `order.guest-placed`,
CustomerApi `customer.guest-account-ready`, ProductApi `product.changed`, `product.deleted` (#75), `stock.reserved` and
`stock.rejected` (#76), each through the transactional outbox of its database (one publisher per database, #85) to the topic exchange
`eshop.events`.
Five consuming services, each queue with its own inbox key, delayed retries and dead letter queue: NotificationService
(order emails), CustomerApi (guest accounts in Keycloak), OrderApi (attaching guest orders, see
[GuestCheckout](../Decisions/GuestCheckout.md); its product replica; the stock answers), ShoppingCart (its product
replica; confirmed orders leave the cart) and ProductApi (the stock reservation). The checkout is a saga over these
events, see [DatabasePerService](../Decisions/DatabasePerService.md). The mechanics are shared: `MessageConsumer` + one
`IMessageHandler` per service in `EShop.Messaging`; contracts in `EShop.OrderApi.Contracts`, `EShop.CustomerApi.Contracts`
and `EShop.ProductApi.Contracts`. See
[TransactionalOutbox](../Decisions/TransactionalOutbox.md), [DelayedRetryWithTtlQueues](../Decisions/DelayedRetryWithTtlQueues.md)
and [RabbitMq](../Learning/RabbitMq.md).

## Common to all APIs

- CORS: one named policy, origins from `Cors:AllowedOrigins` in `appsettings.json` (`http://localhost:4200`);
  an empty or missing list allows no cross-origin requests. In containers: `Cors__AllowedOrigins__0=<origin>`.
- Logging: HttpLogging writes request and response metadata only (method, path, status, headers with
  non-allowlisted ones redacted, duration), never bodies: bodies will carry passwords and tokens (#40).
  It is enabled by the log level in `appsettings.Development.json`.
- Health: `GET /health` checks the database connection (200 Healthy, 503 Unhealthy); not logged by HttpLogging.
- Contracts (#33): request and response DTOs in `Dtos/` of each API, never EF entities; mappings are extension methods
  (`ToResponse()` on `IQueryable<T>`, translated to SQL; `ApplyTo()` onto a tracked entity). JSON only: the XML
  formatters are removed (they could not serialize the entities and do not fit positional records).
- Errors: `AddEShopProblemDetails()` + `app.UseExceptionHandler()` (first in the pipeline) from `EShop.ServiceDefaults`.
  Every error is `application/problem+json`; an unhandled exception is 500 without a stack trace.
  `ForeignKeyViolationHandler` maps PostgreSQL `23503` and `23001` to 409 (see [PostgreSql](../Learning/PostgreSql.md)):
  CategoryApi checks the products of a category before a `DELETE`, the constraint catches a concurrent request between
  check and write. ProductApi no longer checks (#75): carts and orders reference products without a foreign key.
  `ConcurrencyConflictHandler` maps `DbUpdateConcurrencyException` to 409: a row changed between reading and writing
  (products carry `xmin`, see [OptimisticConcurrencyWithXmin](../Decisions/OptimisticConcurrencyWithXmin.md)).
- Lists: `[FromQuery] PageRequest paging` (`page` ≥ 1, `pageSize` 1–100, default 20) and `PagedResponse<T>`
  from `EShop.ServiceDefaults`; see [PagedListResponses](../Decisions/PagedListResponses.md).
- Every action takes a `CancellationToken` (bound to `HttpContext.RequestAborted`) and passes it to the repository and
  EF Core, so an aborted request cancels its query. Repository parameters are required, so a forgotten token does not compile.
- Containers: `src/EShop.<Service>/Dockerfile`, services of the compose profile `app` with `ASPNETCORE_ENVIRONMENT=Development`.
  Inside the network the APIs listen on HTTP 8080 and are reachable from the host only through nginx
  (http://localhost:8080/api/...); see [RelativeApiUrlsBehindProxy](../Decisions/RelativeApiUrlsBehindProxy.md).
  No `UseHttpsRedirection()`: HTTPS ends at the entry point. nginx passes the original `Host` header
  (`proxy_set_header Host $http_host`), so `Location` headers point to http://localhost:8080, not to the container name.

The archived `Northwind.Mvc` lives in `archive/` and is not documented here.
