using SmartBar.Application.Features.Sales.Orders.Queries.GetOrderById;
using SmartBar.Application.Features.Sales.Orders.Queries.GetOrders;
using SmartBar.Domain.Features.Sales.Entities;

namespace SmartBar.Application.Features.Sales.Orders.Mappers;

public static class OrderMapper
{
    public static OrderDto ToDto(this Order entity, string? customerName)
        => new(
            entity.Id,
            entity.Number,
            entity.Label,
            entity.CustomerId,
            customerName,
            entity.Status,
            entity.Outcome,
            entity.TotalNet.Amount,
            entity.PaidAmount.Amount,
            entity.RemainingAmount.Amount,
            entity.OpenedAt,
            entity.ClosedAt);

    public static OrderDetailDto ToDetailDto(this Order entity, string? customerName)
        => new(
            entity.Id,
            entity.Number,
            entity.Label,
            entity.CustomerId,
            customerName,
            entity.Status,
            entity.Outcome,
            entity.TotalNet.Amount,
            entity.PaidAmount.Amount,
            entity.RemainingAmount.Amount,
            entity.OpenedAt,
            entity.ClosedAt,
            entity.Lines.Select(l => new OrderLineDto(
                l.Id,
                l.ProductId,
                l.ProductName,
                l.Unit,
                l.Quantity,
                l.UnitPrice.Amount,
                l.PriceType,
                l.StockEquivalentQty,
                l.LineTotal.Amount,
                l.AddedAt)).ToList(),
            entity.Payments
                .OrderBy(p => p.PaidAt)
                .Select(p => new OrderPaymentDto(p.Id, p.Amount, p.Method, p.PaidAt, p.CashSessionId))
                .ToList(),
            entity.Created,
            entity.CreatedBy,
            entity.LastModified,
            entity.LastModifiedBy);
}
