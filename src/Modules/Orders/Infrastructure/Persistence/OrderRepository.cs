using Microsoft.EntityFrameworkCore;
using Npgsql;
using Nstech.Shared.Core.Results;
using Nstech.Modules.Orders.Application.Persistence;
using Nstech.Modules.Orders.Domain.Orders;
using Nstech.Shared.Infrastructure;

namespace Nstech.Modules.Orders.Infrastructure.Persistence;

internal sealed class OrderRepository(OrdersDbContext db) : IOrderRepository
{
    public Task<Order?> FindForUpdateAsync(Guid id, CancellationToken cancellationToken) =>
        FindAsync(db.Set<Order>().AsTracking(), id, cancellationToken);

    public Task<Order?> ReadCurrentAsync(Guid id, CancellationToken cancellationToken) =>
        FindAsync(db.Set<Order>().AsNoTracking(), id, cancellationToken);

    private static Task<Order?> FindAsync(IQueryable<Order> source, Guid id, CancellationToken cancellationToken) =>
        source.Include(order => order.Items).SingleOrDefaultAsync(order => order.Id == id, cancellationToken);

    public async Task<Error?> AddAsync(Order order, CancellationToken cancellationToken)
    {
        db.Add(order);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return null;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation, ConstraintName: "fk_orders_customers_customer_id" })
        {
            return new Error("customer.not_found", "Cliente não encontrado.", ErrorType.BusinessRule);
        }
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken) => db.SaveChangesWithConcurrencyCheckAsync(cancellationToken);
}
