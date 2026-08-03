using JobAgent.Application.Personal;
using Microsoft.AspNetCore.Mvc;

namespace JobAgent.Api.Controllers;

[ApiController]
[Route("api/agent/personal")]
public sealed class PersonalDailyController : ControllerBase
{
    private readonly IPersonalDailyRunService _service;

    public PersonalDailyController(IPersonalDailyRunService service) => _service = service;

    [HttpGet("today")]
    public async Task<ActionResult<PersonalTodayDashboardDto>> Today(CancellationToken cancellationToken)
        => Ok(await _service.GetTodayAsync(cancellationToken));

    [HttpPost("run")]
    public async Task<ActionResult<PersonalDailyRunDto>> Run(CancellationToken cancellationToken)
        => Ok(await _service.RunAsync(cancellationToken));
}
