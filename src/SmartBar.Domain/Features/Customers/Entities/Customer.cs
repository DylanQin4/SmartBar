using SmartBar.Domain.Common;
using SmartBar.Domain.Exceptions;

namespace SmartBar.Domain.Features.Customers.Entities;

public class Customer : AggregateRoot
{
    public string DisplayName { get; private set; } = string.Empty;
    public string? PhoneNumber { get; private set; }
    public string? Notes { get; private set; }
    public bool IsActive { get; private set; }

    private Customer() { }

    public static Customer Create(string displayName, string? phoneNumber, string? notes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);

        if (displayName.Trim().Length > 200)
            throw new BuisnessRuleException("Display name cannot exceed 200 characters");

        return new Customer
        {
            Id = Guid.NewGuid(),
            DisplayName = displayName.Trim(),
            PhoneNumber = Normalize(phoneNumber, 30),
            Notes = Normalize(notes, 500),
            IsActive = true
        };
    }

    public void Update(string displayName, string? phoneNumber, string? notes, bool isActive)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(displayName);

        if (displayName.Trim().Length > 200)
            throw new BuisnessRuleException("Display name cannot exceed 200 characters");

        DisplayName = displayName.Trim();
        PhoneNumber = Normalize(phoneNumber, 30);
        Notes = Normalize(notes, 500);
        IsActive = isActive;
    }

    private static string? Normalize(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var normalized = value.Trim();
        if (normalized.Length > maxLength)
            throw new BuisnessRuleException($"Value cannot exceed {maxLength} characters");

        return normalized;
    }
}
