using System.Security.Claims;
using CondoCare.Models;
using CondoCare.Services;
using CondoCare.ViewModels.Account;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Controllers;

// Module 1: Security (PIC: Gan). Login, logout, registration, activation, password reset, profile.
public class AccountController(CondoCareContext db, LoginProtectionService protection, RecaptchaService recaptcha, EmailService email) : BaseController
{
    private const string GenericLoginError = "Invalid email or password.";

    // How long "Remember me" keeps a user logged in. Without it, the 2-hour default in Program.cs applies.
    private static readonly TimeSpan RememberMeDuration = TimeSpan.FromDays(14);

    // ---------- Login and logout (FR-1.3, AF-1) ----------

    [AllowAnonymous]
    public IActionResult Login(string? returnUrl)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        ViewBag.SiteKey = recaptcha.SiteKey;
        return View(new LoginVM { ReturnUrl = returnUrl });
    }

    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> Login(LoginVM vm)
    {
        ViewBag.SiteKey = recaptcha.SiteKey;
        string emailKey = vm.Email?.Trim() ?? "";
        vm.ShowCaptcha = recaptcha.Enabled && protection.GetFailures(emailKey) > 0;

        if (!ModelState.IsValid) return View(vm);

        if (protection.GetLockout(emailKey) is TimeSpan locked)
        {
            ModelState.AddModelError("", LockoutMessage(locked));
            vm.ShowCaptcha = false;
            return View(vm);
        }

        if (vm.ShowCaptcha && !await recaptcha.VerifyAsync(Request.Form["g-recaptcha-response"], HttpContext.Connection.RemoteIpAddress?.ToString()))
        {
            ModelState.AddModelError("", "Please confirm that you are not a robot.");
            return View(vm);
        }

        var user = await db.Users.Include(u => u.Unit).FirstOrDefaultAsync(u => u.Email == emailKey);
        if (user == null || !SecurityHelper.VerifyPassword(vm.Password, user.PasswordHash))
        {
            bool nowLocked = protection.RecordFailure(emailKey);
            ModelState.AddModelError("", nowLocked ? LockoutMessage(LoginProtectionService.LockoutDuration) : GenericLoginError);
            vm.ShowCaptcha = recaptcha.Enabled && !nowLocked;
            return View(vm);
        }

        if (user.Status == "Pending")
        {
            bool verified = await db.TokenRecords.AnyAsync(t => t.UserId == user.UserId && t.Purpose == "Activation" && t.IsUsed);
            ModelState.AddModelError("", verified
                ? "Your email is verified. Your registration is waiting for approval by the management office."
                : "Please activate your account using the link sent to your email.");
            return View(vm);
        }
        if (user.Status != "Active")
        {
            ModelState.AddModelError("", "Your account has been deactivated. Please contact the management office.");
            return View(vm);
        }

        protection.Reset(emailKey);
        await SignInAsync(user, vm.RememberMe);
        return RedirectToLocal(vm.ReturnUrl);
    }

    private static string LockoutMessage(TimeSpan remaining)
    {
        int minutes = (int)Math.Ceiling(remaining.TotalMinutes);
        return $"Too many failed attempts. Your account is locked. Please try again in {minutes} minute{(minutes == 1 ? "" : "s")}.";
    }

    private async Task SignInAsync(User user, bool persistent)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.Name),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role),
        };
        if (user.UnitId is int unitId) claims.Add(new(ClaimsExtensions.UnitIdClaim, unitId.ToString()));
        if (user.ResidentType != null) claims.Add(new(ClaimsExtensions.ResidentTypeClaim, user.ResidentType));

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal,
            new AuthenticationProperties
            {
                IsPersistent = persistent,
                // Sliding expiration renews the cookie for this same length while the user is active.
                ExpiresUtc = persistent ? DateTimeOffset.UtcNow.Add(RememberMeDuration) : null
            });
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        Success("You have been logged out.");
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    public IActionResult AccessDenied() => View();

    // ---------- Registration and activation (FR-1.1, FR-1.2, AF-2) ----------

    private async Task LoadUnitsAsync() =>
        ViewBag.Units = new SelectList(await db.Units.OrderBy(u => u.Block).ThenBy(u => u.UnitNo)
            .Select(u => new { u.UnitId, Text = u.UnitNo + " (Block " + u.Block + ")" }).ToListAsync(), "UnitId", "Text");

    [AllowAnonymous]
    public async Task<IActionResult> Register()
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        await LoadUnitsAsync();
        return View(new RegisterVM());
    }

    // Remote validation: email must be unique.
    [AllowAnonymous, AcceptVerbs("GET", "POST")]
    public async Task<IActionResult> CheckEmail(string email) =>
        Json(!await db.Users.AnyAsync(u => u.Email == email.Trim()));

    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> Register(RegisterVM vm)
    {
        vm.Email = vm.Email?.Trim() ?? "";
        if (ModelState.IsValid)
        {
            if (await db.Users.AnyAsync(u => u.Email == vm.Email))
                ModelState.AddModelError(nameof(vm.Email), "This email is already registered.");

            var unit = await db.Units.FindAsync(vm.UnitId);
            if (unit == null || !string.Equals(unit.RegistrationCode, vm.RegistrationCode.Trim(), StringComparison.OrdinalIgnoreCase))
                ModelState.AddModelError(nameof(vm.RegistrationCode), "The registration code does not match the selected unit.");
        }
        if (!ModelState.IsValid)
        {
            await LoadUnitsAsync();
            return View(vm);
        }

        var user = new User
        {
            Name = vm.Name.Trim(), Email = vm.Email, Phone = vm.Phone?.Trim(), UnitId = vm.UnitId,
            Role = Roles.Resident, Status = "Pending", PasswordHash = SecurityHelper.HashPassword(vm.Password)
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        await SendActivationAsync(user);

        Success("Registration received. Please check your email to activate your account. The management office will then approve it.");
        return RedirectToAction(nameof(Login));
    }

    private async Task SendActivationAsync(User user)
    {
        var token = new TokenRecord { UserId = user.UserId, Token = SecurityHelper.NewToken(), Purpose = "Activation", Expiry = DateTime.Now.AddHours(24) };
        db.TokenRecords.Add(token);
        await db.SaveChangesAsync();

        string link = BaseUrl + Url.Action(nameof(Activate), new { token = token.Token });
        await email.SendAsync(user.Email, user.Name, "Activate your CondoCare account",
            $"<p>Dear {System.Net.WebUtility.HtmlEncode(user.Name)},</p><p>Thank you for registering. Please verify your email address. The link expires in 24 hours.</p>" +
            EmailService.Button(link, "Activate account"));
    }

    [AllowAnonymous]
    public async Task<IActionResult> Activate(string token)
    {
        var record = await db.TokenRecords.Include(t => t.User)
            .FirstOrDefaultAsync(t => t.Token == token && t.Purpose == "Activation");
        if (record == null || record.IsUsed || record.Expiry < DateTime.Now)
        {
            ViewBag.Ok = false;
            ViewBag.Message = "This activation link is invalid, already used or expired. Please register again or contact the management office.";
            return View();
        }

        record.IsUsed = true;
        await db.SaveChangesAsync();
        ViewBag.Ok = true;
        ViewBag.Message = "Your email has been verified. The management office will review your registration, and you can log in once it is approved.";
        return View();
    }

    // ---------- Password reset (AF-2) ----------

    [AllowAnonymous]
    public IActionResult ForgotPassword() => View(new ForgotPasswordVM());

    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordVM vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == vm.Email.Trim() && u.Status != "Inactive");
        if (user != null)
        {
            var token = new TokenRecord { UserId = user.UserId, Token = SecurityHelper.NewToken(), Purpose = "ResetPassword", Expiry = DateTime.Now.AddHours(1) };
            db.TokenRecords.Add(token);
            await db.SaveChangesAsync();
            string link = BaseUrl + Url.Action(nameof(ResetPassword), new { token = token.Token });
            await email.SendAsync(user.Email, user.Name, "Reset your CondoCare password",
                $"<p>Dear {System.Net.WebUtility.HtmlEncode(user.Name)},</p><p>We received a request to reset your password. The link expires in 1 hour and works once.</p>" +
                EmailService.Button(link, "Reset password") + "<p>If you did not ask for this, you can ignore this email.</p>");
        }

        // Same answer whether or not the email exists.
        Success("If the email is registered, a password reset link has been sent to it.");
        return RedirectToAction(nameof(Login));
    }

    private Task<TokenRecord?> FindResetToken(string token) => db.TokenRecords.Include(t => t.User)
        .FirstOrDefaultAsync(t => t.Token == token && t.Purpose == "ResetPassword" && !t.IsUsed && t.Expiry > DateTime.Now);

    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword(string token)
    {
        if (await FindResetToken(token ?? "") == null)
        {
            Error("This password reset link is invalid, already used or expired.");
            return RedirectToAction(nameof(ForgotPassword));
        }
        return View(new ResetPasswordVM { Token = token! });
    }

    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> ResetPassword(ResetPasswordVM vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var record = await FindResetToken(vm.Token);
        if (record == null)
        {
            Error("This password reset link is invalid, already used or expired.");
            return RedirectToAction(nameof(ForgotPassword));
        }

        record.IsUsed = true;
        record.User.PasswordHash = SecurityHelper.HashPassword(vm.NewPassword);
        await db.SaveChangesAsync();
        protection.Reset(record.User.Email);

        Success("Your password has been reset. You can log in with the new password.");
        return RedirectToAction(nameof(Login));
    }

    // ---------- Profile and change password (FR-1.4, FR-1.5) ----------

    public async Task<IActionResult> Profile()
    {
        var user = await db.Users.Include(u => u.Unit).FirstAsync(u => u.UserId == CurrentUserId);
        return View(new ProfileVM
        {
            Name = user.Name, Phone = user.Phone, Email = user.Email, Role = user.Role,
            Unit = user.Unit?.UnitNo, ResidentType = user.ResidentType
        });
    }

    [HttpPost]
    public async Task<IActionResult> Profile(ProfileVM vm)
    {
        var user = await db.Users.Include(u => u.Unit).FirstAsync(u => u.UserId == CurrentUserId);
        if (!ModelState.IsValid)
        {
            vm.Email = user.Email; vm.Role = user.Role; vm.Unit = user.Unit?.UnitNo; vm.ResidentType = user.ResidentType;
            return View(vm);
        }

        user.Name = vm.Name.Trim();
        user.Phone = string.IsNullOrWhiteSpace(vm.Phone) ? null : vm.Phone.Trim();
        await db.SaveChangesAsync();
        // Sign in again to refresh the name shown in the header, keeping the user's "Remember me" choice.
        var current = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        await SignInAsync(user, current.Properties?.IsPersistent == true);

        Success("Your profile has been updated.");
        return RedirectToAction(nameof(Profile));
    }

    public IActionResult ChangePassword() => View(new ChangePasswordVM());

    [HttpPost]
    public async Task<IActionResult> ChangePassword(ChangePasswordVM vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var user = await db.Users.FirstAsync(u => u.UserId == CurrentUserId);
        if (!SecurityHelper.VerifyPassword(vm.CurrentPassword, user.PasswordHash))
        {
            ModelState.AddModelError(nameof(vm.CurrentPassword), "The current password is incorrect.");
            return View(vm);
        }

        user.PasswordHash = SecurityHelper.HashPassword(vm.NewPassword);
        await db.SaveChangesAsync();
        Success("Your password has been changed.");
        return RedirectToAction(nameof(Profile));
    }
}
