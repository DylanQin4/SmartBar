using Microsoft.AspNetCore.Mvc;
using SmartBar.Application.Common.Mediator;
using SmartBar.Application.Features.Settings.Commands.UpdateAppSettings;
using SmartBar.Application.Features.Settings.Queries.GetAppSettings;

namespace SmartBar.API.Controllers;

// TODO: restrict to Administrator once authentication endpoints are wired (no controller is protected yet).
[ApiController]
[Route("api/[controller]")]
public class SettingsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<AppSettingsDto>> Get(CancellationToken cancellationToken)
        => Ok(await sender.Send(new GetAppSettingsQuery(), cancellationToken));

    [HttpPut]
    public async Task<IActionResult> Update(UpdateAppSettingsCommand command, CancellationToken cancellationToken)
    {
        await sender.Send(command, cancellationToken);
        return NoContent();
    }
}
