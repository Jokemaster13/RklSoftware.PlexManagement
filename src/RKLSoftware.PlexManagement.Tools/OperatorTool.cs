using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using RKLSoftware.PlexManagement.Core.Operators;
using RKLSoftware.PlexManagement.Core.Options;
using RKLSoftware.PlexManagement.Core.Security;
using RKLSoftware.PlexManagement.Services.Operators;
using RKLSoftware.PlexManagement.Services.Security;

namespace RKLSoftware.PlexManagement.Tools;

public static class OperatorTool
{
    public static Task<int> RunAsync(string[] args) => RunAsync(args, Console.Out, Console.Error);

    public static async Task<int> RunAsync(string[] args, TextWriter stdout, TextWriter stderr)
    {
        if (args.Length == 0 || IsHelp(args[0]))
        {
            WriteUsage(stdout);
            return args.Length == 0 ? 1 : 0;
        }

        var command = args[0];
        if (!string.Equals(command, "add-user", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(command, "reset-password", StringComparison.OrdinalIgnoreCase))
        {
            WriteUsage(stdout);
            return 1;
        }

        try
        {
            var dataRoot = ResolveDataRoot(GetOption(args, "--data-root"));
            var store = CreateStore(dataRoot);
            if (string.Equals(command, "add-user", StringComparison.OrdinalIgnoreCase))
            {
                return await AddUserAsync(args, store, stdout, stderr).ConfigureAwait(false);
            }

            return await ResetPasswordAsync(args, store, stdout, stderr).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            stderr.WriteLine(ex.Message);
            return 1;
        }
    }

    private static async Task<int> AddUserAsync(
        string[] args,
        IOperatorStore store,
        TextWriter stdout,
        TextWriter stderr)
    {
        var username = GetRequired(args, "--user", stderr);
        var password = GetRequired(args, "--password", stderr);
        var fullName = GetRequired(args, "--full-name", stderr);
        var email = GetRequired(args, "--email", stderr);
        if (username is null || password is null || fullName is null || email is null)
        {
            return 1;
        }

        try
        {
            var user = store.CreateUser(username, password, fullName, email);
            await store.AddAsync(user).ConfigureAwait(false);
            stdout.WriteLine($"Added user '{user.Username}'.");
            return 0;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            stderr.WriteLine(ex.Message);
            return 1;
        }
    }

    private static async Task<int> ResetPasswordAsync(
        string[] args,
        IOperatorStore store,
        TextWriter stdout,
        TextWriter stderr)
    {
        var username = GetRequired(args, "--user", stderr);
        var password = GetRequired(args, "--password", stderr);
        if (username is null || password is null)
        {
            return 1;
        }

        if (password.Length < 8)
        {
            stderr.WriteLine("Password must be at least 8 characters.");
            return 1;
        }

        var user = await store.FindByUsernameAsync(username).ConfigureAwait(false);
        if (user is null)
        {
            stderr.WriteLine($"User '{username}' was not found.");
            return 1;
        }

        var hasher = new Pbkdf2PasswordHasher();
        user.PasswordHash = hasher.Hash(password);
        user.FailedAttempts = 0;
        user.LockoutUntilUtc = null;
        await store.UpdateAsync(user).ConfigureAwait(false);
        stdout.WriteLine($"Reset password for '{user.Username}'.");
        return 0;
    }

    internal static string ResolveDataRoot(string? explicitRoot)
    {
        if (!string.IsNullOrWhiteSpace(explicitRoot))
        {
            return Path.GetFullPath(explicitRoot);
        }

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var nested = Path.Combine(dir.FullName, "src", "RKLSoftware.PlexManagement.Web", "RKLSoftware.PlexManagement.Web.csproj");
            if (File.Exists(nested))
            {
                return Path.Combine(dir.FullName, "src", "RKLSoftware.PlexManagement.Web", "data");
            }

            var sibling = Path.Combine(dir.FullName, "RKLSoftware.PlexManagement.Web", "RKLSoftware.PlexManagement.Web.csproj");
            if (File.Exists(sibling))
            {
                return Path.Combine(dir.FullName, "RKLSoftware.PlexManagement.Web", "data");
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not find the Web project data directory. Pass --data-root.");
    }

    private static IOperatorStore CreateStore(string dataRoot)
    {
        IPasswordHasher hasher = new Pbkdf2PasswordHasher();
        return new JsonFileOperatorStore(
            Options.Create(new DataOptions { Root = dataRoot }),
            Options.Create(new SeedOptions()),
            hasher,
            new ToolsHostEnvironment());
    }

    private static string? GetRequired(string[] args, string name, TextWriter stderr)
    {
        var value = GetOption(args, name);
        if (!string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        stderr.WriteLine($"Missing {name}.");
        return null;
    }

    private static string? GetOption(string[] args, string name)
    {
        for (var i = 1; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }

        return null;
    }

    private static bool IsHelp(string value)
        => value is "-h" or "--help" or "help" or "/?";

    private static void WriteUsage(TextWriter writer)
    {
        writer.WriteLine("PlexManagement.Tools");
        writer.WriteLine("  add-user --user <name> --password <pwd> --full-name <name> --email <email> [--data-root <path>]");
        writer.WriteLine("  reset-password --user <name> --password <pwd> [--data-root <path>]");
        writer.WriteLine("Passwords are hashed before they are written to users.json. Do not paste plaintext into that file.");
    }

    private sealed class ToolsHostEnvironment : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "PlexManagement.Tools";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
