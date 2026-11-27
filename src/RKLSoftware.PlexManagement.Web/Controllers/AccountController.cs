using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RKLSoftware.PlexManagement.Core.Operators;
using RKLSoftware.PlexManagement.Core.Security;
using RKLSoftware.PlexManagement.Services.Operators;
using RKLSoftware.PlexManagement.Web.Models;

namespace RKLSoftware.PlexManagement.Web.Controllers;

public sealed class AccountController : Controller
{
    private readonly IOperatorStore _operators;
    private readonly IPasswordHasher _hasher;
    private readonly ILogger<AccountController> _logger;

    public AccountController(IOperatorStore operators, IPasswordHasher hasher, ILogger<AccountController> logger)
    {
        _operators = operators;
        _hasher = hasher;
        _logger = logger;
    }

    [HttpGet]
    [AllowAnonymous]
    public async Task<IActionResult> Login(string? returnUrl = null)
    {
        await PrepareLoginAsync(returnUrl).ConfigureAwait(false);
        _logger.LogInformation(
            "Login page https={IsHttps} scheme={Scheme} needsSetup={NeedsSetup} returnUrl={ReturnUrl} forwardedProto={ForwardedProto}",
            Request.IsHttps,
            Request.Scheme,
            (bool)ViewBag.NeedsSetup,
            returnUrl,
            Request.Headers["X-Forwarded-Proto"].ToString());
        return View(new LoginViewModel());
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        await PrepareLoginAsync(returnUrl).ConfigureAwait(false);

        if (!ModelState.IsValid)
        {
            _logger.LogInformation("Login rejected: invalid form. https={IsHttps}", Request.IsHttps);
            return View(model);
        }

        var username = model.Username.Trim();
        _logger.LogInformation(
            "Login attempt user={UserName} https={IsHttps} scheme={Scheme} forwardedProto={ForwardedProto}",
            username,
            Request.IsHttps,
            Request.Scheme,
            Request.Headers["X-Forwarded-Proto"].ToString());

        var user = await _operators.FindByUsernameAsync(username).ConfigureAwait(false);
        if (user is null)
        {
            _logger.LogWarning("Login failed: unknown user {UserName}", username);
            ModelState.AddModelError(string.Empty, "Invalid username or password.");
            return View(model);
        }

        if (user.LockoutUntilUtc is { } until && until > DateTimeOffset.UtcNow)
        {
            _logger.LogWarning("Login failed: locked user {UserName} until {LockoutUntilUtc}", username, until);
            ModelState.AddModelError(string.Empty, "This account is locked. Try again later.");
            return View(model);
        }

        if (user.LockoutUntilUtc is not null)
        {
            user.FailedAttempts = 0;
            user.LockoutUntilUtc = null;
        }

        if (!_hasher.Verify(model.Password, user.PasswordHash))
        {
            user.FailedAttempts++;
            if (user.FailedAttempts >= JsonFileOperatorStore.MaxFailedAttempts)
            {
                user.LockoutUntilUtc = DateTimeOffset.UtcNow.Add(JsonFileOperatorStore.LockoutDuration);
            }

            await _operators.UpdateAsync(user).ConfigureAwait(false);
            _logger.LogWarning(
                "Login failed: bad password for {UserName} failedAttempts={FailedAttempts}",
                username,
                user.FailedAttempts);
            ModelState.AddModelError(string.Empty, "Invalid username or password.");
            return View(model);
        }

        user.FailedAttempts = 0;
        user.LockoutUntilUtc = null;
        await _operators.UpdateAsync(user).ConfigureAwait(false);

        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Username),
                new Claim(ClaimTypes.Name, user.Username),
                new Claim(ClaimTypes.GivenName, user.FullName),
                new Claim(ClaimTypes.Email, user.Email)
            ],
            CookieAuthenticationDefaults.AuthenticationScheme);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity)).ConfigureAwait(false);

        _logger.LogInformation("Login succeeded for {UserName}; redirecting", username);

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction("Index", "Home");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LogOff()
    {
        _logger.LogInformation("Log off {UserName}", User.Identity?.Name);
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme).ConfigureAwait(false);
        return RedirectToAction(nameof(Login));
    }

    private async Task PrepareLoginAsync(string? returnUrl)
    {
        ViewBag.ReturnUrl = returnUrl;
        ViewBag.NeedsSetup = !await _operators.HasAnyUsersAsync().ConfigureAwait(false);
    }
}
