using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.Sales.Orders.Mappers;
using SmartBar.Domain.Features.Sales.Enums;

namespace SmartBar.Application.Features.Sales.Orders.Queries.GetOrders;

public record GetOrdersQuery(
    OrderStatus? Status = null,
    string? Label = null,
    DateOnly? OpenedDate = null) : IRequest<IReadOnlyCollection<OrderDto>>;

public class GetOrdersQueryHandler(IApplicationDbContext context)
    : IRequestHandler<GetOrdersQuery, IReadOnlyCollection<OrderDto>>
{
    public async Task<IReadOnlyCollection<OrderDto>> Handle(GetOrdersQuery request, CancellationToken cancellationToken)
    {
        var query = context.Orders.AsNoTracking().AsQueryable();

        if (request.Status is not null)
            query = query.Where(o => o.Status == request.Status);

        if (!string.IsNullOrWhiteSpace(request.Label))
            query = query.Where(o => o.Label.Contains(request.Label.Trim()));

        if (request.OpenedDate is not null)
        {
            // UTC day range (translatable by every provider, index-friendly).
            var from = request.OpenedDate.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            var to = from.AddDays(1);
            query = query.Where(o => o.OpenedAt >= from && o.OpenedAt < to);
        }

        var orders = await query
            .OrderByDescending(o => o.OpenedAt)
            .ToListAsync(cancellationToken);

        var customerIds = orders
            .Where(o => o.CustomerId is not null)
            .Select(o => o.CustomerId!.Value)
            .Distinct()
            .ToList();

        var customerNames = customerIds.Count == 0
            ? new Dictionary<Guid, string>()
            : await context.Customers
                .AsNoTracking()
                .Where(x => customerIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.DisplayName, cancellationToken);

        return orders
            .Select(o => o.ToDto(customerNames.GetValueOrDefault(o.CustomerId ?? Guid.Empty)))
            .ToList();
    }
}
