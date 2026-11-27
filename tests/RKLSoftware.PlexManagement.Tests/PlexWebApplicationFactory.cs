using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace RKLSoftware.PlexManagement.Tests;

public class PlexWebApplicationFactory : WebApplicationFactory<Program>
{
    public string DataRoot { get; } = Path.Combine(Path.GetTempPath(), "plexmgmt-tests", Guid.NewGuid().ToString("N"));

    public string SeedUsername { get; } = "admin";

    public virtual string SeedPassword { get; } = "TestPass1!";

    public string SeedFullName { get; } = "Test Admin";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Data:Root"] = DataRoot,
                ["Seed:Username"] = SeedUsername,
                ["Seed:Password"] = SeedPassword,
                ["Seed:FullName"] = SeedFullName,
                ["Seed:Email"] = "admin@test.local",
                ["Auth:CookieSecureAlways"] = "false",
                ["Features:EnableDelete"] = "false",
                ["Plex:BaseUrl"] = "",
                ["Plex:Token"] = ""
            });
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && Directory.Exists(DataRoot))
        {
            try
            {
                Directory.Delete(DataRoot, recursive: true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        base.Dispose(disposing);
    }
}

public sealed class UnseededWebApplicationFactory : PlexWebApplicationFactory
{
    public override string SeedPassword { get; } = "";
}
