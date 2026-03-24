using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using RailwayLogistics.Auth;

namespace Api.Endpoints;

internal sealed class RegisterEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/register", HandleAsync);
    }

    private static async Task<IResult> HandleAsync(
        RegisterRequest request,
        RailwayLogistics.Auth.AuthService.AuthServiceClient grpcClient,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("Register");

        try
        {
            var response = await grpcClient.RegisterAsync(request, cancellationToken: cancellationToken);

            if (!response.Success)
            {
                return Results.Json(new
                {
                    success = false,
                    message = response.Message
                }, statusCode: 400);
            }

            return Results.Ok(new
            {
                success = true,
                message = response.Message,
                userId = response.UserId
            });
        }
        catch (RpcException ex)
        {
            logger.LogError(ex, "gRPC error during registration");
            return Results.Problem(
                statusCode: ex.StatusCode == StatusCode.NotFound ? 404 : 500,
                detail: ex.Status.Detail);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error during registration");
            return Results.Problem(statusCode: 500, detail: "An unexpected error occurred.");
        }
    }
}
