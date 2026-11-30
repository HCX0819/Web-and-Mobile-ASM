using System.ComponentModel.DataAnnotations;
using CondoCare.Validation;
using Microsoft.AspNetCore.Mvc;

namespace CondoCare.ViewModels.Account;

public class LoginVM
{
    [Required, EmailAddress, MaxLength(100)]
    public string Email { get; set; } = "";

    [Required, DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Display(Name = "Remember me")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }

    // Set by the controller: show reCAPTCHA after the first failed attempt (AF-1).
    public bool ShowCaptcha { get; set; }
}

public class RegisterVM
{
    [Required, StringLength(50, MinimumLength = 2, ErrorMessage = "Name must be 2 to 50 characters.")]
    public string Name { get; set; } = "";

    [Required, EmailAddress, MaxLength(100)]
    [Remote("CheckEmail", "Account", ErrorMessage = "This email is already registered.")]
    public string Email { get; set; } = "";

    [MyPhone, MaxLength(20)]
    [Display(Name = "Phone (optional)")]
    public string? Phone { get; set; }

    [Required(ErrorMessage = "Please select your unit.")]
    [Display(Name = "Unit")]
    public int? UnitId { get; set; }

    [Required, MaxLength(20)]
    [Display(Name = "Unit registration code")]
    public string RegistrationCode { get; set; } = "";

    [Required, StrongPassword, DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Required, DataType(DataType.Password), Compare(nameof(Password), ErrorMessage = "Passwords do not match.")]
    [Display(Name = "Confirm password")]
    public string ConfirmPassword { get; set; } = "";
}

public class ChangePasswordVM
{
    [Required, DataType(DataType.Password)]
    [Display(Name = "Current password")]
    public string CurrentPassword { get; set; } = "";

    [Required, StrongPassword, DataType(DataType.Password)]
    [NotEqualTo(nameof(CurrentPassword), ErrorMessage = "New password must be different from the current password.")]
    [Display(Name = "New password")]
    public string NewPassword { get; set; } = "";

    [Required, DataType(DataType.Password), Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")]
    [Display(Name = "Confirm new password")]
    public string ConfirmPassword { get; set; } = "";
}

public class ProfileVM
{
    [Required, StringLength(50, MinimumLength = 2, ErrorMessage = "Name must be 2 to 50 characters.")]
    public string Name { get; set; } = "";

    [MyPhone, MaxLength(20)]
    public string? Phone { get; set; }

    // Display only.
    public string Email { get; set; } = "";
    public string Role { get; set; } = "";
    public string? Unit { get; set; }
    public string? ResidentType { get; set; }
}

public class ForgotPasswordVM
{
    [Required, EmailAddress, MaxLength(100)]
    public string Email { get; set; } = "";
}

public class ResetPasswordVM
{
    [Required]
    public string Token { get; set; } = "";

    [Required, StrongPassword, DataType(DataType.Password)]
    [Display(Name = "New password")]
    public string NewPassword { get; set; } = "";

    [Required, DataType(DataType.Password), Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")]
    [Display(Name = "Confirm new password")]
    public string ConfirmPassword { get; set; } = "";
}
