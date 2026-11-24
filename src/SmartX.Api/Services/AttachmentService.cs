using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using SmartX.Api.Models;
using SmartX.Api.Options;

namespace SmartX.Api.Services;

public sealed class AttachmentService
{
    private static readonly IReadOnlyDictionary<string, string> AllowedFileTypes =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [".txt"] = "text/plain",
            [".log"] = "text/plain",
            [".json"] = "application/json",
            [".yaml"] = "application/yaml",
            [".yml"] = "application/yaml",
            [".cfg"] = "text/plain",
            [".conf"] = "text/plain",
            [".png"] = "image/png",
            [".jpg"] = "image/jpeg",
            [".jpeg"] = "image/jpeg",
            [".webp"] = "image/webp",
            [".pdf"] = "application/pdf"
        };

    private readonly ConcurrentDictionary<Guid, AttachmentMetadata> _metadata = new();
    private readonly string _directory;
    private readonly FileEncryptionService _encryption;
    private readonly long _maxBytes;

    public AttachmentService(IWebHostEnvironment environment, FileEncryptionService encryption, IOptions<SmartXOptions> options)
    {
        _directory = Path.Combine(environment.ContentRootPath, "App_Data", "attachments");
        Directory.CreateDirectory(_directory);
        _encryption = encryption;
        _maxBytes = options.Value.MaxUploadBytes;
    }

    public IReadOnlyList<AttachmentMetadata> ForSensor(Guid sensorId)
        => _metadata.Values.Where(x => x.SensorId == sensorId).OrderByDescending(x => x.UploadedAt).ToArray();

    public AttachmentMetadata? Get(Guid attachmentId)
        => _metadata.TryGetValue(attachmentId, out var value) ? value : null;

    public async Task<(AttachmentMetadata? Metadata, string? Error)> SaveAsync(Guid sensorId, IFormFile file, string kind, CancellationToken cancellationToken)
    {
        if (file.Length <= 0) return (null, "The uploaded file is empty.");
        if (file.Length > _maxBytes) return (null, $"File exceeds the {_maxBytes / 1024 / 1024} MB upload limit.");

        var safeOriginal = Path.GetFileName(file.FileName).Trim();
        if (string.IsNullOrWhiteSpace(safeOriginal)) return (null, "The uploaded file requires a valid filename.");

        var extension = Path.GetExtension(safeOriginal);
        if (!AllowedFileTypes.TryGetValue(extension, out var serverContentType))
            return (null, "This file type is not allowed for Smart-X sensor attachments.");

        kind = (kind ?? "log").Trim().ToLowerInvariant();
        if (kind is not ("configuration" or "photo" or "log"))
            return (null, "Attachment kind must be configuration, photo or log.");

        if (kind == "photo" && !serverContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
            return (null, "Deployment photos must use an allowed image format.");

        var id = Guid.NewGuid();
        var storageFileName = $"{id:N}.smxenc";
        var destination = Path.Combine(_directory, storageFileName);

        try
        {
            await using var source = file.OpenReadStream();
            await _encryption.EncryptToFileAsync(source, destination, cancellationToken);
        }
        catch
        {
            if (File.Exists(destination)) File.Delete(destination);
            throw;
        }

        // Do not trust a browser-provided Content-Type. Derive it from the
        // extension allow-list so a text file cannot be replayed as active HTML.
        var metadata = new AttachmentMetadata(
            id,
            sensorId,
            safeOriginal,
            serverContentType,
            file.Length,
            kind,
            DateTimeOffset.UtcNow,
            storageFileName);

        _metadata[id] = metadata;
        return (metadata, null);
    }

    public async Task<byte[]?> ReadAsync(AttachmentMetadata metadata, CancellationToken cancellationToken)
    {
        var path = Path.Combine(_directory, metadata.StorageFileName);
        if (!File.Exists(path)) return null;
        return await _encryption.DecryptFromFileAsync(path, cancellationToken);
    }
}
