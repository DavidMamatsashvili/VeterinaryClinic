namespace VeterinaryClinic.Api.Application.Files;

/// <summary>The "Storage" configuration section.</summary>
public sealed class StorageSettings
{
    public const string SectionName = "Storage";

    /// <summary>Folder for uploaded files; a relative path is under the application's folder.</summary>
    public string Path { get; set; } = "App_Data/files";

    public long MaxFileBytes { get; set; } = 10 * 1024 * 1024;
}

public sealed record StoredFile(Stream Content, string ContentType, string FileName);

public sealed record PhotoDetails(int Id, DateTimeOffset UploadedAt);

/// <summary>Decides the type from the content, never from what the client claims.</summary>
public static class FileTypes
{
    public const string Pdf = "application/pdf";

    public static (string ContentType, string Extension)? Detect(ReadOnlySpan<byte> start)
    {
        if (start.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
        {
            return ("image/jpeg", ".jpg");
        }

        if (start.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
        {
            return ("image/png", ".png");
        }

        return start.StartsWith("%PDF-"u8) ? (Pdf, ".pdf") : null;
    }
}
