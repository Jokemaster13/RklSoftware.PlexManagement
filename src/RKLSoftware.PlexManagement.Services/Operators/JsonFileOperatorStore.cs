using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RKLSoftware.PlexManagement.Core.Operators;
using RKLSoftware.PlexManagement.Core.Options;
using RKLSoftware.PlexManagement.Core.Security;

namespace RKLSoftware.PlexManagement.Services.Operators;

public sealed class JsonFileOperatorStore : IOperatorStore
{
    public const int MaxFailedAttempts = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _directory;
    private readonly string _path;
    private readonly SeedOptions _seed;
    private readonly IPasswordHasher _hasher;
    private readonly ILogger<JsonFileOperatorStore> _logger;

    public JsonFileOperatorStore(
        IOptions<DataOptions> data,
        IOptions<SeedOptions> seed,
        IPasswordHasher hasher,
        IHostEnvironment environment,
        ILogger<JsonFileOperatorStore>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(seed);
        _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
        _seed = seed.Value;
        _logger = logger ?? NullLogger<JsonFileOperatorStore>.Instance;
        var root = data.Value.Root;
        if (string.IsNullOrWhiteSpace(root))
        {
            throw new InvalidOperationException("Data:Root is required.");
        }

        _directory = Path.IsPathRooted(root)
            ? Path.GetFullPath(root)
            : Path.GetFullPath(Path.Combine(environment.ContentRootPath, root));
        _path = Path.Combine(_directory, "users.json");
        _logger.LogInformation("Operator store path {UsersPath}", _path);
    }

    public async Task EnsureSeededAsync(CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(_seed.Password))
        {
            _logger.LogWarning(
                "Seed password is empty; not creating a default operator. users.json exists={Exists} path={UsersPath}",
                File.Exists(_path),
                _path);
            return;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var file = await ReadUnlockedAsync(cancellationToken).ConfigureAwait(false);
            if (file.Users.Count > 0)
            {
                _logger.LogInformation("Using existing operators file {UsersPath} count={Count}", _path, file.Users.Count);
                return;
            }

            file.Users.Add(CreateUser(_seed.Username, _seed.Password, _seed.FullName, _seed.Email));
            await WriteUnlockedAsync(file, cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("Seeded operator {UserName} into {UsersPath}", _seed.Username, _path);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> HasAnyUsersAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var file = await ReadUnlockedAsync(cancellationToken).ConfigureAwait(false);
            return file.Users.Count > 0;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<OperatorUser?> FindByUsernameAsync(string username, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var file = await ReadUnlockedAsync(cancellationToken).ConfigureAwait(false);
            return Find(file, username);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task AddAsync(OperatorUser user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var file = await ReadUnlockedAsync(cancellationToken).ConfigureAwait(false);
            if (Find(file, user.Username) is not null)
            {
                throw new InvalidOperationException($"User '{user.Username}' already exists.");
            }

            file.Users.Add(user);
            await WriteUnlockedAsync(file, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task UpdateAsync(OperatorUser user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var file = await ReadUnlockedAsync(cancellationToken).ConfigureAwait(false);
            var index = file.Users.FindIndex(u => string.Equals(u.Username, user.Username, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
            {
                throw new InvalidOperationException($"User '{user.Username}' was not found.");
            }

            file.Users[index] = user;
            await WriteUnlockedAsync(file, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public OperatorUser CreateUser(string username, string password, string fullName, string email)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(username);
        ArgumentException.ThrowIfNullOrWhiteSpace(password);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        ArgumentException.ThrowIfNullOrWhiteSpace(email);

        if (password.Length < 8)
        {
            throw new ArgumentException("Password must be at least 8 characters.", nameof(password));
        }

        return new OperatorUser
        {
            Username = username.Trim(),
            FullName = fullName.Trim(),
            Email = email.Trim(),
            PasswordHash = _hasher.Hash(password),
            FailedAttempts = 0,
            LockoutUntilUtc = null
        };
    }

    private static OperatorUser? Find(OperatorFile file, string username)
        => file.Users.FirstOrDefault(u => string.Equals(u.Username, username, StringComparison.OrdinalIgnoreCase));

    private async Task<OperatorFile> ReadUnlockedAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_path))
        {
            return new OperatorFile();
        }

        await using var stream = File.OpenRead(_path);
        var file = await JsonSerializer.DeserializeAsync<OperatorFile>(stream, JsonOptions, cancellationToken)
            .ConfigureAwait(false);
        return file ?? new OperatorFile();
    }

    private async Task WriteUnlockedAsync(OperatorFile file, CancellationToken cancellationToken)
    {
        try
        {
            Directory.CreateDirectory(_directory);
            var tmp = _path + ".tmp";
            await using (var stream = File.Create(tmp))
            {
                await JsonSerializer.SerializeAsync(stream, file, JsonOptions, cancellationToken).ConfigureAwait(false);
            }

            if (File.Exists(_path))
            {
                File.Replace(tmp, _path, destinationBackupFileName: null);
            }
            else
            {
                File.Move(tmp, _path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogError(ex, "Failed to write operators file {UsersPath}", _path);
            throw;
        }
    }

    private sealed class OperatorFile
    {
        public List<OperatorUser> Users { get; set; } = [];
    }
}
