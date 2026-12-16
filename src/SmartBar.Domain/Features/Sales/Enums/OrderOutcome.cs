namespace SmartBar.Domain.Features.Sales.Enums;

// Persisted as int: never reorder or reuse a value.
public enum OrderOutcome
{
    /// <summary>Fully paid at closing.</summary>
    Paid = 0,

    /// <summary>Closed with a remaining amount: becomes a customer credit (trosa).</summary>
    Credit = 1
}
