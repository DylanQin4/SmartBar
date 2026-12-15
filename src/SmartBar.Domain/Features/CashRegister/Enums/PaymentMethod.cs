namespace SmartBar.Domain.Features.CashRegister.Enums;

/// <summary>How money is paid or received. Shared by every module that moves money.</summary>
public enum PaymentMethod
{
    Cash = 0,
    MobileMoney = 1
}
