using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace CaptainStorage.App.Services;

/// <summary>A message for the user when a report could not be sent.</summary>
public sealed class RelayException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>
/// The Pixel Posse relay (a small Cloudflare Worker that the Settings Sensei project runs). It puts a report into a
/// private inbox. The program talks only to the relay, and only when the user clicks Send while it is Online.
/// The relay does not keep the sender's internet address.
/// </summary>
public static class Relay
{
    public const string BaseUrl = "https://sensei-relay.quiet-lantern-b36d.workers.dev";

    /// <summary>The name of this program at the relay (its inbox is "captain-storage-inbox").</summary>
    public const string AppName = "captain-storage";

    internal static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("CaptainStorage/" + AppData.Version.Split('-')[0]);
        client.DefaultRequestHeaders.Add("X-Pixel-Posse", AppName);
        return client;
    }

    /// <summary>Sends a bug report ("report") or a feature request ("idea").</summary>
    public static async Task SendAsync(string kind, string title, string text)
    {
        if (Network.WhyOffline is { } why) throw new RelayException(why);
        var body = JsonSerializer.Serialize(new { title, text, version = AppData.Version });
        try
        {
            using var content = new StringContent(body, Encoding.UTF8, "application/json");
            using var response = await Http.PostAsync($"{BaseUrl}/app/{AppName}/{kind}", content);
            if (!response.IsSuccessStatusCode) throw new RelayException(Message(response.StatusCode));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new RelayException("The relay did not answer. Check your internet connection and try again.", ex);
        }
    }

    private static string Message(HttpStatusCode status) => status switch
    {
        HttpStatusCode.TooManyRequests => "Too many messages in a short time. Wait a minute and try again.",
        HttpStatusCode.ServiceUnavailable => "The inbox for Captain Storage is not open yet. Click Copy text and send it another way.",
        HttpStatusCode.NotFound => "The relay does not know Captain Storage yet. Click Copy text and send it another way.",
        _ => "The relay had a problem. Try again later.",
    };
}
