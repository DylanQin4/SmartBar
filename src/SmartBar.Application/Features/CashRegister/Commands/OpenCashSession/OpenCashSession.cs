using SmartBar.Application.Common.Interfaces;
using SmartBar.Domain.Exceptions;
using SmartBar.Domain.Features.CashRegister.Entities;
using SmartBar.Domain.Features.CashRegister.Enums;

namespace SmartBar.Application.Features.CashRegister.Commands.OpenCashSession;

public record OpenCashSessionCommand : IRequest<Guid>
{
    /// <summary>Cash in the till at opening (fond de caisse).</summary>
    public decimal OpeningFloat { get; init; }
}

public class OpenCashSessionCommandValidator : AbstractValidator<OpenCashSessionCommand>
{
    public OpenCashSessionCommandValidator()
    {
        RuleFor(x => x.OpeningFloat).GreaterThanOrEqualTo(0);
    }
}

public class OpenCashSessionCommandHandler(IApplicationDbContext context, IUser user, TimeProvider timeProvider)
    : IRequestHandler<OpenCashSessionCommand, Guid>
{
    private const string AlreadyOpen = "A cash session is already open. Close it before opening a new one.";

    public async Task<Guid> Handle(OpenCashSessionCommand request, CancellationToken cancellationToken)
    {
        if (await context.CashSessions.AnyAsync(s => s.Status == CashSessionStatus.Open, cancellationToken))
            throw new ConflictException(AlreadyOpen);

        var session = CashSession.Open(request.OpeningFloat, user.Id, timeProvider.GetUtcNow().UtcDateTime);
        context.CashSessions.Add(session);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Two openings at the same time: the unique index on open sessions rejected this one.
            // Any other failure is rethrown unchanged.
            if (await AnotherSessionIsOpenAsync())
                throw new ConflictException(AlreadyOpen);
            throw;
        }

        return session.Id;
    }

    private Task<bool> AnotherSessionIsOpenAsync()
        => context.CashSessions.AnyAsync(s => s.Status == CashSessionStatus.Open);
}
