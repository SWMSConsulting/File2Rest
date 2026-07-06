using System.Net.Http.Headers;
using System.Text;
using FileWatcherService.Models;

namespace FileWatcherService.Services;

/// <summary>
/// Applies authentication headers to an HttpClient based on the configured AuthMode.
/// </summary>
public static class AuthHandler
{
    public static void ApplyAuth(HttpClient client, AppSettings settings)
    {
        switch (settings.AuthMode)
        {
            case AuthMode.ApiKey:
                client.DefaultRequestHeaders.Add(settings.ApiKeyName, settings.ApiKey);
                break;

            case AuthMode.Header:
                if (!string.IsNullOrEmpty(settings.CustomHeaderName))
                    client.DefaultRequestHeaders.Add(settings.CustomHeaderName, settings.CustomHeaderValue);
                break;

            case AuthMode.Basic:
                var credential = Convert.ToBase64String(
                    Encoding.UTF8.GetBytes($"{settings.BasicUsername}:{settings.BasicPassword}"));
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", credential);
                break;

            case AuthMode.None:
            default:
                // No authentication
                break;
        }
    }
}