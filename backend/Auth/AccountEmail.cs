using System.Net.Http.Headers;
using SchoolPro.Api.Models;

namespace SchoolPro.Api.Auth;

public sealed class AccountEmail(HttpClient client, IConfiguration configuration, IWebHostEnvironment environment)
{
    private readonly GmailAccountEmail? gmail = environment.IsDevelopment()
        ? GmailAccountEmail.Load(configuration["Email:GmailCredentialsPath"])
        : null;

    public bool Enabled => gmail is not null ||
        !string.IsNullOrWhiteSpace(configuration["Email:ResendApiKey"]) &&
        !string.IsNullOrWhiteSpace(configuration["Email:From"]);

    public string? SetupLink(School school, string invite)
    {
        string? host = school.Hostname;
        if (host is null && configuration["Email:SchoolRootDomain"] is { Length: > 0 } root)
            host = $"{school.Slug}.{root.Trim().TrimStart('.')}";
        if (host is not null) return $"https://{host}/password?invite={Uri.EscapeDataString(invite)}";

        var developmentOrigin = configuration["Email:DevelopmentPortalOrigin"];
        if (!environment.IsDevelopment() || !Uri.TryCreate(developmentOrigin, UriKind.Absolute, out var origin) ||
            !origin.IsLoopback || origin.Scheme is not ("http" or "https")) return null;
        return $"{origin.GetLeftPart(UriPartial.Authority)}/password?school={Uri.EscapeDataString(school.Slug)}&invite={Uri.EscapeDataString(invite)}";
    }

    public Task<bool> SendInvitation(School school, string address, UserRole role, string link, CancellationToken ct) =>
        Send(address, $"Set up your {school.Name} account",
            $"You have been invited to {school.Name} on SchoolPro as {role}. Set your password here within 24 hours: {link}", ct);

    public async Task<bool> Send(string address, string subject, string body, CancellationToken ct)
    {
        if (!Enabled) return false;
        try
        {
            if (gmail is not null) return await gmail.Send(client, address, subject, body, ct);
            using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.resend.com/emails");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", configuration["Email:ResendApiKey"]);
            request.Content = JsonContent.Create(new { from = configuration["Email:From"], to = new[] { address }, subject, text = body });
            using var response = await client.SendAsync(request, ct);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException) { return false; }
        catch (System.Text.Json.JsonException) { return false; }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return false; }
    }
}
