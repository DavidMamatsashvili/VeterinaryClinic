using VeterinaryClinic.Api.Application.Appointments;
using VeterinaryClinic.Api.Application.Common;
using VeterinaryClinic.Api.Application.Files;

namespace VeterinaryClinic.Api.Application.Interfaces.Services;

/// <summary>Attachments of visits and photos of pets. Content must be seekable.</summary>
public interface IFileService
{
    /// <summary>JPEG, PNG or PDF, while the appointment is neither closed nor cancelled.</summary>
    Task<Result<AppointmentDetails>> AttachAsync(
        int appointmentId, string fileName, Stream content, Actor actor, CancellationToken cancellationToken);

    Task<Result<StoredFile>> OpenAttachmentAsync(
        int appointmentId, int attachmentId, Actor actor, CancellationToken cancellationToken);

    /// <summary>JPEG or PNG. A pet may have several.</summary>
    Task<Failure?> AddPhotoAsync(int petId, Stream content, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<PhotoDetails>>> ListPhotosAsync(
        int petId, Actor actor, CancellationToken cancellationToken);

    Task<Result<StoredFile>> OpenPhotoAsync(
        int petId, int photoId, Actor actor, CancellationToken cancellationToken);
}
