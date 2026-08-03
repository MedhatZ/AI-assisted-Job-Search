using FluentValidation;
using JobAgent.Application.Common;
using JobAgent.Application.DTOs;
using JobAgent.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace JobAgent.Api.Controllers;

[ApiController]
[Route("api/skills")]
public sealed class SkillsController : ControllerBase
{
    private readonly ISkillService _skillService;
    private readonly IValidator<CreateSkillRequest> _validator;

    public SkillsController(ISkillService skillService, IValidator<CreateSkillRequest> validator)
    {
        _skillService = skillService;
        _validator = validator;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SkillDto>>> List(CancellationToken cancellationToken)
    {
        return Ok(await _skillService.ListAsync(cancellationToken));
    }

    [HttpPost]
    public async Task<ActionResult<SkillDto>> Create([FromBody] CreateSkillRequest request, CancellationToken cancellationToken)
    {
        var validation = await _validator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            throw new ValidationAppException(
                "Validation failed.",
                validation.Errors.GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
        }

        var skill = await _skillService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(List), new { id = skill.Id }, skill);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await _skillService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
