using RKLSoftware.PlexManagement.Plex;
using Serilog.Events;
using Serilog.Formatting;
using Serilog.Formatting.Display;

namespace RKLSoftware.PlexManagement.Web.Logging;

public sealed class RedactingTextFormatter : ITextFormatter
{
    private readonly MessageTemplateTextFormatter _inner = new(
        "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {Message:lj}{NewLine}{Exception}");

    public void Format(LogEvent logEvent, TextWriter output)
    {
        ArgumentNullException.ThrowIfNull(logEvent);
        ArgumentNullException.ThrowIfNull(output);
        using var buffer = new StringWriter();
        _inner.Format(logEvent, buffer);
        output.Write(PlexLogRedactor.Redact(buffer.ToString()));
    }
}
