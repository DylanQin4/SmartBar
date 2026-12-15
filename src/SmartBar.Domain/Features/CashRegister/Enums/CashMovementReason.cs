namespace SmartBar.Domain.Features.CashRegister.Enums;

/// <summary>
/// Why money moved. Supplier payments are deliberately absent: they are paid
/// outside the till (from the bank, the owner's reserve...).
/// </summary>
public enum CashMovementReason
{
    OrderPayment = 0,
    CreditRepayment = 1,
    Expense = 2,
    SalaryAdvance = 3,
    Salary = 4,
    DepositRefund = 5,

    /// <summary>
    /// Cash brought into the till (In) or taken out of it (Out) without a sale or an expense:
    /// change top-up from a reserve, excess cash put aside. Where it comes from or goes to is a free note.
    /// </summary>
    CashTransfer = 6
}
