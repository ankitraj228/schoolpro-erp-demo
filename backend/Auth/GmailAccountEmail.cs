using System.Net.Http.Headers;
using System.Net.Mail;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.WebUtilities;

namespace SchoolPro.Api.Auth;

internal sealed record GmailAccountEmail(
    [property: JsonPropertyName("client_id")] string ClientId,
    [property: JsonPropertyName("client_secret")] string ClientSecret,
    [property: JsonPropertyName("refresh_token")] string RefreshToken,
    [property: JsonPropertyName("from")] string From)
{
    public static GmailAccountEmail? Load(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        try
        {
            var account = JsonSerializer.Deserialize<GmailAccountEmail>(File.ReadAllText(path));
            return account is { ClientId.Length: > 0, ClientSecret.Length: > 0, RefreshToken.Length: > 0, From.Length: > 0 } &&
                MailAddress.TryCreate(account.From, out _) ? account : null;
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        catch (JsonException) { return null; }
    }

    public async Task<bool> Send(HttpClient client, string address, string subject, string body, CancellationToken ct)
    {
        using var authorization = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = ClientId,
            ["client_secret"] = ClientSecret,
            ["refresh_token"] = RefreshToken,
            ["grant_type"] = "refresh_token"
        });
        using var token = await client.PostAsync("https://oauth2.googleapis.com/token", authorization, ct);
        if (!token.IsSuccessStatusCode) return false;
        using var content = JsonDocument.Parse(await token.Content.ReadAsStreamAsync(ct));
        if (!content.RootElement.TryGetProperty("access_token", out var accessToken) ||
            accessToken.GetString() is not { Length: > 0 } bearer) return false;

        var from = new MailAddress(From).Address;
        var to = new MailAddress(address).Address;
        var encodedSubject = Convert.ToBase64String(Encoding.UTF8.GetBytes(subject));
        var encodedBody = Convert.ToBase64String(Encoding.UTF8.GetBytes(body), Base64FormattingOptions.InsertLineBreaks);
        var message = $"From: SchoolPro <{from}>\r\nTo: <{to}>\r\nSubject: =?UTF-8?B?{encodedSubject}?=\r\n" +
            $"MIME-Version: 1.0\r\nContent-Type: text/plain; charset=utf-8\r\nContent-Transfer-Encoding: base64\r\n\r\n{encodedBody}\r\n";
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://gmail.googleapis.com/gmail/v1/users/me/messages/send");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        request.Content = JsonContent.Create(new { raw = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(message)) });
        using var response = await client.SendAsync(request, ct);
        return response.IsSuccessStatusCode;
    }
}
