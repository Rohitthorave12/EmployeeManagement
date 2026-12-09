using System.Diagnostics;
using System.Security.Claims;
using System.Text.Json;
using EmployeeManagement.Web.Models;
using EmployeeManagement.Web.Services.Authentication;
using EmployeeManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace EmployeeManagement.Web.Controllers
{
    [AllowAnonymous]
    public sealed class AccountController : Controller
    {
        private readonly AdminCredential _adminCredential;
        private readonly AdminLoginLockout _loginLockout;
        private readonly ILogger<AccountController> _logger;
        private readonly IPasswordHasher<string> _passwordHasher;

        public AccountController(
            AdminCredential adminCredential,
            AdminLoginLockout loginLockout,
            ILogger<AccountController> logger,
            IPasswordHasher<string> passwordHasher)
        {
            _adminCredential = adminCredential;
            _loginLockout = loginLockout;
            _logger = logger;
            _passwordHasher = passwordHasher;
        }

        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToLocal(returnUrl);
            }

            return View(new LoginViewModel { ReturnUrl = returnUrl });
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel
            {
                RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
            {
                model.Password = string.Empty;
                ModelState.Remove(nameof(model.Password));
                return View(model);
            }

            var username = model.Username.Trim();
            var passwordResult = _passwordHasher.VerifyHashedPassword(
                username,
                _adminCredential.PasswordHash,
                model.Password);
            var usernameMatches = string.Equals(
                username,
                _adminCredential.Username,
                StringComparison.Ordinal);
            AdminLoginAttemptResult attemptResult;

            try
            {
                attemptResult = await _loginLockout.EvaluateAsync(
                    usernameMatches,
                    usernameMatches && passwordResult != PasswordVerificationResult.Failed,
                    HttpContext.RequestAborted);
            }
            catch (Exception exception) when (
                exception is IOException or UnauthorizedAccessException or JsonException)
            {
                _logger.LogError(exception, "Administrator login lockout state could not be read or updated.");
                return StatusCode(
                    StatusCodes.Status503ServiceUnavailable,
                    "Sign-in is temporarily unavailable. Please try again later.");
            }

            if (attemptResult != AdminLoginAttemptResult.Succeeded)
            {
                ModelState.AddModelError(string.Empty, "Invalid username or password.");
                model.Password = string.Empty;
                ModelState.Remove(nameof(model.Password));
                return View(model);
            }

            var claims = new[]
            {
                new Claim(ClaimTypes.Name, _adminCredential.Username)
            };
            var identity = new ClaimsIdentity(
                claims,
                CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal);

            return RedirectToLocal(model.ReturnUrl);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction(nameof(Login));
        }

        private IActionResult RedirectToLocal(string? returnUrl)
        {
            return Url.IsLocalUrl(returnUrl)
                ? Redirect(returnUrl!)
                : RedirectToAction("Index", "Employee");
        }
    }
}
