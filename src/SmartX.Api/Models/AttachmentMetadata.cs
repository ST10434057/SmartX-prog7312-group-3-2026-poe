namespace SmartX.Api.Models;

public sealed record AttachmentMetadata(
    Guid Id,
    Guid SensorId,
    string OriginalFileName,
    string ContentType,
    long SizeBytes,
    string Kind,
    DateTimeOffset UploadedAt,
    string StorageFileName);
