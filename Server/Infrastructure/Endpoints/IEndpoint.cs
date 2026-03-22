using Microsoft.AspNetCore.Routing;

namespace Server.Infrastructure.Endpoints;

internal interface IEndpoint
{
    void MapEndpoint(IEndpointRouteBuilder app);
}
