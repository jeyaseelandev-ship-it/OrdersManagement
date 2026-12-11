
namespace Orders.Api.Models;

public class IdempotencyRecord
{
    public int Id { get; set; }

    public string Key { get; set; } = string.Empty;

    public string RequestHash { get; set; } = string.Empty;

    public int OrderId { get; set; }

    public Order? Order { get; set; }
}
