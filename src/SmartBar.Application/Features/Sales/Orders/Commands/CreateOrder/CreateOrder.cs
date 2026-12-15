using Microsoft.EntityFrameworkCore;
using SmartBar.Application.Common.Interfaces;
using SmartBar.Domain.Features.Sales.Entities;

namespace SmartBar.Application.Features.Sales.Orders.Commands.CreateOrder;

public record CreateOrderCommand : IRequest<Guid>
{
    public string Label { get; init; } = string.Empty;
    public Guid? CustomerId { get; init; }
}

public class CreateOrderCommandHandler(IApplicationDbContext context)
    : IRequestHandler<CreateOrderCommand, Guid>
{
    private const int MaxAttempts = 5;

    public async Task<Guid> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
        if (request.CustomerId is not null)
        {
            var customer = await context.Customers
                .SingleOrDefaultAsync(x => x.Id == request.CustomerId.Value, cancellationToken);

            Guard.Against.NotFound(request.CustomerId.Value, customer);

            if (!customer.IsActive)
                throw new InvalidOperationException("Customer must be active when assigned to an order");
        }

        var dbContext = (DbContext)context;

        for (var attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            var number = await GenerateNextOrderNumber(cancellationToken);
            var entity = Order.Create(number, request.Label, request.CustomerId);

            context.Orders.Add(entity);

            try
            {
                await context.SaveChangesAsync(cancellationToken);
                return entity.Id;
            }
            catch (DbUpdateException) when (attempt < MaxAttempts)
            {
                dbContext.Entry(entity).State = EntityState.Detached;
            }
        }

        throw new InvalidOperationException("Unable to allocate a unique order number");
    }

    private async Task<string> GenerateNextOrderNumber(CancellationToken cancellationToken)
    {
        var numbers = await context.Orders
            .AsNoTracking()
            .Where(o => o.Number.StartsWith("CMD-"))
            .Select(o => o.Number)
            .ToListAsync(cancellationToken);

        var max = numbers
            .Select(ParseOrderNumber)
            .DefaultIfEmpty(0)
            .Max();

        return $"CMD-{max + 1:00000}";
    }

    private static int ParseOrderNumber(string number)
    {
        var parts = number.Split('-', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 2 && int.TryParse(parts[1], out var parsed)
            ? parsed
            : 0;
    }
}
