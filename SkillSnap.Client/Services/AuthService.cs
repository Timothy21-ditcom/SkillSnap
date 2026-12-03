using System.Net.Http.Json;
using Microsoft.JSInterop;

namespace SkillSnap.Client.Services;

public class AuthService
{
    private readonly HttpClient _httpClient;
    private readonly IJSRuntime _jsRuntime;
    private readonly JwtAuthenticationStateProvider _authenticationStateProvider;

    public AuthService(
        HttpClient httpClient,
        IJSRuntime jsRuntime,
        JwtAuthenticationStateProvider authenticationStateProvider)
    {
        _httpClient = httpClient;
        _jsRuntime = jsRuntime;
        _authenticationStateProvider = authenticationStateProvider;
    }

    public async Task RegisterAsync(string email, string password)
    {
        using var response = await _httpClient.PostAsJsonAsync(
            "api/auth/register",
            new AuthRequest(email, password));
        response.EnsureSuccessStatusCode();
    }

    public async Task LoginAsync(string email, string password)
    {
        using var response = await _httpClient.PostAsJsonAsync(
            "api/auth/login",
            new AuthRequest(email, password));
        response.EnsureSuccessStatusCode();

        var tokenResponse = await response.Content.ReadFromJsonAsync<AuthTokenResponse>()
            ?? throw new InvalidOperationException("The authentication API returned an empty response.");

        await _jsRuntime.InvokeVoidAsync(
            "localStorage.setItem",
            AuthTokenStorage.Key,
            tokenResponse.AccessToken);
        _authenticationStateProvider.NotifyUserAuthenticated(tokenResponse.AccessToken);
    }

    public async Task LogoutAsync()
    {
        await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", AuthTokenStorage.Key);
        _authenticationStateProvider.NotifyUserLoggedOut();
    }

    private sealed record AuthRequest(string Email, string Password);
    private sealed record AuthTokenResponse(string AccessToken, DateTime ExpiresAt);
}
