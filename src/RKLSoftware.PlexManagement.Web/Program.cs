using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing.Constraints;
using Microsoft.Extensions.Options;
using RKLSoftware.PlexManagement.Core.Audit;
using RKLSoftware.PlexManagement.Core.Media;
using RKLSoftware.PlexManagement.Core.Operators;
using RKLSoftware.PlexManagement.Core.Options;
using RKLSoftware.PlexManagement.Core.Plex;
using RKLSoftware.PlexManagement.Core.Security;
using RKLSoftware.PlexManagement.Plex;
using RKLSoftware.PlexManagement.Services.Audit;
using RKLSoftware.PlexManagement.Services.Media;
using RKLSoftware.PlexManagement.Services.Operators;
using RKLSoftware.PlexManagement.Services.Security;
using RKLSoftware.PlexManagement.Web.Filters;
using RKLSoftware.PlexManagement.Web.Logging;
using RKLSoftware.PlexManagement.Web.Middleware;
using Serilog;
using Serilog.Events;

var builder = WebApplication.CreateBuilder(args);

var logDirectory = LogDirectory.Resolve(builder.Environment.ContentRootPath);
Serilog.Debugging.SelfLog.Enable(Console.Error);
var logFormatter = new RedactingTextFormatter();

builder.Host.UseSerilog((_, services, cfg) =>
    cfg.ReadFrom.Configuration(builder.Configuration)
       .ReadFrom.Services(services)
       .Enrich.FromLogContext()
       .WriteTo.Console(formatter: logFormatter)
       .WriteTo.File(
           formatter: logFormatter,
           path: Path.Combine(logDirectory, "plexmgmt-.log"),
           rollingInterval: RollingInterval.Day,
           retainedFileCountLimit: 14,
           fileSizeLimitBytes: 10 * 1024 * 1024,
           shared: true));

builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add<JsonAntiforgeryFailureFilter>();
})
.AddJsonOptions(options =>
{
    options.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
    options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "RequestVerificationToken";
});

builder.Services.AddOptions<DataOptions>()
    .BindConfiguration(DataOptions.SectionName)
    .Validate(o => !string.IsNullOrWhiteSpace(o.Root), "Data:Root is required.")
    .ValidateOnStart();
builder.Services.AddOptions<SeedOptions>()
    .BindConfiguration(SeedOptions.SectionName);
builder.Services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
builder.Services.AddSingleton<IOperatorStore, JsonFileOperatorStore>();
builder.Services.AddSingleton<IAuditStore, JsonlFileAuditStore>();
builder.Services.AddScoped<IMediaDeleteService, MediaDeleteService>();

builder.Services.AddOptions<FeatureOptions>()
    .BindConfiguration(FeatureOptions.SectionName);
builder.Services.AddOptions<PlexOptions>()
    .BindConfiguration(PlexOptions.SectionName)
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<PlexOptions>, PlexOptionsValidator>();

builder.Services.AddHttpClient<IPlexClient, PlexClient>((sp, client) =>
{
    var opt = sp.GetRequiredService<IOptions<PlexOptions>>().Value;
    if (Uri.TryCreate(opt.BaseUrl, UriKind.Absolute, out var uri))
    {
        client.BaseAddress = PlexUrl.EnsureTrailingSlash(uri);
    }

    client.Timeout = TimeSpan.FromSeconds(Math.Max(1, opt.HttpClientCeilingSeconds));
    client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
})
.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler());

var cookieSecureAlways = builder.Configuration.GetValue("Auth:CookieSecureAlways", false);

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/LogOff";
        options.AccessDeniedPath = "/Account/Login";
        options.Cookie.Name = ".RklPlexMgmt.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.Path = "/";
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = cookieSecureAlways
            ? CookieSecurePolicy.Always
            : CookieSecurePolicy.SameAsRequest;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Events = new CookieAuthenticationEvents
        {
            OnSigningIn = context =>
            {
                AuthLog(context.HttpContext).LogInformation(
                    "Signing in {UserName} scheme={Scheme} https={IsHttps} forwardedProto={ForwardedProto} cookieSecureAlways={CookieSecureAlways}",
                    context.Principal?.Identity?.Name,
                    context.Request.Scheme,
                    context.Request.IsHttps,
                    context.Request.Headers["X-Forwarded-Proto"].ToString(),
                    cookieSecureAlways);
                return Task.CompletedTask;
            },
            OnSignedIn = context =>
            {
                var log = AuthLog(context.HttpContext);
                log.LogInformation(
                    "Signed in {UserName} https={IsHttps} cookieSecureAlways={CookieSecureAlways}",
                    context.Principal?.Identity?.Name,
                    context.Request.IsHttps,
                    cookieSecureAlways);
                if (cookieSecureAlways && !context.Request.IsHttps)
                {
                    log.LogWarning(
                        "Auth cookie is Secure-only but this request is HTTP. The browser will drop the cookie and return to login with no error.");
                }

                return Task.CompletedTask;
            },
            OnRedirectToLogin = context =>
            {
                AuthLog(context.HttpContext).LogWarning(
                    "Unauthenticated {Method} {Path} redirected to login. https={IsHttps} hasAuthCookie={HasAuthCookie} forwardedProto={ForwardedProto}",
                    context.Request.Method,
                    context.Request.Path.Value,
                    context.Request.IsHttps,
                    context.Request.Cookies.ContainsKey(".RklPlexMgmt.Auth"),
                    context.Request.Headers["X-Forwarded-Proto"].ToString());
                return WriteApiAuthJson(context, StatusCodes.Status401Unauthorized, "unauthenticated");
            },
            OnRedirectToAccessDenied = context => WriteApiAuthJson(context, StatusCodes.Status403Forbidden, "forbidden")
        };
    });

