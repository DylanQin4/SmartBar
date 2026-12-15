using SmartBar.Domain.Features.Catalog.Enums;
using SmartBar.Domain.Features.Sales.Enums;

namespace SmartBar.Application.Features.Sales.Orders.Queries.GetOrderById;

public record OrderLineDto(
    Guid Id,
    Guid ProductId,
    string ProductName,
    UnitOfMeasure Unit,
    decimal Quantity,
    decimal UnitPrice,
    PriceType PriceType,
    decimal StockEquivalentQty,
    decimal LineTotal,
    DateTime AddedAt);

public record OrderDetailDto(
    Guid Id,
    string Number,
    string Label,
    Guid? CustomerId,
    string? CustomerName,
    OrderStatus Status,
    decimal TotalAmount,
    decimal PaidAmount,
    decimal RemainingAmount,
    DateTime OpenedAt,
    DateTime? ClosedAt,
    List<OrderLineDto> Lines,
    DateTimeOffset Created,
    string? CreatedBy,
    DateTimeOffset LastModified,
    string? LastModifiedBy);
