using Microsoft.Extensions.Options;

namespace RKLSoftware.PlexManagement.Core.Options;

public sealed class PlexOptionsValidator : IValidateOptions<PlexOptions>
{
    public ValidateOptionsResult Validate(string? name, PlexOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (string.IsNullOrWhiteSpace(options.BaseUrl))
        {
            return ValidateOptionsResult.Success;
        }

        if (!Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || !string.IsNullOrEmpty(uri.UserInfo)
            || uri.AbsolutePath is not ("/" or ""))
        {
            return ValidateOptionsResult.Fail(
                "Plex:BaseUrl must be an absolute http or https URI with no userinfo and no path other than '/'.");
        }

        if (uri.Host.Contains("plex.direct", StringComparison.OrdinalIgnoreCase))
        {
            return ValidateOptionsResult.Fail(
                "Plex:BaseUrl must not use plex.direct hosts. Use http://ip-or-hostname:32400.");
        }

        return ValidateOptionsResult.Success;
    }
}
