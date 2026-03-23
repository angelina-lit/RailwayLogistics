using Microsoft.AspNetCore.Routing;

namespace Api.Endpoints;

internal interface IEndpoint
{
    void Map(IEndpointRouteBuilder app);
}
