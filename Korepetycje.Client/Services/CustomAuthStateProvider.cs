using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.JSInterop;

namespace Korepetycje.Client.Services;

public class CustomAuthStateProvider : AuthenticationStateProvider
{
    private readonly IJSRuntime _jsRuntime;
    private ClaimsPrincipal _anonymous = new ClaimsPrincipal(new ClaimsIdentity());

    public CustomAuthStateProvider(IJSRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        try
        {
            // Odczytujemy zapisane dane z localStorage
            var userSessionJson = await _jsRuntime.InvokeAsync<string>("localStorage.getItem", "userSession");

            if (string.IsNullOrWhiteSpace(userSessionJson))
            {
                return new AuthenticationState(_anonymous);
            }

            var session = JsonSerializer.Deserialize<UserSession>(userSessionJson);
            if (session == null)
            {
                return new AuthenticationState(_anonymous);
            }

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, session.UserId),
                new Claim(ClaimTypes.Name, session.Email),
                new Claim(ClaimTypes.Role, session.Role),
                new Claim(ClaimTypes.GivenName, session.FirstName),
                new Claim(ClaimTypes.Surname, session.LastName)
            };

            var identity = new ClaimsIdentity(claims, "CustomAuth");
            return new AuthenticationState(new ClaimsPrincipal(identity));
        }
        catch
        {
            // W razie błędu odczytu z JS (np. podczas prerenderowania) zwracamy stan niezalogowany
            return new AuthenticationState(_anonymous);
        }
    }

    public async Task MarkUserAsAuthenticatedAsync(string email, string role, string userId, string firstName, string lastName)
    {
        var session = new UserSession
        {
            UserId = userId,
            Email = email,
            Role = role,
            FirstName = firstName,
            LastName = lastName
        };

        // Zapisujemy sesję w localStorage przeglądarki
        var sessionJson = JsonSerializer.Serialize(session);
        await _jsRuntime.InvokeVoidAsync("localStorage.setItem", "userSession", sessionJson);

        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, userId),
            new Claim(ClaimTypes.Name, email),
            new Claim(ClaimTypes.Role, role),
            new Claim(ClaimTypes.GivenName, firstName),
            new Claim(ClaimTypes.Surname, lastName)
        };

        var identity = new ClaimsIdentity(claims, "CustomAuth");
        var user = new ClaimsPrincipal(identity);

        NotifyAuthenticationStateChanged(Task.FromResult(new AuthenticationState(user)));
    }

    public async Task MarkUserAsLoggedOutAsync()
    {
        // Czyścimy localStorage przy wylogowaniu
        await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", "userSession");

        NotifyAuthenticationStateChanged(Task.FromResult(new AuthenticationState(_anonymous)));
    }

    public class UserSession
    {
        public string UserId { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
    }
}