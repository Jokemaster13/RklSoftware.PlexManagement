using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace RKLSoftware.PlexManagement.Tests;

internal static class AuthTestHelpers
{
    public static HttpClient CreateClient(PlexWebApplicationFactory factory)
        => factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    public static async Task LoginAsync(HttpClient client, string username, string password)
    {
        var token = await ReadAntiforgeryAsync(client, "/Account/Login").ConfigureAwait(false);
        using var response = await client.PostAsync("/Account/Login", Form(username, password, token)).ConfigureAwait(false);
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        LocationPath(response).Should().BeOneOf("/", "/Home", "/Home/Index");
    }

    public static string LocationPath(HttpResponseMessage response)
    {
        response.Headers.Location.Should().NotBeNull();
        var loc = response.Headers.Location!;
        if (!loc.IsAbsoluteUri)
        {
            return loc.OriginalString;
        }

        return string.IsNullOrEmpty(loc.Query) ? loc.AbsolutePath : loc.AbsolutePath + loc.Query;
    }

    public static async Task<string> ReadAntiforgeryAsync(HttpClient client, string url)
    {
        using var response = await client.GetAsync(url).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        return ReadRequestVerificationToken(html);
    }

    public static string ReadRequestVerificationToken(string html)
    {
        var named = Regex.Match(html, @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""", RegexOptions.IgnoreCase);
        if (named.Success)
        {
            return named.Groups[1].Value;
        }

        var valued = Regex.Match(html, @"value=""([^""]+)""[^>]*name=""__RequestVerificationToken""", RegexOptions.IgnoreCase);
        if (!valued.Success)
        {
            throw new InvalidOperationException("Anti-forgery token was not found in the page.");
        }

        return valued.Groups[1].Value;
    }

    public static FormUrlEncodedContent Form(string username, string password, string token)
        => new(new Dictionary<string, string>
        {
            ["Username"] = username,
            ["Password"] = password,
            ["__RequestVerificationToken"] = token
        });

    public static async Task<string> ReadErrorAsync(HttpResponseMessage response)
    {
        var payload = await response.Content.ReadFromJsonAsync<JsonElement>().ConfigureAwait(false);
        return payload.GetProperty("error").GetString() ?? "";
    }
}
