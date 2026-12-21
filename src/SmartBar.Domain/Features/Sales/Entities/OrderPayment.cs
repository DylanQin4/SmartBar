using SmartBar.Domain.Common;
using SmartBar.Domain.Features.CashRegister.Enums;

namespace SmartBar.Domain.Features.Sales.Entities;

/// <summary>Money received for an order, always cashed in the open cash session.</summary>
public class OrderPayment : BaseEntity
{
    public Guid OrderId { get; private set; }
    public decimal Amount { get; private set; }
    public PaymentMethod Method { get; private set; }
    public DateTime PaidAt { get; private set; }
    public Guid CashSessionId { get; private set; }

    private OrderPayment() { } // EF Core

    internal OrderPayment(Guid orderId, decimal amount, PaymentMethod method, DateTime paidAt, Guid cashSessionId)
    {
        Id = Guid.NewGuid();
        OrderId = orderId;
        Amount = amount;
        Method = method;
        PaidAt = paidAt;
        CashSessionId = cashSessionId;
    }
}
