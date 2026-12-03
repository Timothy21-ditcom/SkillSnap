using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.JSInterop;

namespace SkillSnap.Client.Services;

public class JwtAuthenticationStateProvider : AuthenticationStateProvider
{
    private static readonly ClaimsPrincipal Anonymous = new(new ClaimsIdentity());
    private readonly IJSRuntime _jsRuntime;
    private ClaimsPrincipal _currentUser = Anonymous;
    private bool _initialized;

    public JwtAuthenticationStateProvider(IJSRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        if (!_initialized)
        {
            var token = await _jsRuntime.InvokeAsync<string?>(
                "localStorage.getItem",
                AuthTokenStorage.Key);

            _currentUser = TryCreatePrincipal(token) ?? Anonymous;
            if (!string.IsNullOrWhiteSpace(token) && ReferenceEquals(_currentUser, Anonymous))
            {
                await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", AuthTokenStorage.Key);
            }

            _initialized = true;
        }

        return new AuthenticationState(_currentUser);
    }

    public void NotifyUserAuthenticated(string token)
    {
        _currentUser = TryCreatePrincipal(token) ?? Anonymous;
        _initialized = true;
        NotifyAuthenticationStateChanged(Task.FromResult(new AuthenticationState(_currentUser)));
    }

    public void NotifyUserLoggedOut()
    {
        _currentUser = Anonymous;
        _initialized = true;
        NotifyAuthenticationStateChanged(Task.FromResult(new AuthenticationState(Anonymous)));
    }

    private static ClaimsPrincipal? TryCreatePrincipal(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var parts = token.Split('.');
        if (parts.Length != 3)
        {
            return null;
        }

        try
        {
            var payload = parts[1].Replace('-', '+').Replace('_', '/');
            payload = payload.PadRight(payload.Length + ((4 - payload.Length % 4) % 4), '=');
            using var document = JsonDocument.Parse(Convert.FromBase64String(payload));
            var root = document.RootElement;

            if (root.TryGetProperty("exp", out var expiration)
                && expiration.TryGetInt64(out var expiresAt)
                && expiresAt <= DateTimeOffset.UtcNow.ToUnixTimeSeconds())
            {
                return null;
            }

            var claims = new List<Claim>();
            AddStringClaim(root, claims, ClaimTypes.NameIdentifier, "nameid", "sub");
            AddStringClaim(root, claims, ClaimTypes.Name, "name", "unique_name", ClaimTypes.Name);
            AddStringClaim(root, claims, ClaimTypes.Email, "email", ClaimTypes.Email);
            AddRoleClaims(root, claims, "role", "roles", ClaimTypes.Role);

            return new ClaimsPrincipal(
                new ClaimsIdentity(claims, "Bearer", ClaimTypes.Name, ClaimTypes.Role));
        }
        catch (FormatException)
        {
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static void AddStringClaim(
        JsonElement payload,
        ICollection<Claim> claims,
        string claimType,
        params string[] propertyNames)
    {
        foreach (var propertyName in propertyNames)
        {
            if (payload.TryGetProperty(propertyName, out var value)
                && value.ValueKind == JsonValueKind.String
                && !string.IsNullOrWhiteSpace(value.GetString()))
            {
                claims.Add(new Claim(claimType, value.GetString()!));
                return;
            }
        }
    }

    private static void AddRoleClaims(
        JsonElement payload,
        ICollection<Claim> claims,
        params string[] propertyNames)
    {
        foreach (var propertyName in propertyNames)
        {
            if (!payload.TryGetProperty(propertyName, out var value))
            {
                continue;
            }

            if (value.ValueKind == JsonValueKind.String)
            {
                claims.Add(new Claim(ClaimTypes.Role, value.GetString()!));
            }
            else if (value.ValueKind == JsonValueKind.Array)
            {
                foreach (var role in value.EnumerateArray())
                {
                    if (role.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(role.GetString()))
                    {
                        claims.Add(new Claim(ClaimTypes.Role, role.GetString()!));
                    }
                }
            }
        }
    }
}
