using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Server.Infrastructure.Endpoints;

internal sealed class RootEndpoint : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/", () => Results.Text("Station gRPC server is running. Use a gRPC client to communicate."));
    }
}
