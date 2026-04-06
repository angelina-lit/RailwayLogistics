using Microsoft.AspNetCore.Mvc;
using Web.Models;
using Web.Services;

namespace Web.Controllers;

public class AccountController : Controller
{
    private readonly IAuthApiClient _authClient;
    private readonly ILogger<AccountController> _logger;

    public AccountController(IAuthApiClient authClient, ILogger<AccountController> logger)
    {
        _authClient = authClient;
        _logger = logger;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null, CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _authClient.LoginAsync(model.Username, model.Password, cancellationToken);

        if (!result.Success)
        {
            ModelState.AddModelError("", result.Message ?? "Ошибка авторизации");
            return View(model);
        }

        // Сохраняем токены в cookies
        Response.Cookies.Append("AccessToken", result.AccessToken ?? "", new CookieOptions
        {
            HttpOnly = true,
            Secure = false,
            SameSite = SameSiteMode.Lax,
            Expires = DateTimeOffset.UtcNow.AddHours(1)
        });

        Response.Cookies.Append("RefreshToken", result.RefreshToken ?? "", new CookieOptions
        {
            HttpOnly = true,
            Secure = false,
            SameSite = SameSiteMode.Lax,
            Expires = DateTimeOffset.UtcNow.AddDays(7)
        });

        Response.Cookies.Append("Username", result.Username ?? "", new CookieOptions
        {
            Secure = false,
            SameSite = SameSiteMode.Lax,
            Expires = DateTimeOffset.UtcNow.AddDays(7)
        });

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction("Index", "Trains");
    }

    // Регистрация временно отключена
    // [HttpGet]
    // public IActionResult Register()
    // {
    //     return View();
    // }

    // [HttpPost]
    // public async Task<IActionResult> Register(RegisterViewModel model, CancellationToken cancellationToken)
    // {
    //     if (!ModelState.IsValid)
    //     {
    //         return View(model);
    //     }

    //     if (model.Password != model.ConfirmPassword)
    //     {
    //         ModelState.AddModelError("ConfirmPassword", "Пароли не совпадают");
    //         return View(model);
    //     }

    //     var result = await _authClient.RegisterAsync(
    //         model.Username,
    //         model.Password,
    //         model.Email,
    //         model.FullName,
    //         cancellationToken);

    //     if (!result.Success)
    //     {
    //         ModelState.AddModelError("", result.Message ?? "Ошибка регистрации");
    //         return View(model);
    //     }

    //     TempData["SuccessMessage"] = "Регистрация успешна! Теперь вы можете войти.";
    //     return RedirectToAction("Login");
    // }

    [HttpPost]
    public IActionResult Logout()
    {
        Response.Cookies.Delete("AccessToken");
        Response.Cookies.Delete("RefreshToken");
        Response.Cookies.Delete("Username");

        return RedirectToAction("Login");
    }
}
