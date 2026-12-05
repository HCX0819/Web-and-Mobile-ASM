using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using CondoCare.Services;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace CondoCare.Validation;

// Custom validation attributes (AR-08). Each one validates on the server and also
// writes data-val-* attributes so that wwwroot/js/validation.js repeats the check on the client.

internal static class ClientHelper
{
    public static void Add(ClientModelValidationContext context, string key, string value)
    {
        if (!context.Attributes.ContainsKey(key)) context.Attributes.Add(key, value);
    }
}

// Date must be today or later, and optionally no more than MaxDays ahead.
[AttributeUsage(AttributeTargets.Property)]
public class FutureDateAttribute(int maxDays = 0) : ValidationAttribute, IClientModelValidator
{
    public int MaxDays { get; } = maxDays;

    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        if (value is not DateOnly date) return ValidationResult.Success;
        var today = DateOnly.FromDateTime(DateTime.Now);
        if (date < today) return new ValidationResult(ErrorMessage ?? $"{context.DisplayName} cannot be in the past.");
        if (MaxDays > 0 && date > today.AddDays(MaxDays))
            return new ValidationResult(ErrorMessage ?? $"{context.DisplayName} must be within {MaxDays} days from today.");
        return ValidationResult.Success;
    }

    public void AddValidation(ClientModelValidationContext context)
    {
        ClientHelper.Add(context, "data-val", "true");
        ClientHelper.Add(context, "data-val-futuredate", ErrorMessage ?? $"{context.ModelMetadata.GetDisplayName()} must be today or later" + (MaxDays > 0 ? $" and within {MaxDays} days." : "."));
        ClientHelper.Add(context, "data-val-futuredate-maxdays", MaxDays.ToString());
    }
}

// Value must be greater than another property (end time after start time, end date after start date).
[AttributeUsage(AttributeTargets.Property)]
public class GreaterThanAttribute(string otherProperty) : ValidationAttribute, IClientModelValidator
{
    public string OtherProperty { get; } = otherProperty;

    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        var other = context.ObjectType.GetProperty(OtherProperty)?.GetValue(context.ObjectInstance);
        if (value is IComparable current && other != null && current.GetType() == other.GetType() && current.CompareTo(other) <= 0)
            return new ValidationResult(ErrorMessage ?? $"{context.DisplayName} must be after {OtherProperty}.");
        return ValidationResult.Success;
    }

    public void AddValidation(ClientModelValidationContext context)
    {
        ClientHelper.Add(context, "data-val", "true");
        ClientHelper.Add(context, "data-val-greaterthan", ErrorMessage ?? $"{context.ModelMetadata.GetDisplayName()} must be after {OtherProperty}.");
        ClientHelper.Add(context, "data-val-greaterthan-other", "*." + OtherProperty);
    }
}

// Value must differ from another property (new password must differ from the current one).
[AttributeUsage(AttributeTargets.Property)]
public class NotEqualToAttribute(string otherProperty) : ValidationAttribute, IClientModelValidator
{
    public string OtherProperty { get; } = otherProperty;

    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        var other = context.ObjectType.GetProperty(OtherProperty)?.GetValue(context.ObjectInstance);
        return value != null && Equals(value, other)
            ? new ValidationResult(ErrorMessage ?? $"{context.DisplayName} must be different from {OtherProperty}.")
            : ValidationResult.Success;
    }

    public void AddValidation(ClientModelValidationContext context)
    {
        ClientHelper.Add(context, "data-val", "true");
        ClientHelper.Add(context, "data-val-notequalto", ErrorMessage ?? "The values must be different.");
        ClientHelper.Add(context, "data-val-notequalto-other", "*." + OtherProperty);
    }
}

// Required when another property has a given value (price required for Sell posts).
// Several values can be given, separated by "|" (card details required for Credit|Debit payments).
[AttributeUsage(AttributeTargets.Property)]
public class RequiredIfAttribute(string otherProperty, string otherValue) : ValidationAttribute, IClientModelValidator
{
    public string OtherProperty { get; } = otherProperty;
    public string OtherValue { get; } = otherValue;

    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        var other = context.ObjectType.GetProperty(OtherProperty)?.GetValue(context.ObjectInstance)?.ToString();
        bool empty = value == null || (value is string s && string.IsNullOrWhiteSpace(s));
        return other != null && OtherValue.Split('|').Contains(other) && empty
            ? new ValidationResult(ErrorMessage ?? $"{context.DisplayName} is required.")
            : ValidationResult.Success;
    }

    public void AddValidation(ClientModelValidationContext context)
    {
        ClientHelper.Add(context, "data-val", "true");
        ClientHelper.Add(context, "data-val-requiredif", ErrorMessage ?? $"{context.ModelMetadata.GetDisplayName()} is required.");
        ClientHelper.Add(context, "data-val-requiredif-other", "*." + OtherProperty);
        ClientHelper.Add(context, "data-val-requiredif-value", OtherValue);
    }
}

// Uploaded photo must be a JPG or PNG of at most 2 MB, with a matching file signature (BR-10).
[AttributeUsage(AttributeTargets.Property)]
public class PhotoFileAttribute : ValidationAttribute, IClientModelValidator
{
    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        string? error = UploadService.Validate(value as IFormFile);
        return error == null ? ValidationResult.Success : new ValidationResult(error);
    }

    public void AddValidation(ClientModelValidationContext context)
    {
        ClientHelper.Add(context, "data-val", "true");
        ClientHelper.Add(context, "data-val-photofile", "The photo must be a JPG or PNG image of 2 MB or smaller.");
        ClientHelper.Add(context, "data-val-photofile-maxbytes", UploadService.MaxBytes.ToString());
        ClientHelper.Add(context, "accept", ".jpg,.jpeg,.png");
    }
}

