using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using SmartX.Api.Models;

namespace SmartX.Api.Services;

public sealed class SensorRegistry
{
    private static readonly Regex IdentifierPattern = new("^[A-Za-z0-9:_\\-.]{3,64}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private readonly ConcurrentDictionary<Guid, SensorProfile> _byId = new();
    private readonly ConcurrentDictionary<string, Guid> _byIdentifier = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<SensorProfile> GetAll()
        => _byId.Values.OrderBy(s => s.DisplayName).ToArray();

    public SensorProfile? Get(Guid id)
        => _byId.TryGetValue(id, out var sensor) ? sensor : null;

    public bool TryRegister(SensorRegistrationRequest request, out SensorProfile? sensor, out string? error)
    {
        sensor = null;
        error = Validate(request);
        if (error is not null) return false;

        var normalizedIdentifier = request.UniqueIdentifier.Trim();
        if (_byIdentifier.ContainsKey(normalizedIdentifier))
        {
            error = "A sensor with this MAC address / unique identifier already exists.";
            return false;
        }

        var created = new SensorProfile(
            Guid.NewGuid(),
            normalizedIdentifier,
            request.DisplayName.Trim(),
            request.Location.Trim(),
            request.Category,
            DateTimeOffset.UtcNow,
            null);

        if (!_byId.TryAdd(created.Id, created) || !_byIdentifier.TryAdd(created.UniqueIdentifier, created.Id))
        {
            _byId.TryRemove(created.Id, out _);
            error = "The sensor could not be registered because its identifier is already in use.";
            return false;
        }

        sensor = created;
        return true;
    }

    public bool Touch(Guid id, DateTimeOffset timestamp)
    {
        while (_byId.TryGetValue(id, out var current))
        {
            var updated = current with { LastSeen = timestamp };
            if (_byId.TryUpdate(id, updated, current)) return true;
        }
        return false;
    }

    public int CountConnected(TimeSpan disconnectAfter, DateTimeOffset now)
        => _byId.Values.Count(s => s.Enabled && s.LastSeen.HasValue && now - s.LastSeen.Value <= disconnectAfter);

    public bool Remove(Guid id)
    {
        if (!_byId.TryRemove(id, out var removed)) return false;
        _byIdentifier.TryRemove(removed.UniqueIdentifier, out _);
        return true;
    }

    private static string? Validate(SensorRegistrationRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.UniqueIdentifier) || !IdentifierPattern.IsMatch(request.UniqueIdentifier.Trim()))
            return "Unique identifier must be 3-64 characters and may contain letters, numbers, colon, dash, underscore or dot.";
        if (string.IsNullOrWhiteSpace(request.DisplayName) || request.DisplayName.Trim().Length > 80)
            return "Display name is required and must be 80 characters or fewer.";
        if (string.IsNullOrWhiteSpace(request.Location) || request.Location.Trim().Length > 120)
            return "Deployment location is required and must be 120 characters or fewer.";
        if (!Enum.IsDefined(request.Category))
            return "A valid sensor category is required.";
        return null;
    }
}
