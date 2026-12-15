using SmartBar.Domain.Features.Catalog.Enums;
using SmartBar.Domain.Common;
using SmartBar.Domain.Features.Catalog.ValueObjects;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.CashRegister.Enums;
using SmartBar.Domain.Features.Sales.Enums;

namespace SmartBar.Domain.Features.Sales.Entities;

public class Order : AggregateRoot
{
    private readonly List<OrderLine> _lines = [];
    private readonly List<OrderPayment> _payments = [];

    public string Number { get; private set; } = string.Empty;
    public string Label { get; private set; } = string.Empty;
    public Guid? CustomerId { get; private set; }
    public OrderStatus Status { get; private set; }

    /// <summary>Set at closing: Paid, or Credit when money is still owed.</summary>
    public OrderOutcome? Outcome { get; private set; }
    public Money TotalGross { get; private set; } = null!;
    public Money TotalDiscount { get; private set; } = null!;
    public Money TotalNet { get; private set; } = null!;
    public Money PaidAmount { get; private set; } = null!;
    public DateTime OpenedAt { get; private set; }
    public DateTime? ClosedAt { get; private set; }
    public Money RemainingAmount => TotalNet - PaidAmount;

    /// <summary>Concurrency token (PostgreSQL xmin): overlapping payments or a payment during closing cannot both succeed.</summary>
    public uint Version { get; private set; }

    public IReadOnlyCollection<OrderLine> Lines => _lines.AsReadOnly();
    public IReadOnlyCollection<OrderPayment> Payments => _payments.AsReadOnly();

    private Order() { }

    /// <summary>Formats a sequence value as an order number: 1 → CMD-00001.</summary>
    public static string FormatNumber(long sequenceValue) => $"CMD-{sequenceValue:00000}";

    public static Order Create(string number, string label, Guid? customerId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(number);
        ArgumentException.ThrowIfNullOrWhiteSpace(label);

        if (customerId == Guid.Empty)
            throw new BuisnessRuleException("Customer id cannot be empty");

        return new Order
        {
            Id = Guid.NewGuid(),
            Number = number.Trim(),
            Label = label.Trim(),
            CustomerId = customerId,
            Status = OrderStatus.Open,
            TotalGross = Money.Zero(),
            TotalDiscount = Money.Zero(),
            TotalNet = Money.Zero(),
            PaidAmount = Money.Zero(),
            OpenedAt = DateTime.UtcNow
        };
    }

    public OrderLine AddLine(
        Guid productId,
        string productName,
        UnitOfMeasure unit,
        decimal quantity,
        Money unitPrice,
        PriceType priceType,
        decimal stockEquivalentQty)
    {
        EnsureOpen();

        var line = OrderLine.Create(productId, productName, unit, quantity, unitPrice, priceType, stockEquivalentQty);
        _lines.Add(line);
        RecalculateTotals();
        return line;
    }

    public void RemoveLine(Guid lineId)
    {
        EnsureOpen();

        // §3.5: once money has been received, the order can no longer shrink.
        if (_payments.Count > 0)
            throw new BuisnessRuleException("A line cannot be removed once the order has received a payment.");

        var line = _lines.SingleOrDefault(x => x.Id == lineId)
            ?? throw new BuisnessRuleException($"Order line {lineId} was not found");

        _lines.Remove(line);
        RecalculateTotals();
    }

    /// <summary>Records a payment; the caller has already recorded the matching cash movement.</summary>
    public OrderPayment AddPayment(decimal amount, PaymentMethod method, DateTime paidAt, Guid cashSessionId)
    {
        EnsureOpen();

        if (amount <= 0)
            throw new BuisnessRuleException("Payment amount must be greater than zero.");

        // §3.3: change given back is not recorded, so a payment never exceeds what is due.
        if (amount > RemainingAmount.Amount)
            throw new BuisnessRuleException(
                $"Payment of {amount} exceeds the remaining amount of {RemainingAmount.Amount}.");

        if (cashSessionId == Guid.Empty)
            throw new BuisnessRuleException("Cash session id cannot be empty");

        var payment = new OrderPayment(Id, amount, method, paidAt, cashSessionId);
        _payments.Add(payment);
        PaidAmount += new Money(amount);
        return payment;
    }

    /// <summary>
    /// Closes the order: Paid when nothing is owed, otherwise Credit, which requires a customer (§1, §4).
    /// An empty order can be closed (customer left without ordering): it is Paid with a zero total.
    /// </summary>
    public OrderOutcome Close(DateTime closedAt)
    {
        EnsureOpen();

        var outcome = RemainingAmount.Amount > 0 ? OrderOutcome.Credit : OrderOutcome.Paid;
        if (outcome == OrderOutcome.Credit && CustomerId is null)
            throw new BuisnessRuleException(
                "A customer is required to close an order that is not fully paid.");

        Status = OrderStatus.Closed;
        Outcome = outcome;
        ClosedAt = closedAt;
        return outcome;
    }

    public void AssignCustomer(Guid customerId)
    {
        EnsureOpen();

        if (customerId == Guid.Empty)
            throw new BuisnessRuleException("Customer id cannot be empty");

        CustomerId = customerId;
    }

    private void RecalculateTotals()
    {
        TotalGross = _lines.Aggregate(Money.Zero(), (sum, line) => sum + line.LineTotal);
        TotalDiscount = Money.Zero();
        TotalNet = TotalGross - TotalDiscount;
    }

    private void EnsureOpen()
    {
        if (Status != OrderStatus.Open)
            throw new BuisnessRuleException("Order must be open for this operation");
    }
}
