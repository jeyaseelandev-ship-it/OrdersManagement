
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Orders.Api.Data;
using Orders.Api.Models;

namespace Orders.Api.Controllers;

[ApiController]
[Route("orders")]
public class OrdersController : ControllerBase
{
    private readonly AppDbContext _db;

    // Serializes order creation within this API process.
    private static readonly SemaphoreSlim CreateLock = new(1, 1);

    public OrdersController(AppDbContext db)
    {
        _db = db;
    }

    // POST /orders
    [HttpPost]
    public async Task<IActionResult> CreateOrder(
        [FromBody] CreateOrderRequest request,
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            return BadRequest("Idempotency-Key header is required.");

        if (idempotencyKey.Length > 200)
            return BadRequest("Idempotency-Key is too long.");

        if (string.IsNullOrWhiteSpace(request.CustomerName) ||
            request.Items == null || request.Items.Count == 0 ||
            request.Items.Any(i => i.ProductId <= 0 || i.Quantity <= 0))
        {
            return BadRequest("Provide a customer name and valid order items.");
        }

        var requestHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(
                JsonSerializer.Serialize(request))));

        await CreateLock.WaitAsync();

        try
        {
            // Return the original order for a repeated key.
            var existing = await _db.IdempotencyRecords
                .Include(x => x.Order)
                .ThenInclude(o => o!.Items)
                .FirstOrDefaultAsync(x => x.Key == idempotencyKey);

            if (existing != null)
            {
                if (existing.RequestHash != requestHash)
                    return Conflict("This Idempotency-Key was already used with a different request.");

                return Ok(ToResponse(existing.Order!));
            }

            await using var transaction =
                await _db.Database.BeginTransactionAsync();

            // Combine duplicate product IDs before checking stock.
            var requestedItems = request.Items
                .GroupBy(i => i.ProductId)
                .Select(g => new
                {
                    ProductId = g.Key,
                    Quantity = g.Sum(x => x.Quantity)
                })
                .ToList();

            var order = new Order
            {
                CustomerName = request.CustomerName,
                CreatedAt = DateTime.UtcNow,
                Items = new List<OrderItem>()
            };

            decimal total = 0;

            foreach (var item in requestedItems)
            {
                // Atomic stock decrement: stock cannot become negative.
                var updated = await _db.Products
                    .Where(p => p.Id == item.ProductId &&
                                p.Stock >= item.Quantity)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(p => p.Stock,
                            p => p.Stock - item.Quantity));

                if (updated == 0)
                {
                    await transaction.RollbackAsync();
                    return Conflict(
                        $"Product {item.ProductId} does not exist or has insufficient stock.");
                }

                var product = await _db.Products
                    .AsNoTracking()
                    .FirstAsync(p => p.Id == item.ProductId);

                total += product.Price * item.Quantity;

                order.Items.Add(new OrderItem
                {
                    ProductId = product.Id,
                    Quantity = item.Quantity,
                    UnitPrice = product.Price
                });
            }

            order.Total = total;

            _db.Orders.Add(order);
            await _db.SaveChangesAsync();

            _db.IdempotencyRecords.Add(new IdempotencyRecord
            {
                Key = idempotencyKey,
                RequestHash = requestHash,
                OrderId = order.Id
            });

            await _db.SaveChangesAsync();
            await transaction.CommitAsync();

            return CreatedAtAction(
                nameof(GetOrderById),
                new { id = order.Id },
                ToResponse(order));
        }
        catch
        {
            throw;
        }
        finally
        {
            CreateLock.Release();
        }
    }

    // GET /orders/{id}
    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetOrderById(int id)
    {
        var order = await _db.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == id);

        if (order == null)
            return NotFound();

        return Ok(ToResponse(order));
    }

    // GET /orders?page=1&pageSize=10
    [HttpGet]
    public async Task<IActionResult> GetOrders(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10)
    {
        if (page < 1 || pageSize < 1 || pageSize > 100)
            return BadRequest("Invalid page or pageSize.");

        var query = _db.Orders.AsNoTracking();

        var totalCount = await query.CountAsync();

        var orders = await query
            .Include(o => o.Items)
            .OrderByDescending(o => o.CreatedAt)
            .ThenByDescending(o => o.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return Ok(new
        {
            page,
            pageSize,
            totalCount,
            totalPages = (int)Math.Ceiling(
                totalCount / (double)pageSize),
            items = orders.Select(ToResponse)
        });
    }

    private static OrderResponse ToResponse(Order order)
    {
        return new OrderResponse(
            order.Id,
            order.CustomerName,
            order.Total,
            order.CreatedAt,
            order.Items.Select(i => new OrderItemResponse(
                i.ProductId,
                i.Quantity,
                i.UnitPrice)).ToList());
    }
}

public class CreateOrderRequest
{
    public string CustomerName { get; set; } = "";
    public List<CreateOrderItemRequest> Items { get; set; } = new();
}

public class CreateOrderItemRequest
{
    public int ProductId { get; set; }
    public int Quantity { get; set; }
}

public record OrderResponse(
    int Id,
    string CustomerName,
    decimal Total,
    DateTime CreatedAt,
    List<OrderItemResponse> Items);

public record OrderItemResponse(
    int ProductId,
    int Quantity,
    decimal UnitPrice);
