using Microsoft.Extensions.Options;
using VeterinaryClinic.Api.Application.Files;
using VeterinaryClinic.Api.Application.Interfaces.Repositories;

namespace VeterinaryClinic.Api.Infrastructure.Repositories;

public sealed class FileStorage(IOptions<StorageSettings> settings, IHostEnvironment environment) : IFileStorage
{
    private string Folder => Path.GetFullPath(settings.Value.Path, environment.ContentRootPath);

    public async Task<string> SaveAsync(Stream content, string extension, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Folder);
        var name = $"{Guid.NewGuid():N}{extension}";
        await using var file = new FileStream(Path.Combine(Folder, name), FileMode.CreateNew);
        await content.CopyToAsync(file, cancellationToken);
        return name;
    }

    // Stored names come from this class; taking the file name alone keeps any path out.
    public Stream OpenRead(string storedName) => File.OpenRead(Path.Combine(Folder, Path.GetFileName(storedName)));
}
