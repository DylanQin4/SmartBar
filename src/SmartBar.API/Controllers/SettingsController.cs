using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SmartBar.API.Services;
using SmartBar.Application.Common.Mediator;
using SmartBar.Application.Features.Settings.Commands.UpdateAppSettings;
using SmartBar.Application.Features.Settings.Queries.GetAppSettings;

namespace SmartBar.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SettingsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<AppSettingsDto>> Get(CancellationToken cancellationToken)
        => Ok(await sender.Send(new GetAppSettingsQuery(), cancellationToken));

    [Authorize(Roles = AuthorizationRoles.Administrator)]
    [HttpPut]
    public async Task<IActionResult> Update(UpdateAppSettingsCommand command, CancellationToken cancellationToken)
    {
        await sender.Send(command, cancellationToken);
        return NoContent();
    }
}
