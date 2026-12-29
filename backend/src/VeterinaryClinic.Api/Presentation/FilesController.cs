using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinaryClinic.Api.Application.Appointments;
using VeterinaryClinic.Api.Application.Files;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Domain;
using VeterinaryClinic.Api.Presentation.Security;

namespace VeterinaryClinic.Api.Presentation;

[ApiController]
[Route("api")]
[Authorize(Roles = Roles.Administrator + "," + Roles.Veterinarian)]
public sealed class FilesController(IFileService files) : ControllerBase
{
    // Above the configured file limit, which gives the clearer message.
    private const long RequestLimit = 20 * 1024 * 1024;

    [HttpPost("appointments/{id:int}/attachments")]
    [RequestSizeLimit(RequestLimit)]
    public async Task<ActionResult<AppointmentDetails>> AttachAsync(
        int id, [Required] IFormFile file, CancellationToken cancellationToken)
    {
        await using var content = file.OpenReadStream();
        return this.Respond(await files.AttachAsync(id, file.FileName, content, User.ToActor(), cancellationToken));
    }

    [HttpGet("appointments/{id:int}/attachments/{attachmentId:int}")]
    public async Task<IActionResult> DownloadAsync(int id, int attachmentId, CancellationToken cancellationToken)
    {
        var result = await files.OpenAttachmentAsync(id, attachmentId, User.ToActor(), cancellationToken);
        if (result.Failure is { } failure)
        {
            return this.Refused(failure);
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        return File(result.Value!.Content, result.Value.ContentType, result.Value.FileName);
    }

    [HttpPost("pets/{id:int}/photos")]
    [Authorize(Roles = Roles.Administrator)]
    [RequestSizeLimit(RequestLimit)]
    public async Task<IActionResult> AddPhotoAsync(
        int id, [Required] IFormFile file, CancellationToken cancellationToken)
    {
        await using var content = file.OpenReadStream();
        var failure = await files.AddPhotoAsync(id, content, cancellationToken);
        return failure is null ? NoContent() : this.Refused(failure);
    }

    [HttpGet("pets/{id:int}/photos")]
    public async Task<ActionResult<IReadOnlyList<PhotoDetails>>> ListPhotosAsync(
        int id, CancellationToken cancellationToken)
    {
        var result = await files.ListPhotosAsync(id, User.ToActor(), cancellationToken);
        return result.Failure is { } failure ? this.Refused(failure) : Ok(result.Value);
    }

    [HttpGet("pets/{id:int}/photos/{photoId:int}")]
    public async Task<IActionResult> PhotoAsync(int id, int photoId, CancellationToken cancellationToken)
    {
        var result = await files.OpenPhotoAsync(id, photoId, User.ToActor(), cancellationToken);
        if (result.Failure is { } failure)
        {
            return this.Refused(failure);
        }

        Response.Headers.XContentTypeOptions = "nosniff";
        return File(result.Value!.Content, result.Value.ContentType);
    }
}
