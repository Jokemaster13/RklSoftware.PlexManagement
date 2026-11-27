using FluentAssertions;
using RKLSoftware.PlexManagement.Web.Logging;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class LogDirectoryTests
{
    [Fact]
    public void Resolve_uses_content_root_logs_when_writable()
    {
        var root = Path.Combine(Path.GetTempPath(), "plexmgmt-logdir", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var logs = LogDirectory.Resolve(root);
            logs.Should().Be(Path.Combine(root, "logs"));
            Directory.Exists(logs).Should().BeTrue();
            var probe = Path.Combine(logs, "probe.txt");
            File.WriteAllText(probe, "ok");
            File.Exists(probe).Should().BeTrue();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
