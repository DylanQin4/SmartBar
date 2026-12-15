using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.CashRegister.Services;
using SmartBar.Domain.Features.CashRegister.Entities;
using SmartBar.Domain.Features.CashRegister.Enums;

namespace SmartBar.Application.Features.CashRegister.Commands.AddCashTransfer;

/// <summary>
/// Cash brought into the till (In: e.g. change from a reserve) or taken out of it
/// (Out: e.g. excess cash put aside), without a sale or an expense.
/// </summary>
public record AddCashTransferCommand : IRequest<Guid>
{
    public CashDirection Direction { get; init; }
    public decimal Amount { get; init; }

    /// <summary>Where the money comes from or goes to (bank, cupboard...).</summary>
    public string Notes { get; init; } = string.Empty;
}

public class AddCashTransferCommandValidator : AbstractValidator<AddCashTransferCommand>
{
    public AddCashTransferCommandValidator()
    {
        RuleFor(x => x.Direction).IsInEnum();
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.Notes).NotEmpty().MaximumLength(CashMovement.NotesMaxLength);
    }
}

public class AddCashTransferCommandHandler(IApplicationDbContext context, ICashRegister cashRegister)
    : IRequestHandler<AddCashTransferCommand, Guid>
{
    public async Task<Guid> Handle(AddCashTransferCommand request, CancellationToken cancellationToken)
    {
        var movement = await cashRegister.RecordAsync(request.Direction, PaymentMethod.Cash, request.Amount,
            CashMovementReason.CashTransfer, referenceId: null, request.Notes, cancellationToken);

        await context.SaveChangesAsync(cancellationToken);
        return movement.Id;
    }
}
