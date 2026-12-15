using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.Customers.Mappers;

namespace SmartBar.Application.Features.Customers.Queries.GetCustomers;

public record GetCustomersQuery : IRequest<IReadOnlyCollection<CustomerDto>>;

public class GetCustomersQueryHandler(IApplicationDbContext context)
    : IRequestHandler<GetCustomersQuery, IReadOnlyCollection<CustomerDto>>
{
    public async Task<IReadOnlyCollection<CustomerDto>> Handle(GetCustomersQuery request, CancellationToken cancellationToken)
    {
        var customers = await context.Customers
            .AsNoTracking()
            .OrderBy(x => x.DisplayName)
            .ToListAsync(cancellationToken);

        return customers.Select(x => x.ToDto()).ToList();
    }
}
