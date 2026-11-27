using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using RKLSoftware.PlexManagement.Core.Options;
using Xunit;

namespace RKLSoftware.PlexManagement.Tests;

public sealed class PlexOptionsValidatorTests
{
    [Fact]
    public void Empty_base_url_is_allowed()
    {
        var validator = new PlexOptionsValidator();
        validator.Validate(null, new PlexOptions { BaseUrl = "" }).Succeeded.Should().BeTrue();
    }

    [Fact]
    public void Local_http_url_is_allowed()
    {
        var validator = new PlexOptionsValidator();
        validator.Validate(null, new PlexOptions { BaseUrl = "http://127.0.0.1:32400" }).Succeeded.Should().BeTrue();
        validator.Validate(null, new PlexOptions { BaseUrl = "http://nas.local:32400/" }).Succeeded.Should().BeTrue();
    }

    [Fact]
    public void Plex_direct_host_fails_validation()
    {
        var validator = new PlexOptionsValidator();
        var result = validator.Validate(null, new PlexOptions { BaseUrl = "https://1-2-3.plex.direct:32400" });
        result.Failed.Should().BeTrue();
        result.FailureMessage.Should().Contain("plex.direct");
        result.FailureMessage.Should().Contain("http://ip-or-hostname:32400");
    }

    [Fact]
    public void ValidateOnStart_throws_for_plex_direct()
    {
        var services = new ServiceCollection();
        services.AddOptions<PlexOptions>()
            .Configure(o => o.BaseUrl = "https://abc.plex.direct:32400")
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<PlexOptions>, PlexOptionsValidator>();
        using var provider = services.BuildServiceProvider();
        var act = () => _ = provider.GetRequiredService<IOptions<PlexOptions>>().Value;
        act.Should().Throw<OptionsValidationException>().WithMessage("*plex.direct*");
    }
}
