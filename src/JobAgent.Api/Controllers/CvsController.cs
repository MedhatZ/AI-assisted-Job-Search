using JobAgent.Application.DTOs;
using JobAgent.Application.Services;
using Microsoft.AspNetCore.Mvc;

namespace JobAgent.Api.Controllers;

[ApiController]
[Route("api/cvs")]
public sealed class CvsController : ControllerBase
{
    private readonly ICvService _cvService;

    public CvsController(ICvService cvService)
    {
        _cvService = cvService;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CvDto>>> List(CancellationToken cancellationToken)
    {
        return Ok(await _cvService.ListAsync(cancellationToken));
    }

    [HttpPost]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<ActionResult<CvDto>> Upload(IFormFile file, CancellationToken cancellationToken)
    {
        if (file is null || file.Length == 0)
        {
            return BadRequest(new { message = "A CV file is required." });
        }

        await using var stream = file.OpenReadStream();
        var result = await _cvService.UploadAsync(stream, file.FileName, file.ContentType, file.Length, cancellationToken);
        return CreatedAtAction(nameof(List), new { id = result.Id }, result);
    }

    [HttpPost("{id:guid}/primary")]
    public async Task<IActionResult> SetPrimary(Guid id, CancellationToken cancellationToken)
    {
        await _cvService.SetPrimaryAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await _cvService.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
