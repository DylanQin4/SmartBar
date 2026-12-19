using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Features.Users.Common;
using SmartBar.Domain.Features.Users.Entities;
using SmartBar.Domain.Features.Users.Enums;

namespace SmartBar.Application.Features.Users.Commands.CreateUser;

public record CreateUserCommand(string UserName, string FirstName, string? LastName, IReadOnlyList<UserRoles> Roles, string Password)
    : IRequest<Guid>, ISensitiveRequest;

public class CreateUserCommandValidator : AbstractValidator<CreateUserCommand>
{
    public CreateUserCommandValidator(IApplicationDbContext context)
    {
        RuleFor(x => x.UserName)
            .NotEmpty()
            .MaximumLength(User.UserNameMaxLength)
            .MustAsync(async (userName, ct) =>
            {
                var normalized = User.NormalizeUserName(userName);
                return !await context.Users.AnyAsync(u => u.UserName == normalized, ct);
            })
            .WithMessage("This user name is already taken.");
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(User.NameMaxLength);
        RuleFor(x => x.LastName).MaximumLength(User.NameMaxLength);
        RuleFor(x => x.Roles).NotEmpty();
        RuleForEach(x => x.Roles).IsInEnum();
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128);
    }
}

public class CreateUserCommandHandler(IApplicationDbContext context, IIdentityService identity)
    : IRequestHandler<CreateUserCommand, Guid>
{
    public async Task<Guid> Handle(CreateUserCommand request, CancellationToken cancellationToken)
    {
        var user = User.Create(request.UserName, request.FirstName, request.LastName, RoleList.Combine(request.Roles));
        context.Users.Add(user);
        await identity.CreateCredentialsAsync(user.Id, user.UserName, request.Password, cancellationToken);
        return user.Id;
    }
}
