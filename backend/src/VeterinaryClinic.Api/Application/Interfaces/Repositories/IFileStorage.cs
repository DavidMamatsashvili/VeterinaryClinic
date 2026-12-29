namespace VeterinaryClinic.Api.Application.Interfaces.Repositories;

/// <summary>Uploaded files, kept under names the server chooses.</summary>
public interface IFileStorage
{
    /// <returns>The stored name.</returns>
    Task<string> SaveAsync(Stream content, string extension, CancellationToken cancellationToken);

    Stream OpenRead(string storedName);
}
