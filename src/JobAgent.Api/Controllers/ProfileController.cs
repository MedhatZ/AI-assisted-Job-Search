using FluentValidation;
using JobAgent.Application.Common;
using JobAgent.Application.DTOs;
using JobAgent.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace JobAgent.Api.Controllers;

[ApiController]
[Route("api/profile")]
public sealed class ProfileController : ControllerBase
{
    private readonly IProfileService _profileService;
    private readonly IValidator<UpsertCandidateProfileRequest> _upsertValidator;
    private readonly IValidator<SetCandidateSkillsRequest> _skillsValidator;

    public ProfileController(
        IProfileService profileService,
        IValidator<UpsertCandidateProfileRequest> upsertValidator,
        IValidator<SetCandidateSkillsRequest> skillsValidator)
    {
        _profileService = profileService;
        _upsertValidator = upsertValidator;
        _skillsValidator = skillsValidator;
    }

    [HttpGet]
    public async Task<ActionResult<CandidateProfileDto>> Get(CancellationToken cancellationToken)
    {
        var profile = await _profileService.GetAsync(cancellationToken);
        return profile is null ? NotFound() : Ok(profile);
    }

    [HttpPut]
    public async Task<ActionResult<CandidateProfileDto>> Upsert(
        [FromBody] UpsertCandidateProfileRequest request,
        CancellationToken cancellationToken)
    {
        await ValidateAsync(_upsertValidator, request, cancellationToken);
        var result = await _profileService.UpsertAsync(request, cancellationToken);
        return Ok(result);
    }

    [HttpPut("skills")]
    public async Task<ActionResult<CandidateProfileDto>> SetSkills(
        [FromBody] SetCandidateSkillsRequest request,
        CancellationToken cancellationToken)
    {
        await ValidateAsync(_skillsValidator, request, cancellationToken);
        var result = await _profileService.SetSkillsAsync(request, cancellationToken);
        return Ok(result);
    }

    private static async Task ValidateAsync<T>(IValidator<T> validator, T request, CancellationToken cancellationToken)
    {
        var result = await validator.ValidateAsync(request, cancellationToken);
        if (!result.IsValid)
        {
            throw new ValidationAppException(
                "Validation failed.",
                result.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray()));
        }
    }
}
