using SmartBar.Application.Common.Interfaces;

namespace SmartBar.Application.Features.Customers.Commands.UpdateCustomer;

public record UpdateCustomerCommand : IRequest
{
    public Guid Id { get; init; }
    public string DisplayName { get; init; } = string.Empty;
    public string? PhoneNumber { get; init; }
    public string? Notes { get; init; }
    public bool IsActive { get; init; } = true;
}

public class UpdateCustomerCommandHandler(IApplicationDbContext context)
    : IRequestHandler<UpdateCustomerCommand>
{
    public async Task Handle(UpdateCustomerCommand request, CancellationToken cancellationToken)
    {
        var entity = await context.Customers
            .SingleOrDefaultAsync(x => x.Id == request.Id, cancellationToken);

        Guard.Against.NotFound(request.Id, entity);

        entity.Update(request.DisplayName, request.PhoneNumber, request.Notes, request.IsActive);
        await context.SaveChangesAsync(cancellationToken);
    }
}
