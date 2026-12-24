using System.Reflection;
using System.Runtime.CompilerServices;
using Fdw.Data.Abstractions.Mappers.PocoMappers;
using Fdw.Web.RestEndpoints.Query;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

namespace FdwReferenceQueryDeclarations.Tests;

/// <summary>
/// Every route that closes <c>QueryDomainEndpointBase&lt;TDomain&gt;</c> declares the fields a query may name. A declared field must be one the record's mapper
/// reaches, or the base refuses every query over the route at its first use (FDW-6273: <c>POST /data-views/query</c> was refused this way once the data
/// set leg of FDW-6208 took <c>Description</c> off the variation record), or declared filled, read off the record after the provider filled it. A query
/// asking for every declared field must then be answered with every field. Found by reflection over every reference assembly in the output, so a new route
/// is held to it without being named here.
/// </summary>
[Trait("Category", "Api")]
public sealed class QueryDeclarationsConformanceTests
{
    [Fact]
    [Trait("Priority", "P0")]
    public void EveryDeclaredFieldOfEveryDomainQueryRouteIsOneItsRecordsMapperReachesOrIsFilled()
    {
        var routes = DomainQueryRoutes();
        routes.Count.ShouldBeGreaterThanOrEqualTo(10, "the reference assemblies close QueryDomainEndpointBase at least ten times; fewer found means the search missed some");
        routes.Select(route => route.Type.Name).ShouldContain("QueryDataViewsEndpoint");

        var faults = new List<string>();
        foreach (var (type, record) in routes)
        {
            var mapper = PocoMapperCollection.ByName(record.Name);
            if (mapper == PocoMapperCollection.NotFound)
            {
                faults.Add($"{type.Name}: no mapper is registered for {record.Name}");
                continue;
            }

            // The base's own check, so the test and every query agree on what a valid declaration is.
            var declared = Declared(type);
            var checkedFields = QueryableFieldDeclarations.Check(type.Name, record.Name, declared, mapper, NullLogger.Instance);
            if (checkedFields.IsFailure)
            {
                faults.Add($"{type.Name}: {checkedFields.CurrentMessage}");
            }
        }

        faults.ShouldBeEmpty(string.Join(Environment.NewLine, faults));
    }

    [Fact]
    [Trait("Priority", "P0")]
    public void AQueryThatAsksForEveryDeclaredFieldOfARouteIsAnsweredWithEveryField()
    {
        var faults = new List<string>();
        foreach (var (type, record) in DomainQueryRoutes())
        {
            var mapper = PocoMapperCollection.ByName(record.Name);
            if (mapper == PocoMapperCollection.NotFound)
            {
                faults.Add($"{type.Name}: no mapper is registered for {record.Name}");
                continue;
            }

            // A row is read the way the route reads one, a column through the mapper and a filled field through its getter, off a record as the page holds it.
            var declared = Declared(type);
            try
            {
                var row = QueryableFieldDeclarations.Row(Activator.CreateInstance(record)!, mapper, declared);
                if (row.Count != declared.Count)
                {
                    faults.Add($"{type.Name}: a row of every declared field holds {row.Count} of {declared.Count}");
                }
            }
            catch (KeyNotFoundException missing)
            {
                faults.Add($"{type.Name}: {missing.Message}");
            }
        }

        faults.ShouldBeEmpty(string.Join(Environment.NewLine, faults));
    }

    // FDW-6208: a domain whose description moved to the descriptions table has no Description column left, so each of its query routes declares the field
    // filled; one that still declared it a column would be refused at its first query. A domain that moves later adds its route here in the same change.
    [Theory]
    [Trait("Priority", "P0")]
    [InlineData("QueryDataViewsEndpoint")]
    [InlineData("QueryCalculationEntitiesEndpoint")]
    [InlineData("QueryDataStoresEndpoint")]
    public void ARouteOverAMovedDomainDeclaresItsDescriptionFilled(string route)
    {
        var found = DomainQueryRoutes().Where(candidate => string.Equals(candidate.Type.Name, route, StringComparison.Ordinal)).ShouldHaveSingleItem();

        Declared(found.Type).Where(field => string.Equals(field.Name, "description", StringComparison.Ordinal)).ShouldHaveSingleItem()
            .IsFilled.ShouldBeTrue($"{route} declares description as a column, which its domain no longer has");
    }

    // Every concrete route in the reference assemblies of the output that closes QueryDomainEndpointBase<TDomain>, with its TDomain.
    private static List<(Type Type, Type Record)> DomainQueryRoutes()
    {
        var found = new List<(Type, Type)>();
        foreach (var path in Directory.GetFiles(AppContext.BaseDirectory, "FdwReference*.dll"))
        {
            foreach (var type in Assembly.LoadFrom(path).GetTypes().Where(type => type is { IsClass: true, IsAbstract: false }))
            {
                for (var current = type.BaseType; current is not null; current = current.BaseType)
                {
                    if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(QueryDomainEndpointBase<>))
                    {
                        found.Add((type, current.GetGenericArguments()[0]));
                        break;
                    }
                }
            }
        }

        return found;
    }

    // The route's own declaration, read without running its constructor: QueryableFields is a protected property that answers a static list.
    private static IReadOnlyList<QueryableField> Declared(Type route)
    {
        var property = route.GetProperty("QueryableFields", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
            ?? throw new InvalidOperationException($"{route.Name} has no QueryableFields property");
        return (IReadOnlyList<QueryableField>)property.GetValue(RuntimeHelpers.GetUninitializedObject(route))!;
    }
}
