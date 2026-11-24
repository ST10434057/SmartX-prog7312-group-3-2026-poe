namespace SmartX.Api.Models;

public sealed record SensorProfile(
    Guid Id,
    string UniqueIdentifier,
    string DisplayName,
    string Location,
    SensorCategory Category,
    DateTimeOffset RegisteredAt,
    DateTimeOffset? LastSeen,
    bool Enabled = true);

public sealed record SensorRegistrationRequest(
    string UniqueIdentifier,
    string DisplayName,
    string Location,
    SensorCategory Category);
