using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.CashRegister.Common;

namespace SmartBar.Application.Features.CashRegister.Queries.GetCashSessionById;

public record GetCashSessionByIdQuery(Guid Id) : IRequest<CashSessionDetailDto>;

public class GetCashSessionByIdQueryHandler(IApplicationDbContext context)
    : IRequestHandler<GetCashSessionByIdQuery, CashSessionDetailDto>
{
    public async Task<CashSessionDetailDto> Handle(GetCashSessionByIdQuery request, CancellationToken cancellationToken)
    {
        var session = await context.CashSessions
            .AsNoTracking()
            .Include(s => s.Movements)
            .SingleOrDefaultAsync(s => s.Id == request.Id, cancellationToken);

        Guard.Against.NotFound(request.Id, session);

        return session.ToDetailDto();
    }
}