// Card number for the mock payment (AF-14): a 16-digit Visa or Mastercard number that passes the Luhn check.
[AttributeUsage(AttributeTargets.Property)]
public class CardNumberAttribute : ValidationAttribute, IClientModelValidator
{
    protected override ValidationResult? IsValid(object? value, ValidationContext context) =>
        value is string s && !string.IsNullOrWhiteSpace(s) && !PaymentService.IsValidCardNumber(s)
            ? new ValidationResult(ErrorMessage ?? "Enter a valid 16-digit Visa or Mastercard number.")
            : ValidationResult.Success;

    public void AddValidation(ClientModelValidationContext context)
    {
        ClientHelper.Add(context, "data-val", "true");
        ClientHelper.Add(context, "data-val-cardnumber", ErrorMessage ?? "Enter a valid 16-digit Visa or Mastercard number.");
    }
}

// Card expiry date as MM/YY: this month or later, and at most 20 years ahead.
[AttributeUsage(AttributeTargets.Property)]
public class CardExpiryAttribute : ValidationAttribute, IClientModelValidator
{
    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        if (value is not string s || string.IsNullOrWhiteSpace(s)) return ValidationResult.Success;
        var m = Regex.Match(s.Replace(" ", ""), @"^(0[1-9]|1[0-2])/(\d{2})$");
        if (!m.Success) return new ValidationResult(ErrorMessage ?? "Enter the expiry date as MM/YY, for example 08/29.");

        int months = (2000 + int.Parse(m.Groups[2].Value)) * 12 + int.Parse(m.Groups[1].Value);
        int now = DateTime.Now.Year * 12 + DateTime.Now.Month;
        return months < now ? new ValidationResult("This card has expired.")
            : months > now + 240 ? new ValidationResult(ErrorMessage ?? "Enter a valid expiry date.")
            : ValidationResult.Success;
    }

    public void AddValidation(ClientModelValidationContext context)
    {
        ClientHelper.Add(context, "data-val", "true");
        ClientHelper.Add(context, "data-val-cardexpiry", ErrorMessage ?? "Enter a valid expiry date (MM/YY) that has not passed.");
    }
}

// Password with at least 8 characters, an upper case letter, a lower case letter and a digit.
[AttributeUsage(AttributeTargets.Property)]
public class StrongPasswordAttribute : RegularExpressionAttribute
{
    public StrongPasswordAttribute() : base(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).{8,100}$")
    {
        ErrorMessage = "Password must be at least 8 characters with an upper case letter, a lower case letter and a digit.";
    }
}

// Malaysian phone number, for example 012-3456789 or 03-12345678.
[AttributeUsage(AttributeTargets.Property)]
public class MyPhoneAttribute : RegularExpressionAttribute
{
    public MyPhoneAttribute() : base(@"^0\d{1,2}-?\d{7,8}$")
    {
        ErrorMessage = "Enter a valid phone number, for example 012-3456789.";
    }
}

// Malaysian vehicle plate, for example WXY1234 or VAB 123.
[AttributeUsage(AttributeTargets.Property)]
public class VehiclePlateAttribute : RegularExpressionAttribute
{
    public VehiclePlateAttribute() : base(@"^[A-Za-z]{1,3}\s?\d{1,4}\s?[A-Za-z]?$")
    {
        ErrorMessage = "Enter a valid vehicle plate, for example WXY 1234.";
    }
}

// Time must be on the hour or half hour, between two hours (service preferred time 8 am to 6 pm).
[AttributeUsage(AttributeTargets.Property)]
public class TimeRangeAttribute(int fromHour, int toHour) : ValidationAttribute, IClientModelValidator
{
    public int FromHour { get; } = fromHour;
    public int ToHour { get; } = toHour;

    protected override ValidationResult? IsValid(object? value, ValidationContext context)
    {
        if (value is not TimeOnly t) return ValidationResult.Success;
        return t >= new TimeOnly(FromHour, 0) && t <= new TimeOnly(ToHour, 0)
            ? ValidationResult.Success
            : new ValidationResult(ErrorMessage ?? $"{context.DisplayName} must be between {Format(FromHour)} and {Format(ToHour)}.");
    }

    private static string Format(int h) => new TimeOnly(h, 0).ToString("h tt");

    public void AddValidation(ClientModelValidationContext context)
    {
        ClientHelper.Add(context, "data-val", "true");
        ClientHelper.Add(context, "data-val-timerange", ErrorMessage ?? $"{context.ModelMetadata.GetDisplayName()} must be between {Format(FromHour)} and {Format(ToHour)}.");
        ClientHelper.Add(context, "data-val-timerange-from", $"{FromHour:D2}:00");
        ClientHelper.Add(context, "data-val-timerange-to", $"{ToHour:D2}:00");
    }
}

// Whole hour only (booking start and end times follow the hourly slot grid).
[AttributeUsage(AttributeTargets.Property)]
public class WholeHourAttribute : ValidationAttribute, IClientModelValidator
{
    protected override ValidationResult? IsValid(object? value, ValidationContext context) =>
        value is TimeOnly t && (t.Minute != 0 || t.Second != 0)
            ? new ValidationResult(ErrorMessage ?? $"{context.DisplayName} must be on the hour, for example 3:00 PM.")
            : ValidationResult.Success;

    public void AddValidation(ClientModelValidationContext context)
    {
        ClientHelper.Add(context, "data-val", "true");
        ClientHelper.Add(context, "data-val-wholehour", ErrorMessage ?? $"{context.ModelMetadata.GetDisplayName()} must be on the hour.");
    }
}
