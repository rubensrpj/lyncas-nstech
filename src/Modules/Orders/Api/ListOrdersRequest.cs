using Microsoft.AspNetCore.Mvc;

namespace Nstech.Modules.Orders.Api;

public sealed class ListOrdersRequest
{
    [FromQuery(Name = "customerId")]
    public Guid? CustomerId { get; init; }
    [FromQuery(Name = "status")]
    public string? Status { get; init; }
    [FromQuery(Name = "from")]
    public DateTimeOffset? From { get; init; }
    [FromQuery(Name = "to")]
    public DateTimeOffset? To { get; init; }
    [FromQuery(Name = "page")]
    public int? Page { get; init; }
    [FromQuery(Name = "pageSize")]
    public int? PageSize { get; init; }
}
