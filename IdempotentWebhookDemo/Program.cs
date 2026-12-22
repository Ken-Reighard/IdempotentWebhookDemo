using System.Collections.Concurrent;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton(TimeProvider.System); 
var app = builder.Build();

var processedEvents = new ConcurrentDictionary<string, ProcessedEvent>();
var orders = new ConcurrentDictionary<int, OrderEvent>();

app.MapPost("/webhooks/orders", (
    HttpRequest request,
    OrderEvent payload,
    TimeProvider clock) =>
{
    var eventId = request.Headers["Idempotency-Key"].ToString();
    if (string.IsNullOrWhiteSpace(eventId))
        return Results.BadRequest(new { error = "Missing Idempotency-Key header." });

    ProcessedEvent pe = new ProcessedEvent(payload, clock.GetUtcNow());
    if (!processedEvents.TryAdd(eventId, pe))
    {
        var existing = processedEvents[eventId];

        if (existing.Payload != payload)
        {
            return Results.Conflict(new { status = "Idempotency-Key, different data", eventId });
        }
        else
        {
            return Results.Ok(new { status = "duplicate_ignored", eventId });
        }
    }

    orders[payload.OrderId] = payload;
    return Results.Created($"/orders/{payload.OrderId}", new { status = "processed", eventId });
});

app.MapGet("/orders/{orderId:int}", (int orderId) =>
    orders.TryGetValue(orderId, out var order)
        ? Results.Ok(order)
        : Results.NotFound());


app.Run();

public record OrderEvent(int OrderId, string Status, decimal Total);
public record ProcessedEvent(OrderEvent Payload, DateTimeOffset Dt);
public partial class Program;