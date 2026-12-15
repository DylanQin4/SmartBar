using SmartBar.Domain.Features.CashRegister.Enums;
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

public record OrderPaymentDto(
    Guid Id,
    decimal Amount,
    PaymentMethod Method,
    DateTime PaidAt,
    Guid CashSessionId);

public record OrderDetailDto(
    Guid Id,
    string Number,
    string Label,
    Guid? CustomerId,
    string? CustomerName,
    OrderStatus Status,
    OrderOutcome? Outcome,
    decimal TotalAmount,
    decimal PaidAmount,
    decimal RemainingAmount,
    DateTime OpenedAt,
    DateTime? ClosedAt,
    List<OrderLineDto> Lines,
    List<OrderPaymentDto> Payments,
    DateTimeOffset Created,
    string? CreatedBy,
    DateTimeOffset LastModified,
    string? LastModifiedBy);
