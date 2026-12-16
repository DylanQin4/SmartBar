using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.Auth.Common;

namespace SmartBar.Application.Features.Auth.Queries.GetCurrentUser;

public record GetCurrentUserQuery : IRequest<CurrentUserDto>;

public class GetCurrentUserQueryHandler(IApplicationDbContext context, IUser currentUser)
    : IRequestHandler<GetCurrentUserQuery, CurrentUserDto>
{
    public async Task<CurrentUserDto> Handle(GetCurrentUserQuery request, CancellationToken cancellationToken)
    {
        var userId = Guid.Parse(currentUser.Id ?? throw new UnauthorizedAccessException());
        var user = await context.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new UnauthorizedAccessException();

        return CurrentUserDto.From(user);
    }
}
