using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using RKLSoftware.PlexManagement.Core.Audit;
using RKLSoftware.PlexManagement.Core.Options;

namespace RKLSoftware.PlexManagement.Services.Audit;

public sealed partial class JsonlFileAuditStore : IAuditStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _directory;
    private readonly string _path;

    public JsonlFileAuditStore(IOptions<DataOptions> data, IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(environment);
        var root = data.Value.Root;
        if (string.IsNullOrWhiteSpace(root))
        {
            throw new InvalidOperationException("Data:Root is required.");
        }

        _directory = Path.IsPathRooted(root)
            ? root
            : Path.GetFullPath(Path.Combine(environment.ContentRootPath, root));
        _path = Path.Combine(_directory, "audit.jsonl");
    }

    public async Task EnsureFileAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureFileUnlocked();
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task AppendAsync(DeleteAuditEntry entry, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entry);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureFileUnlocked();
            Prepare(entry);
            var json = JsonSerializer.Serialize(entry, JsonOptions);
            await File.AppendAllTextAsync(_path, json + "\n", Encoding.UTF8, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<(int Total, IReadOnlyList<DeleteAuditEntry> Items)> ListAsync(
        int start, int size, CancellationToken cancellationToken = default)
    {
        start = Math.Max(0, start);
        size = Math.Clamp(size, 1, 100);

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            EnsureFileUnlocked();
            var ordered = await ReadNewestFirstUnlockedAsync(cancellationToken).ConfigureAwait(false);
            var page = ordered.Skip(start).Take(size).ToList();
            return (ordered.Count, page);
        }
        finally
        {
            _gate.Release();
        }
    }

    private void EnsureFileUnlocked()
    {
        Directory.CreateDirectory(_directory);
        if (!File.Exists(_path))
        {
            using var _ = File.Create(_path);
        }
    }

    private async Task<List<DeleteAuditEntry>> ReadNewestFirstUnlockedAsync(CancellationToken cancellationToken)
    {
        var parsed = new List<(int Index, DeleteAuditEntry Entry)>();
        await using var stream = new FileStream(
            _path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 4096, FileOptions.Asynchronous);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var index = 0;
        while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            DeleteAuditEntry? entry;
            try
            {
                entry = JsonSerializer.Deserialize<DeleteAuditEntry>(line, JsonOptions);
            }
            catch (JsonException)
            {
                continue;
            }

            if (entry is null || string.IsNullOrWhiteSpace(entry.Id))
            {
                continue;
            }

            parsed.Add((index, entry));
            index++;
        }

        return parsed
            .OrderByDescending(x => x.Entry.UtcTimestamp)
            .ThenByDescending(x => x.Index)
            .Select(x => x.Entry)
            .ToList();
    }

    private static void Prepare(DeleteAuditEntry entry)
    {
        if (string.IsNullOrWhiteSpace(entry.Id))
        {
            entry.Id = Guid.NewGuid().ToString("D");
        }

        if (entry.UtcTimestamp == default)
        {
            entry.UtcTimestamp = DateTime.UtcNow;
        }
        else if (entry.UtcTimestamp.Kind == DateTimeKind.Unspecified)
        {
            entry.UtcTimestamp = DateTime.SpecifyKind(entry.UtcTimestamp, DateTimeKind.Utc);
        }
        else
        {
            entry.UtcTimestamp = entry.UtcTimestamp.ToUniversalTime();
        }

        entry.ErrorMessage = Sanitize(entry.ErrorMessage);
        entry.Reason = Sanitize(entry.Reason);
        if (entry.FilePaths.Count > 0)
        {
            for (var i = 0; i < entry.FilePaths.Count; i++)
            {
                entry.FilePaths[i] = Sanitize(entry.FilePaths[i]) ?? "";
            }
        }
    }

    private static string? Sanitize(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        var redacted = TokenHeaderRegex().Replace(value, "${prefix}***");
        return QueryTokenRegex().Replace(redacted, "${prefix}***");
    }

    [GeneratedRegex(@"(?i)(?<prefix>X-Plex-Token\s*[=:]\s*)[^\s&""]+")]
    private static partial Regex TokenHeaderRegex();

    [GeneratedRegex(@"(?i)(?<prefix>(?:\?|&)?Token=)[^&\s""]+")]
    private static partial Regex QueryTokenRegex();
}
