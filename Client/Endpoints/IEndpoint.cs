using Microsoft.AspNetCore.Routing;

namespace Client.Endpoints;

internal interface IEndpoint
{
    void Map(IEndpointRouteBuilder app);
}
