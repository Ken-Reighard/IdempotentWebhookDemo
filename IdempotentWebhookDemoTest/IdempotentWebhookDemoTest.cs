using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace IdempotentWebhookDemoTest
{
    public class IdempotentWebhookDemoTest
    {
        [Fact]
        public async Task TestIdempotency()
        {
            using var factory = new WebApplicationFactory<Program>();
            using var client = factory.CreateClient();

            // Arrange
            var payload = new OrderEvent(42, "Paid", 99.50m);
            var badPayload = new OrderEvent(42, "Paid", 45m);
            const string idempotencyKey = "evt-101";

            HttpRequestMessage BuildRequest(OrderEvent orderEvent, string? idempotencyKey = null)
            {
                var request = new HttpRequestMessage(HttpMethod.Post, "/webhooks/orders")
                {
                    Content = JsonContent.Create(orderEvent)
                };
                if (!string.IsNullOrWhiteSpace(idempotencyKey))
                {
                    request.Headers.Add("Idempotency-Key", idempotencyKey);
                }
                return request;
            }

            HttpRequestMessage BuildGetRequest()
            {
                var request = new HttpRequestMessage(HttpMethod.Get, "/orders/42");
                return request;
            }

            // Act
            using var noIdemRequest = BuildRequest(payload);
            using var noIdemResponse = await client.SendAsync(noIdemRequest);

            using var firstRequest = BuildRequest(payload, idempotencyKey);
            using var firstResponse = await client.SendAsync(firstRequest);

            using var duplicateRequest = BuildRequest(payload, idempotencyKey);
            using var duplicateResponse = await client.SendAsync(duplicateRequest);

            using var badRequest = BuildRequest(badPayload, idempotencyKey);
            using var badResponse = await client.SendAsync(badRequest);

            using var getRequest = BuildGetRequest();
            using var getResponse = await client.SendAsync(getRequest);

            // Assert
            Assert.Equal(HttpStatusCode.BadRequest, noIdemResponse.StatusCode);
            Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
            Assert.Equal(HttpStatusCode.OK, duplicateResponse.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, badResponse.StatusCode);

            using var duplicateJson = await duplicateResponse.Content.ReadFromJsonAsync<JsonDocument>();
            Assert.NotNull(duplicateJson);
            Assert.Equal("duplicate_ignored", duplicateJson.RootElement.GetProperty("status").GetString());

            var saved = await getResponse.Content.ReadFromJsonAsync<OrderEvent>();
            Assert.Equal(payload, saved);
        }
    }
}