static Microsoft.Extensions.Logging.ILogger AuthLog(HttpContext http)
    => http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("RKLSoftware.PlexManagement.Web.Auth");

static Task WriteApiAuthJson(RedirectContext<CookieAuthenticationOptions> context, int status, string error)
{
    if (context.Request.Path.StartsWithSegments("/api"))
    {
        context.Response.StatusCode = status;
        context.Response.Headers.Remove("Location");
        return context.Response.WriteAsJsonAsync(new { error });
    }

    context.Response.Redirect(context.RedirectUri);
    return Task.CompletedTask;
}

builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

builder.Services.AddHsts(options => options.MaxAge = TimeSpan.FromDays(365));

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseSerilogRequestLogging(options =>
{
    options.MessageTemplate = "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0.0000} ms";
    options.GetLevel = (httpContext, _, ex) =>
    {
        if (ex is not null || httpContext.Response.StatusCode >= 500)
        {
            return LogEventLevel.Error;
        }

        if (httpContext.Request.Path.StartsWithSegments("/health"))
        {
            return LogEventLevel.Verbose;
        }

        return httpContext.Response.StatusCode >= 400 ? LogEventLevel.Warning : LogEventLevel.Information;
    };
    options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
    {
        diagnosticContext.Set("RequestId", httpContext.TraceIdentifier);
        var userName = httpContext.User.Identity?.Name;
        if (!string.IsNullOrEmpty(userName))
        {
            diagnosticContext.Set("UserName", userName);
        }
    };
});
app.UseWhen(
    context => !context.Request.Path.StartsWithSegments("/api"),
    branch => branch.UseStatusCodePagesWithReExecute("/Home/Status", "?code={0}"));
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Json(new { status = "ok" }))
    .AllowAnonymous();

app.MapControllerRoute(
    name: "ShowSeason",
    pattern: "Shows/{showKey}/Season/{seasonKey}",
    defaults: new { controller = "Shows", action = "Season" });

const string notReserved = @"^(?i)(?!index$|details$|season$|create$|edit$|delete$)[^/]+$";

app.MapControllerRoute(
    name: "ShowDetails",
    pattern: "Shows/{id}",
    defaults: new { controller = "Shows", action = "Details" },
    constraints: new { id = new RegexRouteConstraint(notReserved) });

app.MapControllerRoute(
    name: "MediaDetails",
    pattern: "Media/{id}",
    defaults: new { controller = "Media", action = "Details" },
    constraints: new { id = new RegexRouteConstraint(notReserved) });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

await using (var scope = app.Services.CreateAsyncScope())
{
    var sp = scope.ServiceProvider;
    await sp.GetRequiredService<IOperatorStore>().EnsureSeededAsync();
    await sp.GetRequiredService<IAuditStore>().EnsureFileAsync();

    var dataRootSetting = sp.GetRequiredService<IOptions<DataOptions>>().Value.Root;
    var dataRoot = Path.IsPathRooted(dataRootSetting)
        ? Path.GetFullPath(dataRootSetting)
        : Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, dataRootSetting));
    var usersPath = Path.Combine(dataRoot, "users.json");
    var hasOperators = await sp.GetRequiredService<IOperatorStore>().HasAnyUsersAsync();
    app.Logger.LogInformation(
        "Startup environment={Environment} contentRoot={ContentRoot} dataRoot={DataRoot} usersFileExists={UsersFileExists} hasOperators={HasOperators} cookieSecureAlways={CookieSecureAlways} httpsRedirection={HttpsRedirection} logDirectory={LogDirectory}",
        app.Environment.EnvironmentName,
        app.Environment.ContentRootPath,
        dataRoot,
        File.Exists(usersPath),
        hasOperators,
        cookieSecureAlways,
        !app.Environment.IsDevelopment(),
        logDirectory);
    if (OperatingSystem.IsWindows()
        && dataRootSetting.Replace('\\', '/').StartsWith("/app/", StringComparison.OrdinalIgnoreCase))
    {
        app.Logger.LogWarning(
            "Data:Root {DataRoot} looks like the Docker path. On IIS set Data__Root to a writable folder.",
            dataRootSetting);
    }

    if (cookieSecureAlways)
    {
        app.Logger.LogInformation(
            "Auth:CookieSecureAlways is true. HTTP IIS bindings will not keep the login cookie.");
    }
}

app.Run();

public partial class Program { }
