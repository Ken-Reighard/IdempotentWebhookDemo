# IdempotentWebhookDemo

A minimal ASP.NET Core (`.NET 10`) webhook receiver demonstrating idempotent event handling and payload-mismatch detection, backed by an in-memory xUnit integration test suite.

## Endpoints

- `POST /webhooks/orders` — Accepts an `OrderEvent` JSON body (`orderId`, `status`, `total`) with a required `Idempotency-Key` request header.
- `GET /orders/{orderId}` — Returns the stored `OrderEvent` for `orderId`, or `404 Not Found`.

## Response Behavior (`POST /webhooks/orders`)

| Condition | Status Code | Response Body |
| --- | --- | --- |
| Missing or blank `Idempotency-Key` header | `400 Bad Request` | `{ "error": "Missing Idempotency-Key header." }` |
| First delivery for a given `Idempotency-Key` | `201 Created` | `{ "status": "processed", "eventId": "..." }` |
| Duplicate `Idempotency-Key` with identical payload | `200 OK` | `{ "status": "duplicate_ignored", "eventId": "..." }` |
| Reused `Idempotency-Key` with modified payload | `409 Conflict` | `{ "status": "Idempotency-Key, different data", "eventId": "..." }` |

Payload equality relies on C# `record` value equality across `OrderId`, `Status`, and `Total` (`OrderEvent`), while leaving the recorded `TimeProvider` timestamp (`Dt`) out of the comparison.

## Run Locally

Start the API from the API project folder:

```bash
dotnet run --urls http://localhost:5080
```

Send a sample webhook event:

```bash
curl -i -X POST http://localhost:5080/webhooks/orders \
  -H "Content-Type: application/json" \
  -H "Idempotency-Key: evt-101" \
  -d '{"orderId": 42, "status": "Paid", "total": 99.50}'
```

Fetch the stored order:

```bash
curl -i http://localhost:5080/orders/42
```

## Run Tests

From the solution root:

```bash
dotnet test
```

The integration test in `IdempotentWebhookDemoTest` boots the app in memory via `WebApplicationFactory<Program>` and exercises the `400` -> `201` -> `200` -> `409` flow plus final stored state on `GET /orders/42`.

## Known Trade-Offs

- State lives in in-memory `ConcurrentDictionary` instances (`processedEvents` and `orders`), so data resets on restart and is not shared across multiple instances.
- Recorded idempotency keys do not expire or evict automatically yet (though `TimeProvider` is injected and stored as `Dt` to support TTL cleanup and deterministic testing).
- String comparison on `Status` uses default case-sensitive `record` equality (`"Paid"` != `"paid"`).
