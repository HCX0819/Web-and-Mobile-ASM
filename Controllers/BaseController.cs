using CondoCare.Services;
using Microsoft.AspNetCore.Mvc;

namespace CondoCare.Controllers;

// Shared helpers for all controllers: the current user's ID and unit, and feedback messages.
public abstract class BaseController : Controller
{
    protected int CurrentUserId => User.GetUserId();
    protected int? CurrentUnitId => User.GetUnitId();

    protected void Success(string message) => TempData["Success"] = message;
    protected void Error(string message) => TempData["Error"] = message;

    protected string BaseUrl => $"{Request.Scheme}://{Request.Host}";

    protected IActionResult RedirectToLocal(string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? Redirect(returnUrl) : RedirectToAction("Index", "Home");
}
