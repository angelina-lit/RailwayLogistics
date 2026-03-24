using Grpc.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using RailwayLogistics.Auth;

namespace Api.Endpoints;

internal sealed class LoginEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/login", HandleAsync);
    }

    private static async Task<IResult> HandleAsync(
        LoginRequest request,
        RailwayLogistics.Auth.AuthService.AuthServiceClient grpcClient,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("Login");

        try
        {
            var response = await grpcClient.LoginAsync(request, cancellationToken: cancellationToken);

            if (!response.Success)
            {
                return Results.Json(new
                {
                    success = false,
                    message = response.Message
                }, statusCode: 401);
            }

            return Results.Ok(new
            {
                success = true,
                message = response.Message,
                accessToken = response.AccessToken,
                refreshToken = response.RefreshToken,
                userId = response.UserId,
                username = response.Username,
                role = response.Role
            });
        }
        catch (RpcException ex)
        {
            logger.LogError(ex, "gRPC error during login");
            return Results.Problem(
                statusCode: ex.StatusCode == StatusCode.NotFound ? 404 : 500,
                detail: ex.Status.Detail);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unexpected error during login");
            return Results.Problem(statusCode: 500, detail: "An unexpected error occurred.");
        }
    }
}
