using System.Reflection;
using FluentAssertions;
using NetArchTest.Rules;

namespace CustomerService.UnitTests.Architecture;

/// <summary>Enforces the Clean Architecture dependency rule: dependencies only point inwards.</summary>
public class LayerDependencyTests
{
    private const string DomainNs = "CustomerService.Domain";
    private const string ApplicationNs = "CustomerService.Application";
    private const string InfrastructureNs = "CustomerService.Infrastructure";
    private const string ApiNs = "CustomerService.Api";

    private static readonly Assembly DomainAssembly = typeof(CustomerService.Domain.Common.IDomainEvent).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(CustomerService.Application.DependencyInjection).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(CustomerService.Infrastructure.DependencyInjection).Assembly;

    [Fact]
    public void Domain_does_not_depend_on_other_layers_or_frameworks()
    {
        var result = Types.InAssembly(DomainAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(ApplicationNs, InfrastructureNs, ApiNs, "MediatR", "FluentValidation", "Microsoft.EntityFrameworkCore")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(Failing(result));
    }

    [Fact]
    public void Application_does_not_depend_on_infrastructure_or_api()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(InfrastructureNs, ApiNs, "Microsoft.EntityFrameworkCore", "Npgsql", "HotChocolate")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(Failing(result));
    }

    [Fact]
    public void Infrastructure_does_not_depend_on_api()
    {
        var result = Types.InAssembly(InfrastructureAssembly)
            .ShouldNot()
            .HaveDependencyOn(ApiNs)
            .GetResult();

        result.IsSuccessful.Should().BeTrue(Failing(result));
    }

    [Fact]
    public void Handlers_are_sealed_and_live_in_application_features()
    {
        var result = Types.InAssembly(ApplicationAssembly)
            .That()
            .HaveNameEndingWith("Handler")
            .Should()
            .BeSealed()
            .And()
            .ResideInNamespaceStartingWith($"{ApplicationNs}.Features")
            .GetResult();

        result.IsSuccessful.Should().BeTrue(Failing(result));
    }

    [Fact]
    public void Entities_expose_no_public_setters()
    {
        // State changes go through methods that enforce invariants, never through property setters.
        var entities = DomainAssembly.GetTypes().Where(IsEntity).ToList();

        entities.Should().Contain([
            typeof(CustomerService.Domain.Customers.Customer),
            typeof(CustomerService.Domain.Customers.CustomerAddress),
            typeof(CustomerService.Domain.Customers.CustomerContact),
            typeof(CustomerService.Domain.Customers.CustomerIdentification),
        ]);
        entities
            .SelectMany(t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(p => p.SetMethod?.IsPublic == true)
            .Select(p => $"{p.DeclaringType!.Name}.{p.Name}")
            .Should().BeEmpty();
    }

    private static bool IsEntity(Type type)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(CustomerService.Domain.Common.Entity<>))
            {
                return true;
            }
        }

        return false;
    }

    private static string Failing(TestResult result) =>
        "violating types: " + string.Join(", ", result.FailingTypeNames ?? []);
}
