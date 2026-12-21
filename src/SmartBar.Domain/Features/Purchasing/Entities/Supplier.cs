using SmartBar.Domain.Common;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.Purchasing.Constants;

namespace SmartBar.Domain.Features.Purchasing.Entities;

public class Supplier : AggregateRoot
{
    public string Name { get; private set; } = null!;
    public string? Phone { get; private set; }
    public bool IsActive { get; private set; }

    private Supplier() { }

    /// <summary>The standard supplier used when the real supplier is not registered (BUISNESS_RULES §12.2).</summary>
    public static Supplier CreateWalkIn()
    {
        var supplier = Create(SupplierDefaults.WalkInName, null);
        supplier.Id = SupplierDefaults.WalkInId;
        return supplier;
    }

    public static Supplier Create(string name, string? phone)
    {
        Guard.AgainstNullOrEmpty(name, nameof(name));

        name = name.Trim();
        if (name.Length > 200)
            throw new BuisnessRuleException("Supplier name cannot exceed 200 characters");

        return new Supplier
        {
            Id = Guid.NewGuid(),
            Name = name,
            Phone = NormalizePhone(phone),
            IsActive = true
        };
    }

    public void Update(string name, string? phone)
    {
        Guard.AgainstNullOrEmpty(name, nameof(name));

        name = name.Trim();
        if (name.Length > 200)
            throw new BuisnessRuleException("Supplier name cannot exceed 200 characters");

        Name = name;
        Phone = NormalizePhone(phone);
    }

    private static string? NormalizePhone(string? phone)
        => string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();

    public void Deactivate()
    {
        IsActive = false;
    }
}
