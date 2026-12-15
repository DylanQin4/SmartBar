using SmartBar.Domain.Features.Catalog.Enums;
using SmartBar.Domain.Common;
using SmartBar.Domain.Features.Catalog.ValueObjects;
using SmartBar.Domain.Features.Sales.Enums;

namespace SmartBar.Domain.Features.Sales.Entities;

public class Order : AggregateRoot
{
    private readonly List<OrderLine> _lines = [];

    public string Number { get; private set; } = string.Empty;
    public string Label { get; private set; } = string.Empty;
    public Guid? CustomerId { get; private set; }
    public OrderStatus Status { get; private set; }
    public Money TotalGross { get; private set; } = null!;
    public Money TotalDiscount { get; private set; } = null!;
    public Money TotalNet { get; private set; } = null!;
    public Money PaidAmount { get; private set; } = null!;
    public DateTime OpenedAt { get; private set; }
    public DateTime? ClosedAt { get; private set; }
    public Money RemainingAmount => TotalNet - PaidAmount;

    public IReadOnlyCollection<OrderLine> Lines => _lines.AsReadOnly();

    private Order() { }

    /// <summary>Formats a sequence value as an order number: 1 → CMD-00001.</summary>
    public static string FormatNumber(long sequenceValue) => $"CMD-{sequenceValue:00000}";

    public static Order Create(string number, string label, Guid? customerId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(number);
        ArgumentException.ThrowIfNullOrWhiteSpace(label);

        if (customerId == Guid.Empty)
            throw new InvalidOperationException("Customer id cannot be empty");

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

        var line = _lines.SingleOrDefault(x => x.Id == lineId)
            ?? throw new InvalidOperationException($"Order line {lineId} was not found");

        _lines.Remove(line);
        RecalculateTotals();
    }

    public void Close()
    {
        EnsureOpen();

        Status = OrderStatus.Closed;
        ClosedAt = DateTime.UtcNow;
    }

    public void AssignCustomer(Guid customerId)
    {
        EnsureOpen();

        if (customerId == Guid.Empty)
            throw new InvalidOperationException("Customer id cannot be empty");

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
            throw new InvalidOperationException("Order must be open for this operation");
    }
}
