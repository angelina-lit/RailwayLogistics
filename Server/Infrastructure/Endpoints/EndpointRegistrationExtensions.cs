using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Server.Infrastructure.Endpoints;

internal static class EndpointRegistrationExtensions
{
    public static WebApplication MapEndpoints(this WebApplication app, params Assembly[] assemblies)
    {
        var assembliesToScan = assemblies.Length > 0 ? assemblies : new[] { Assembly.GetExecutingAssembly() };

        MapEndpoints((IEndpointRouteBuilder)app, assembliesToScan);
        return app;
    }

    public static IEndpointRouteBuilder MapEndpoints(this IEndpointRouteBuilder app, IEnumerable<Assembly> assemblies)
    {
        var serviceProvider = app.ServiceProvider ?? throw new InvalidOperationException("Endpoint route builder must provide a service provider.");

        foreach (var endpoint in GetEndpoints(serviceProvider, assemblies))
        {
            endpoint.MapEndpoint(app);
        }

        return app;
    }

    private static IEnumerable<IEndpoint> GetEndpoints(IServiceProvider serviceProvider, IEnumerable<Assembly> assemblies)
    {
        return assemblies
            .SelectMany(assembly => assembly.DefinedTypes)
            .Where(type => !type.IsAbstract && typeof(IEndpoint).IsAssignableFrom(type))
            .Select(type => (IEndpoint)ActivatorUtilities.CreateInstance(serviceProvider, type.AsType()));
    }
}
