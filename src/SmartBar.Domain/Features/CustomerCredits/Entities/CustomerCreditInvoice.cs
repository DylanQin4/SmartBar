using SmartBar.Domain.Common;
using SmartBar.Domain.Features.Catalog.ValueObjects;

namespace SmartBar.Domain.Features.CustomerCredits.Entities;

public class CustomerCreditInvoice : AggregateRoot
{
    public Guid OrderId { get; private set; }
    public Guid CustomerId { get; private set; }
    public string OrderNumber { get; private set; } = string.Empty;
    public Money TotalAmount { get; private set; } = null!;
    public Money PaidAmount { get; private set; } = null!;
    public Money RemainingAmount { get; private set; } = null!;

    private CustomerCreditInvoice() { }

    public static CustomerCreditInvoice Create(
        Guid orderId,
        Guid customerId,
        string orderNumber,
        Money totalAmount,
        Money paidAmount,
        Money remainingAmount)
    {
        if (orderId == Guid.Empty)
            throw new InvalidOperationException("Order id cannot be empty");

        if (customerId == Guid.Empty)
            throw new InvalidOperationException("Customer id cannot be empty");

        ArgumentException.ThrowIfNullOrWhiteSpace(orderNumber);

        if (remainingAmount.Amount <= 0)
            throw new InvalidOperationException("Customer credit requires a remaining amount greater than zero");

        return new CustomerCreditInvoice
        {
            Id = Guid.NewGuid(),
            OrderId = orderId,
            CustomerId = customerId,
            OrderNumber = orderNumber.Trim(),
            TotalAmount = totalAmount,
            PaidAmount = paidAmount,
            RemainingAmount = remainingAmount
        };
    }
}
