using Microsoft.Extensions.Options;
using VeterinaryClinic.Api.Application.Appointments;
using VeterinaryClinic.Api.Application.Common;
using VeterinaryClinic.Api.Application.Files;
using VeterinaryClinic.Api.Application.Interfaces.Repositories;
using VeterinaryClinic.Api.Application.Interfaces.Services;
using VeterinaryClinic.Api.Domain;

namespace VeterinaryClinic.Api.Application.Services;

public sealed class FileService(
    IAppointmentRepository appointments,
    IPetRepository pets,
    IFileStorage storage,
    IUnitOfWork unitOfWork,
    IOptions<StorageSettings> settings,
    TimeProvider timeProvider) : IFileService
{
    private static readonly Failure FileNotFound = new(FailureKind.NotFound, "File not found.");

    public async Task<Result<AppointmentDetails>> AttachAsync(
        int appointmentId, string fileName, Stream content, Actor actor, CancellationToken cancellationToken)
    {
        var (type, wrong) = await CheckAsync(content, cancellationToken);
        if (wrong is not null)
        {
            return wrong;
        }

        return await AppointmentChange.RunAsync(appointments, unitOfWork, appointmentId, actor, async appointment =>
        {
            if (!appointment.AcceptsRecords)
            {
                return new Failure(
                    FailureKind.Conflict,
                    "Records can be made from check-in until the appointment is closed or cancelled.");
            }

            // Only the last part of the client's name is kept, and only for display and download.
            var name = Path.GetFileName(fileName.Replace('\\', '/')).Trim();
            appointments.Add(new Attachment
            {
                AppointmentId = appointmentId,
                FileName = name.Length is > 0 and <= 200 ? name : "file" + type!.Value.Extension,
                ContentType = type!.Value.ContentType,
                StoredName = await storage.SaveAsync(content, type.Value.Extension, cancellationToken),
                UploadedAt = timeProvider.GetUtcNow(),
            });
            return null;
        }, cancellationToken);
    }

    public async Task<Result<StoredFile>> OpenAttachmentAsync(
        int appointmentId, int attachmentId, Actor actor, CancellationToken cancellationToken)
    {
        if (await appointments.FindDetailsAsync(appointmentId, cancellationToken) is not { } appointment)
        {
            return FileNotFound;
        }

        if (!await CanViewAsync(appointment.PetId, actor, cancellationToken))
        {
            return AppointmentChange.NotAssigned;
        }

        var attachment = await appointments.FindAttachmentAsync(appointmentId, attachmentId, cancellationToken);
        return attachment is null
            ? FileNotFound
            : Result<StoredFile>.Success(
                new StoredFile(storage.OpenRead(attachment.StoredName), attachment.ContentType, attachment.FileName));
    }

    public async Task<Failure?> AddPhotoAsync(int petId, Stream content, CancellationToken cancellationToken)
    {
        var (type, wrong) = await CheckAsync(content, cancellationToken);
        if (wrong is not null)
        {
            return wrong;
        }

        if (type!.Value.ContentType == FileTypes.Pdf)
        {
            return new Failure(FailureKind.Invalid, "A photo must be a JPEG or PNG image.", "File");
        }

        var pet = await pets.FindAsync(petId, cancellationToken);
        if (pet is null)
        {
            return new Failure(FailureKind.NotFound, "Pet not found.");
        }

        if (pet.ArchivedAt is not null)
        {
            return new Failure(FailureKind.Conflict, "An archived pet cannot be changed. Restore the pet first.");
        }

        pets.AddPhoto(new PetPhoto
        {
            PetId = petId,
            ContentType = type.Value.ContentType,
            StoredName = await storage.SaveAsync(content, type.Value.Extension, cancellationToken),
            UploadedAt = timeProvider.GetUtcNow(),
        });
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return null;
    }

    public async Task<Result<IReadOnlyList<PhotoDetails>>> ListPhotosAsync(
        int petId, Actor actor, CancellationToken cancellationToken) =>
        await CanViewAsync(petId, actor, cancellationToken)
            ? Result<IReadOnlyList<PhotoDetails>>.Success(await pets.ListPhotosAsync(petId, cancellationToken))
            : AppointmentChange.NotAssigned;

    public async Task<Result<StoredFile>> OpenPhotoAsync(
        int petId, int photoId, Actor actor, CancellationToken cancellationToken)
    {
        if (!await CanViewAsync(petId, actor, cancellationToken))
        {
            return AppointmentChange.NotAssigned;
        }

        var photo = await pets.FindPhotoAsync(petId, photoId, cancellationToken);
        return photo is null
            ? FileNotFound
            : Result<StoredFile>.Success(
                new StoredFile(storage.OpenRead(photo.StoredName), photo.ContentType, photo.StoredName));
    }

    private async Task<bool> CanViewAsync(int petId, Actor actor, CancellationToken cancellationToken) =>
        !actor.IsVeterinarian
        || await appointments.IsDoctorOfPetAsync(actor.EmployeeId, petId, cancellationToken);

    private async Task<((string ContentType, string Extension)?, Failure?)> CheckAsync(
        Stream content, CancellationToken cancellationToken)
    {
        if (content.Length > settings.Value.MaxFileBytes)
        {
            return (null, new Failure(
                FailureKind.Invalid,
                $"A file can be at most {settings.Value.MaxFileBytes / 1024 / 1024} MB.",
                "File"));
        }

        var start = new byte[8];
        var read = await content.ReadAtLeastAsync(start, start.Length, false, cancellationToken);
        content.Position = 0;
        return FileTypes.Detect(start.AsSpan(0, read)) is { } type
            ? (type, null)
            : (null, new Failure(FailureKind.Invalid, "Only JPEG, PNG and PDF files are accepted.", "File"));
    }
}
