using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using ANDtr.Web.Models;

namespace ANDtr.Web.Features.Accounts;

/// <summary>
/// US-01: Handles sign in, sign out and the Access Denied page.
/// </summary>
public class AccountsController : Controller
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;

    public AccountsController(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager)
    {
        _signInManager = signInManager;
        _userManager = userManager;
    }

    /// <summary>
    /// Shows the login form. Users who are already signed in go straight to their dashboard.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Dashboard");
        }

        var model = new LoginViewModel { ReturnUrl = returnUrl };
        return View("Login", model);
    }

    /// <summary>
    /// Checks the email and password, locks the account after repeated failures,
    /// blocks deactivated accounts and then signs the user in.
    /// </summary>
    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        model.ReturnUrl ??= returnUrl;

        if (!ModelState.IsValid)
        {
            return View("Login", model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email);
        if (user == null)
        {
            ModelState.AddModelError(string.Empty, "Invalid email address or password.");
            return View("Login", model);
        }

        // Check the password first. Failed attempts count towards the lockout limit.
        var result = await _signInManager.CheckPasswordSignInAsync(user, model.Password, lockoutOnFailure: true);

        if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "Too many failed attempts. Your account is locked for a few minutes.");
            return View("Login", model);
        }

        if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, "Invalid email address or password.");
            return View("Login", model);
        }

        // Only reveal the account status once the password is correct.
        if (!user.IsActive)
        {
            ModelState.AddModelError(string.Empty, "This account has been deactivated. Please contact your administrator.");
            return View("Login", model);
        }

        await _signInManager.SignInAsync(user, model.RememberMe);

        if (!string.IsNullOrEmpty(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
        {
            return Redirect(model.ReturnUrl);
        }

        // DashboardController sends each role to its own dashboard.
        return RedirectToAction("Index", "Dashboard");
    }

    /// <summary>
    /// Signs the user out and returns to the login page.
    /// </summary>
    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    /// <summary>
    /// Shown when a user opens a page their role is not allowed to see.
    /// </summary>
    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied()
    {
        return View("AccessDenied");
    }
}
