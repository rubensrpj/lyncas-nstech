using Nstech.Host;
using Nstech.Modules.Catalog;
using Nstech.Modules.Customers;
using Nstech.Modules.Identity;
using Nstech.Modules.Inventory;
using Nstech.Modules.Orders;

var builder = WebApplication.CreateBuilder(args);
var services = builder.Services;
var connectionString = builder.Configuration.GetConnectionString("Main")
    ?? throw new InvalidOperationException("Configure ConnectionStrings:Main.");

services.AddSingleton(TimeProvider.System);
services.AddIdentityModule(builder.Configuration, builder.Environment);
services.AddCustomersModule();
services.AddCatalogModule();
services.AddInventoryModule();
services.AddOrdersModule();

services.AddCommercePersistence(connectionString);
services.AddHttpServices(builder.Configuration);
builder.AddHostTelemetry();

var app = builder.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseHostStatusCodePages();
app.UseRouting();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();

app.MapHostEndpoints();
await app.Services.ApplyDatabaseMigrationsAsync(app.Lifetime.ApplicationStopping);
await app.RunAsync();

public partial class Program;
