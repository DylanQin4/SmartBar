using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SmartBar.API.Services;
using SmartBar.Application.Common.Mediator;
using SmartBar.Application.Features.CashRegister.Commands.AddCashTransfer;
using SmartBar.Application.Features.CashRegister.Commands.CloseCashSession;
using SmartBar.Application.Features.CashRegister.Commands.OpenCashSession;
using SmartBar.Application.Features.CashRegister.Common;
using SmartBar.Application.Features.CashRegister.Queries.GetCashSessionById;
using SmartBar.Application.Features.CashRegister.Queries.GetCashSessions;
using SmartBar.Application.Features.CashRegister.Queries.GetCurrentCashSession;

namespace SmartBar.API.Controllers;

[ApiController]
[Route("api/cash-sessions")]
[Authorize(Roles = AuthorizationRoles.Cashiers)]
public class CashSessionsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyCollection<CashSessionDto>>> GetAll(
        [FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken cancellationToken)
        => Ok(await sender.Send(new GetCashSessionsQuery(from, to), cancellationToken));

    /// <summary>The open session, or 204 No Content when the till is closed.</summary>
    [HttpGet("current")]
    public async Task<ActionResult<CashSessionDetailDto>> GetCurrent(CancellationToken cancellationToken)
    {
        var session = await sender.Send(new GetCurrentCashSessionQuery(), cancellationToken);
        return session is null ? NoContent() : Ok(session);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CashSessionDetailDto>> GetById(Guid id, CancellationToken cancellationToken)
        => Ok(await sender.Send(new GetCashSessionByIdQuery(id), cancellationToken));

    [HttpPost]
    public async Task<ActionResult<Guid>> Open(OpenCashSessionCommand command, CancellationToken cancellationToken)
    {
        var id = await sender.Send(command, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id }, id);
    }

    [HttpPost("{id:guid}/close")]
    [EnableRateLimiting(RateLimitPolicies.Authentication)]
    public async Task<IActionResult> Close(Guid id, CloseCashSessionCommand command, CancellationToken cancellationToken)
    {
        if (id != command.Id)
            return BadRequest("Route id does not match command id.");

        await sender.Send(command, cancellationToken);
        return NoContent();
    }

    /// <summary>Cash brought into the open till, or taken out of it, without a sale or an expense.</summary>
    [HttpPost("current/transfers")]
    public async Task<ActionResult<Guid>> AddTransfer(AddCashTransferCommand command, CancellationToken cancellationToken)
        => Ok(await sender.Send(command, cancellationToken));
}
