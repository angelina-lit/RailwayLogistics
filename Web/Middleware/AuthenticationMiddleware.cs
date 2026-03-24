namespace RailwayLogistics.Web.Middleware;

public class AuthenticationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<AuthenticationMiddleware> _logger;

    private static readonly string[] AllowedPaths = 
    {
        "/account/login",
        "/account/register",
        "/css/",
        "/js/",
        "/lib/",
        "/favicon.ico"
    };

    public AuthenticationMiddleware(RequestDelegate next, ILogger<AuthenticationMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value?.ToLowerInvariant() ?? "";

        // Разрешаем доступ к статическим ресурсам и страницам авторизации
        if (IsAllowedPath(path))
        {
            await _next(context);
            return;
        }

        // Проверяем наличие токена авторизации
        if (!context.Request.Cookies.ContainsKey("AccessToken"))
        {
            _logger.LogWarning("Unauthorized access attempt to {Path}", path);
            
            // Сохраняем URL для редиректа после входа
            var returnUrl = context.Request.Path + context.Request.QueryString;
            context.Response.Redirect($"/Account/Login?returnUrl={Uri.EscapeDataString(returnUrl)}");
            return;
        }

        await _next(context);
    }

    private static bool IsAllowedPath(string path)
    {
        return AllowedPaths.Any(allowed => path.StartsWith(allowed, StringComparison.OrdinalIgnoreCase));
    }
}

public static class AuthenticationMiddlewareExtensions
{
    public static IApplicationBuilder UseAuthenticationMiddleware(this IApplicationBuilder builder)
    {
        return builder.UseMiddleware<AuthenticationMiddleware>();
    }
}
