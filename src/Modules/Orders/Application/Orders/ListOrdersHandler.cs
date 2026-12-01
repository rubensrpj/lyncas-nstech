using Nstech.Shared.Application;
using FluentValidation;
using Nstech.Modules.Orders.Application.Persistence;
using Nstech.Modules.Orders.Application.Security;
using Nstech.Shared.Core.Results;
using Nstech.Modules.Orders.Domain.Orders;

namespace Nstech.Modules.Orders.Application.Orders;

public sealed record ListOrdersQuery(
    Guid? CustomerId, OrderStatus? Status, DateTimeOffset? From, DateTimeOffset? To, int Page, int PageSize);

public sealed class ListOrdersValidator : AbstractValidator<ListOrdersQuery>
{
    public ListOrdersValidator()
    {
        RuleFor(query => query.CustomerId).Must(id => id != Guid.Empty).OverridePropertyName("customerId");
        RuleFor(query => query.Status).IsInEnum().OverridePropertyName("status");
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1).OverridePropertyName("page");
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100).OverridePropertyName("pageSize");
        RuleFor(query => query.From).Must((query, from) => from is null || query.To is null || from <= query.To)
            .WithMessage("O início do intervalo deve ser anterior ou igual ao fim.").OverridePropertyName("from");
    }
}

public sealed class ListOrdersHandler(IOrderQueries orders, OrderAccessPolicy access, IValidator<ListOrdersQuery> validator)
{
    public async Task<Result<OrdersPageResponse>> HandleAsync(
        ListOrdersQuery request, CancellationToken cancellationToken)
    {
        var validation = await validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return Result<OrdersPageResponse>.Failure(ValidationError.From(validation));

        var filter = access.GetCustomerFilter(request.CustomerId);
        if (!filter.IsSuccess)
            return Result<OrdersPageResponse>.Failure(filter.Error!);

        var data = await orders.ListAsync(request, filter.Value, cancellationToken);
        return Result<OrdersPageResponse>.Success(data);
    }
}
