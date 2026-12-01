
using System.Reflection;
using ArchUnitNET.Fluent;
using ArchUnitNET.Loader;
using Nstech.Modules.Catalog;
using Nstech.Modules.Customers;
using Nstech.Modules.Identity;
using Nstech.Modules.Inventory;
using Nstech.Modules.Orders;
using Nstech.Modules.Orders.Domain.Orders;
using Shouldly;

namespace Nstech.Architecture.Tests;

public sealed class ModuleBoundariesTests
{
    private static readonly Assembly[] IndependentModules =
        [typeof(IdentityModule).Assembly, typeof(CatalogModule).Assembly, typeof(InventoryModule).Assembly, typeof(CustomersModule).Assembly];
    private static readonly Assembly[] Modules = [typeof(OrdersModule).Assembly, .. IndependentModules];

    private static readonly ArchUnitNET.Domain.Architecture Architecture =
        new ArchLoader().LoadAssemblies(Modules).Build();

    [Fact]
    public void IndependentModulesDoNotReferenceOtherModules()
    {
        var moduleNames = Modules.Select(module => module.GetName().Name).ToHashSet();
        foreach (var module in IndependentModules)
            module.GetReferencedAssemblies().ShouldNotContain(reference => moduleNames.Contains(reference.Name));
    }

    [Theory]
    [InlineData("Orders", true)]
    [InlineData("Identity", true)]
    [InlineData("Catalog", true)]
    [InlineData("Inventory", true)]
    [InlineData("Customers", true)]
    public void LayersKeepTheirDependencyDirection(string module, bool exposesHttp)
    {
        var prefix = $@"^Nstech[.]Modules[.]{module}[.]";
        CheckNoDependency(prefix + "Domain", prefix + "(Application|Infrastructure|Api)");
        CheckNoDependency(prefix + "Application", prefix + "(Infrastructure|Api)");
        CheckNoDependency(prefix + "(Domain|Application)", @"^(Microsoft[.]EntityFrameworkCore|Npgsql|Microsoft[.]AspNetCore)");
        if (exposesHttp)
        {
            CheckNoDependency(prefix + "Infrastructure", prefix + "Api");
            CheckNoDependency(prefix + "Api", prefix + "Infrastructure");
        }
    }

    [Fact]
    public void OrdersOnlyUsesPublicCatalogAndInventoryContracts()
    {
        var orders = @"^Nstech[.]Modules[.]Orders([.]|$)";
        CheckNoDependency(orders, @"^Nstech[.]Modules[.]Identity([.]|$)");
        CheckNoDependency(orders, @"^Nstech[.]Modules[.](Catalog|Inventory)[.](Domain|Infrastructure)");
        CheckNoDependency(orders + "Domain", @"^Nstech[.]Modules[.](Catalog|Inventory)([.]|$)");
    }

    [Fact]
    public void OrderApiDoesNotUseDomainEntities()
    {
        var entities = ArchRuleDefinition.Types().That().HaveFullName(typeof(Order).FullName!)
            .Or().HaveFullName(typeof(OrderItem).FullName!);
        var rule = ArchRuleDefinition.Types().That().ResideInNamespaceMatching(@"^Nstech[.]Modules[.]Orders[.]Api")
            .Should().NotDependOnAny(entities);
        rule.HasNoViolations(Architecture).ShouldBeTrue();
    }

    private static void CheckNoDependency(string source, string forbidden)
    {
        var targets = ArchRuleDefinition.Types().That().ResideInNamespaceMatching(forbidden);
        var rule = ArchRuleDefinition.Types().That().ResideInNamespaceMatching(source).Should().NotDependOnAny(targets);
        rule.HasNoViolations(Architecture).ShouldBeTrue();
    }
}
