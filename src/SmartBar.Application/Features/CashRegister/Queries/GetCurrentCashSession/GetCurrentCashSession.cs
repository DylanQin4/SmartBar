using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.CashRegister.Common;
using SmartBar.Domain.Features.CashRegister.Enums;

namespace SmartBar.Application.Features.CashRegister.Queries.GetCurrentCashSession;

/// <summary>The open session with its movements, or null when the till is closed.</summary>
public record GetCurrentCashSessionQuery : IRequest<CashSessionDetailDto?>;

public class GetCurrentCashSessionQueryHandler(IApplicationDbContext context)
    : IRequestHandler<GetCurrentCashSessionQuery, CashSessionDetailDto?>
{
    public async Task<CashSessionDetailDto?> Handle(GetCurrentCashSessionQuery request, CancellationToken cancellationToken)
    {
        var session = await context.CashSessions
            .AsNoTracking()
            .Include(s => s.Movements)
            .SingleOrDefaultAsync(s => s.Status == CashSessionStatus.Open, cancellationToken);

        return session?.ToDetailDto();
    }
}
