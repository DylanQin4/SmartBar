using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SmartBar.API.Services;
using SmartBar.Application.Common.Interfaces;
using SmartBar.Application.Common.Mediator;
using SmartBar.Application.Features.Users.Commands.CreateUser;
using SmartBar.Application.Features.Users.Commands.DeactivateUser;
using SmartBar.Application.Features.Users.Commands.EndSession;
using SmartBar.Application.Features.Users.Commands.ReactivateUser;
using SmartBar.Application.Features.Users.Commands.ResetUserPassword;
using SmartBar.Application.Features.Users.Commands.UpdateUser;
using SmartBar.Application.Features.Users.Common;
using SmartBar.Application.Features.Users.Queries.GetActiveSessions;
using SmartBar.Application.Features.Users.Queries.GetUsers;
using SmartBar.Domain.Features.Users.Enums;

namespace SmartBar.API.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Roles = AuthorizationRoles.Administrator)]
public class UsersController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<UserDto>>> GetAll(CancellationToken cancellationToken)
        => Ok(await sender.Send(new GetUsersQuery(), cancellationToken));

    [HttpPost]
    public async Task<ActionResult<Guid>> Create(CreateUserCommand command, CancellationToken cancellationToken)
        => Ok(await sender.Send(command, cancellationToken));

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, UpdateUserRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new UpdateUserCommand(id, request.FirstName, request.LastName, request.Roles), cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/deactivate")]
    public async Task<IActionResult> Deactivate(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new DeactivateUserCommand(id), cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/reactivate")]
    public async Task<IActionResult> Reactivate(Guid id, CancellationToken cancellationToken)
    {
        await sender.Send(new ReactivateUserCommand(id), cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:guid}/password")]
    [EnableRateLimiting(RateLimitPolicies.Authentication)]
    public async Task<IActionResult> ResetPassword(Guid id, ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        await sender.Send(new ResetUserPasswordCommand(id, request.NewPassword), cancellationToken);
        return NoContent();
    }

    [HttpGet("sessions")]
    public async Task<ActionResult<IReadOnlyList<ActiveSession>>> GetSessions(CancellationToken cancellationToken)
        => Ok(await sender.Send(new GetActiveSessionsQuery(), cancellationToken));

    [HttpDelete("sessions/{sessionId:guid}")]
    public async Task<IActionResult> EndSession(Guid sessionId, CancellationToken cancellationToken)
    {
        await sender.Send(new EndSessionCommand(sessionId), cancellationToken);
        return NoContent();
    }
}

public record UpdateUserRequest(string FirstName, string? LastName, IReadOnlyList<UserRoles> Roles);

public record ResetPasswordRequest(string NewPassword);
