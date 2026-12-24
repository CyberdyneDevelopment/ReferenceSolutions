using System.Reflection;
using FastEndpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using FdwReference.Tests;

namespace FdwReferenceAuth.Endpoints.Tests;

/// <summary>
/// The base of a test class that makes an endpoint with <c>Factory.Create</c>, which resolves its services through the service provider the last <c>UseFastEndpoints</c> in the process kept in a
/// static. A test class that builds a host of its own and disposes it (the sign-in and redirect route tests) leaves that static on a disposed provider, and every <c>Factory.Create</c> that runs
/// after it fails with an <see cref="ObjectDisposedException"/>. So the class that makes endpoints this way makes the static valid for itself, in its own provider, which it disposes when the
/// test ends: no test depends on which class ran before it. FastEndpoints is configured the way FDW states it, without auto discovery and with the endpoint types declared (a host that declares
/// none is refused with "unable to find any endpoint declarations"), so each class says the endpoint types it builds.
/// </summary>
/// <remarks>
/// <c>UseFastEndpoints</c> makes each declared endpoint once, to read its definition, and resolves its constructor services from this provider; without them it throws "Unable to resolve service
/// for type" before any test runs. So the harness gives every constructor parameter of every declared endpoint a strict double (an interface or an abstract type: any call on it fails the test),
/// unless the host builder or the class already provides it. A route test that asserts a definition needs nothing more; a test that calls the endpoint hands <c>Factory.Create</c> its own
/// doubles. A parameter the harness cannot double stops the constructor with a message that says which endpoint takes which type, and the class states it in the services constructor.
/// </remarks>
public abstract class FastEndpointsUnitTests : IDisposable
{
    private readonly WebApplication _root;

    /// <summary>Initializes a new instance of the <see cref="FastEndpointsUnitTests"/> class, giving each declared endpoint strict doubles of the services it takes.</summary>
    /// <param name="endpointTypes">The endpoint types the test class makes with <c>Factory.Create</c>; at least one.</param>
    protected FastEndpointsUnitTests(params Type[] endpointTypes)
        : this(_ => { }, endpointTypes)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="FastEndpointsUnitTests"/> class, with the services the class states first and strict doubles for what it leaves out.</summary>
    /// <param name="services">States the services the endpoints take that the class wants real or loose; a type stated here gets no strict double.</param>
    /// <param name="endpointTypes">The endpoint types the test class makes with <c>Factory.Create</c>; at least one.</param>
    protected FastEndpointsUnitTests(Action<IServiceCollection> services, params Type[] endpointTypes)
    {
        ArgumentOutOfRangeException.ThrowIfZero(endpointTypes.Length);
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        services(builder.Services);
        foreach (var endpointType in endpointTypes)
        {
            DoubleWhatItTakes(builder.Services, endpointType);
        }

        builder.Services.AddFastEndpoints(options =>
        {
            options.Assemblies = [.. endpointTypes.Select(type => type.Assembly).Distinct()];
            options.DisableAutoDiscovery = true;
            options.Filter = type => endpointTypes.Contains(type);
        });
        _root = builder.Build();
        try
        {
            FastEndpointsTestHost.Serve(_root, routePrefix: null, configurator: null);
        }
        catch
        {
            ((IDisposable)_root).Dispose();
            throw;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Dispose(disposing: true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Releases the provider this test made.</summary>
    /// <param name="disposing">Whether the call is from <see cref="Dispose()"/>.</param>
    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            ((IDisposable)_root).Dispose();
        }
    }

    // The constructor ActivatorUtilities picks is the one with the most parameters; each of its parameter types the provider does not already answer gets a strict double.
    private static void DoubleWhatItTakes(IServiceCollection services, Type endpointType)
    {
        var constructor = endpointType.GetConstructors(BindingFlags.Public | BindingFlags.Instance).MaxBy(candidate => candidate.GetParameters().Length);
        if (constructor is null)
        {
            throw new InvalidOperationException($"{endpointType.Name} has no public constructor, so the route test harness cannot make it.");
        }

        foreach (var parameter in constructor.GetParameters())
        {
            var taken = parameter.ParameterType;
            if (taken == typeof(IServiceProvider) || Answered(services, taken))
            {
                continue;
            }

            if (!taken.IsInterface && !(taken.IsAbstract && !taken.IsSealed))
            {
                throw new InvalidOperationException(
                    $"{endpointType.Name} takes {taken.FullName} ('{parameter.Name}'), which is not an interface or an abstract type, so the route test harness cannot give it a strict double: state it in the services constructor of the test class.");
            }

            services.AddSingleton(taken, ((Mock)Activator.CreateInstance(typeof(Mock<>).MakeGenericType(taken), MockBehavior.Strict)!).Object);
        }
    }

    private static bool Answered(IServiceCollection services, Type taken)
        => services.Any(descriptor => descriptor.ServiceType == taken)
            || (taken.IsGenericType && services.Any(descriptor => descriptor.ServiceType == taken.GetGenericTypeDefinition()));
}
