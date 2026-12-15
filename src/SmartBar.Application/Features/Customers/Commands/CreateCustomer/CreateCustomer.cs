using SmartBar.Application.Common.Interfaces;
using SmartBar.Domain.Features.Customers.Entities;

namespace SmartBar.Application.Features.Customers.Commands.CreateCustomer;

public record CreateCustomerCommand : IRequest<Guid>
{
    public string DisplayName { get; init; } = string.Empty;
    public string? PhoneNumber { get; init; }
    public string? Notes { get; init; }
}

public class CreateCustomerCommandHandler(IApplicationDbContext context)
    : IRequestHandler<CreateCustomerCommand, Guid>
{
    public async Task<Guid> Handle(CreateCustomerCommand request, CancellationToken cancellationToken)
    {
        var entity = Customer.Create(request.DisplayName, request.PhoneNumber, request.Notes);
        context.Customers.Add(entity);
        await context.SaveChangesAsync(cancellationToken);
        return entity.Id;
    }
}
