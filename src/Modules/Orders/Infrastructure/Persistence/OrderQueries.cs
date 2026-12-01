using Microsoft.EntityFrameworkCore;
using Nstech.Modules.Orders.Application.Persistence;
using Nstech.Modules.Orders.Application.Orders;
using Nstech.Modules.Orders.Domain.Orders;

namespace Nstech.Modules.Orders.Infrastructure.Persistence;

internal sealed class OrderQueries(OrdersDbContext db) : IOrderQueries
{
    public async Task<OrderResponse?> FindAsync(Guid id, Guid? customerFilter, CancellationToken cancellationToken)
    {
        var order = await ForCustomer(customerFilter).Include(order => order.Items)
            .SingleOrDefaultAsync(order => order.Id == id, cancellationToken);
        return order is null ? null : OrderResponse.FromOrder(order);
    }

    public async Task<OrdersPageResponse> ListAsync(
        ListOrdersQuery query, Guid? customerFilter, CancellationToken cancellationToken)
    {
        var source = ForCustomer(customerFilter);
        if (query.Status is { } status)
            source = source.Where(order => order.Status == status);

        if (query.From is { } from)
        {
            var utcFrom = from.ToUniversalTime();
            source = source.Where(order => order.CreatedAt >= utcFrom);
        }

        if (query.To is { } to)
        {
            var utcTo = to.ToUniversalTime();
            source = source.Where(order => order.CreatedAt <= utcTo);
        }

        var total = await source.CountAsync(cancellationToken);
        var pages = total == 0 ? 0 : (total - 1) / query.PageSize + 1;
        IReadOnlyList<OrderSummaryResponse> items = query.Page > pages
            ? []
            : await source.OrderByDescending(order => order.CreatedAt).ThenByDescending(order => order.Id)
                .Skip((query.Page - 1) * query.PageSize).Take(query.PageSize)
                .Select(order => new OrderSummaryResponse(order.Id, order.CustomerId, order.Status,
                    order.Currency.Code, order.Total, order.CreatedAt, order.Items.Count))
                .ToListAsync(cancellationToken);

        return new OrdersPageResponse(items, query.Page, query.PageSize, total, pages);
    }

    private IQueryable<Order> ForCustomer(Guid? customerFilter)
    {
        var source = db.Set<Order>().AsNoTracking();
        return customerFilter is { } id ? source.Where(order => order.CustomerId == id) : source;
    }
}
