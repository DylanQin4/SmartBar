using SmartBar.Application.Common.Interfaces;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.Sales.Entities;

namespace SmartBar.Application.Features.Sales.Orders.Commands.CreateOrder;

public record CreateOrderCommand : IRequest<Guid>
{
    public string Label { get; init; } = string.Empty;
    public Guid? CustomerId { get; init; }
}

public class CreateOrderCommandHandler(IApplicationDbContext context, INumberSequence sequence)
    : IRequestHandler<CreateOrderCommand, Guid>
{
    public async Task<Guid> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
        if (request.CustomerId is not null)
        {
            var customer = await context.Customers
                .SingleOrDefaultAsync(x => x.Id == request.CustomerId.Value, cancellationToken);

            Guard.Against.NotFound(request.CustomerId.Value, customer);

            if (!customer.IsActive)
                throw new BuisnessRuleException($"Customer {customer.DisplayName} is inactive.");
        }

        var number = Order.FormatNumber(await sequence.NextAsync(NumberSequence.OrderNumber, cancellationToken));
        var entity = Order.Create(number, request.Label, request.CustomerId);

        context.Orders.Add(entity);
        await context.SaveChangesAsync(cancellationToken);

        return entity.Id;
    }
}
