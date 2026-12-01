using System.Security.Claims;
using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nstech.Shared.Core.Security;
using Nstech.Modules.Orders.Application.Orders;
using Nstech.Modules.Orders.Application.Persistence;
using Nstech.Modules.Orders.Application.Security;
using Nstech.Modules.Orders.Domain.Orders;
using Nstech.Modules.Orders.Infrastructure.Persistence;
using Nstech.Shared.Infrastructure;

namespace Nstech.Modules.Orders;

public static class OrdersModule
{
    public static IServiceCollection AddOrdersModule(this IServiceCollection services)
    {
        services.AddScoped<CreateOrderHandler>();
        services.AddScoped<OrderStatusHandler>();
        services.AddScoped<GetOrderByIdHandler>();
        services.AddScoped<ListOrdersHandler>();
        services.AddScoped<IValidator<CreateOrderRequest>, CreateOrderValidator>();
        services.AddScoped<IValidator<ListOrdersQuery>, ListOrdersValidator>();

        services.AddPostgresContextWithSharedConnection<OrdersDbContext>();
        services.AddScoped<IOrderRepository, OrderRepository>();
        services.AddScoped<IOrderQueries, OrderQueries>();

        services.AddHttpContextAccessor();
        services.AddScoped(provider =>
        {
            var user = provider.GetRequiredService<IHttpContextAccessor>().HttpContext?.User;
            var hasCustomer = Guid.TryParse(user?.FindFirstValue(AuthClaimTypes.CustomerId), out var customerId);
            return new OrderAccessPolicy(hasCustomer ? customerId : null, user?.IsInRole(AuthRoles.Admin) == true);
        });
        services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter<OrderStatus>(allowIntegerValues: false)));

        return services;
    }

    public static void ConfigureOrdersModel(this ModelBuilder model) => OrderModel.Configure(model);

}
