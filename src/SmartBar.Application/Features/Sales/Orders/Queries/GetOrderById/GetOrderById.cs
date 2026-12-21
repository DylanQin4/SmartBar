using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.Sales.Orders.Mappers;

namespace SmartBar.Application.Features.Sales.Orders.Queries.GetOrderById;

public record GetOrderByIdQuery(Guid Id) : IRequest<OrderDetailDto>;

public class GetOrderByIdQueryHandler(IApplicationDbContext context)
    : IRequestHandler<GetOrderByIdQuery, OrderDetailDto>
{
    public async Task<OrderDetailDto> Handle(GetOrderByIdQuery request, CancellationToken cancellationToken)
    {
        var order = await context.Orders
            .AsNoTracking()
            .Include(o => o.Lines)
            .Include(o => o.Payments)
            .SingleOrDefaultAsync(o => o.Id == request.Id, cancellationToken);

        Guard.Against.NotFound(request.Id, order);

        string? customerName = null;
        if (order.CustomerId is not null)
        {
            customerName = await context.Customers
                .AsNoTracking()
                .Where(x => x.Id == order.CustomerId.Value)
                .Select(x => x.DisplayName)
                .SingleOrDefaultAsync(cancellationToken);
        }

        return order.ToDetailDto(customerName);
    }
}
