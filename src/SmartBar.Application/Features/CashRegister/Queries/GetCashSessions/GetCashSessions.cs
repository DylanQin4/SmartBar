using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.CashRegister.Common;

namespace SmartBar.Application.Features.CashRegister.Queries.GetCashSessions;

/// <summary>Session history, most recent first, optionally limited to sessions opened in [From, To).</summary>
public record GetCashSessionsQuery(DateTime? From = null, DateTime? To = null) : IRequest<IReadOnlyCollection<CashSessionDto>>;

public class GetCashSessionsQueryHandler(IApplicationDbContext context)
    : IRequestHandler<GetCashSessionsQuery, IReadOnlyCollection<CashSessionDto>>
{
    public async Task<IReadOnlyCollection<CashSessionDto>> Handle(GetCashSessionsQuery request, CancellationToken cancellationToken)
    {
        var query = context.CashSessions.AsNoTracking().Include(s => s.Movements).AsQueryable();

        if (request.From is not null)
            query = query.Where(s => s.OpenedAt >= request.From);
        if (request.To is not null)
            query = query.Where(s => s.OpenedAt < request.To);

        var sessions = await query.OrderByDescending(s => s.OpenedAt).ToListAsync(cancellationToken);
        return sessions.Select(s => s.ToDto()).ToList();
    }
}
