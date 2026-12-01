using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Nstech.Modules.Customers.Application;
using Nstech.Modules.Customers.Infrastructure;
using Nstech.Shared.Infrastructure;

namespace Nstech.Modules.Customers;

public static class CustomersModule
{
    public static void AddCustomersModule(this IServiceCollection services)
    {
        services.AddPostgresContextWithSharedConnection<CustomersDbContext>();
        services.AddScoped<ICustomerDirectory, PostgresCustomerDirectory>();
    }

    public static void ConfigureCustomersModel(this ModelBuilder model) => CustomersDbContext.ConfigureModel(model);
}
