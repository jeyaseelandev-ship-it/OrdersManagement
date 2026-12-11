
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Orders.Api.Data;
using Orders.Api.Models;
using Orders.Tests.Infrastructure;
using Xunit;

namespace Orders.Tests.IntegrationTests;

public class OrdersConcurrencyTests
{
    // TEST 1:
    // Ten simultaneous requests using the same idempotency key.
    [Fact]
    public async Task SameIdempotencyKey_ParallelRequests_CreateOnlyOneOrder()
    {
        using var factory = new OrdersApiFactory();
        using var client = factory.CreateClient();

        int initialStock;

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<AppDbContext>();

            initialStock = await db.Products
                .Where(p => p.Id == 1)
                .Select(p => p.Stock)
                .FirstAsync();
        }

        var tasks = Enumerable.Range(1, 10)
            .Select(_ => CreateOrderAsync(
                client,
                "parallel-same-key",
                1,
                2));

        var responses = await Task.WhenAll(tasks);

        try
        {
            Assert.All(responses, response =>
                Assert.True(response.IsSuccessStatusCode));

            Assert.Equal(
                1,
                responses.Count(r =>
                    r.StatusCode == HttpStatusCode.Created));

            Assert.Equal(
                9,
                responses.Count(r =>
                    r.StatusCode == HttpStatusCode.OK));

            var orderIds = new List<int>();

            foreach (var response in responses)
            {
                var result = await response.Content
                    .ReadFromJsonAsync<OrderResponseForTest>();

                Assert.NotNull(result);
                orderIds.Add(result.Id);
            }

            Assert.Single(orderIds.Distinct());

            using var scope = factory.Services.CreateScope();

            var db = scope.ServiceProvider
                .GetRequiredService<AppDbContext>();

            Assert.Equal(1, await db.Orders.CountAsync());

            Assert.Equal(
                1,
                await db.IdempotencyRecords.CountAsync());

            var remainingStock = await db.Products
                .Where(p => p.Id == 1)
                .Select(p => p.Stock)
                .FirstAsync();

            Assert.Equal(initialStock - 2, remainingStock);
        }
        finally
        {
            foreach (var response in responses)
                response.Dispose();
        }
    }

    // TEST 2:
    // Ten customers compete for the last stock unit.
    [Fact]
    public async Task LastStockUnit_ParallelRequests_OnlyOneOrderSucceeds()
    {
        using var factory = new OrdersApiFactory();
        using var client = factory.CreateClient();

        int productId;

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<AppDbContext>();

            var product = new Product
            {
                Name = "Concurrency Test Product",
                Price = 100,
                Stock = 1
            };

            db.Products.Add(product);
            await db.SaveChangesAsync();

            productId = product.Id;
        }

        var tasks = Enumerable.Range(1, 10)
            .Select(i => CreateOrderAsync(
                client,
                $"stock-test-{i}",
                productId,
                1));

        var responses = await Task.WhenAll(tasks);

        try
        {
            Assert.Equal(
                1,
                responses.Count(r =>
                    r.StatusCode == HttpStatusCode.Created));

            Assert.Equal(
                9,
                responses.Count(r =>
                    r.StatusCode == HttpStatusCode.Conflict));

            using var scope = factory.Services.CreateScope();

            var db = scope.ServiceProvider
                .GetRequiredService<AppDbContext>();

            var remainingStock = await db.Products
                .Where(p => p.Id == productId)
                .Select(p => p.Stock)
                .SingleAsync();

            Assert.Equal(0, remainingStock);

            var successfulOrders = await db.Orders
                .CountAsync(o => o.Items.Any(
                    i => i.ProductId == productId));

            Assert.Equal(1, successfulOrders);
        }
        finally
        {
            foreach (var response in responses)
                response.Dispose();
        }
    }

    private static async Task<HttpResponseMessage> CreateOrderAsync(
        HttpClient client,
        string idempotencyKey,
        int productId,
        int quantity)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "/orders");

        request.Headers.Add(
            "Idempotency-Key",
            idempotencyKey);

        request.Content = JsonContent.Create(new
        {
            customerName = "Concurrency Test Customer",
            items = new[]
            {
                new
                {
                    productId,
                    quantity
                }
            }
        });

        return await client.SendAsync(request);
    }

    private record OrderResponseForTest(int Id);
}
