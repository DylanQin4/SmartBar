namespace SmartBar.Domain.Features.Stock.Enums;

/// <summary>
/// Direction of a stock movement. Inventory adjustments are recorded as the
/// difference (In or Out), never as an absolute overwrite.
/// </summary>
public enum StockDirection
{
    In,
    Out
}
