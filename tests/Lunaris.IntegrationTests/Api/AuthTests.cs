using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Lunaris.Api.Features.Auth;
using Lunaris.Domain.Accounts;
using Microsoft.EntityFrameworkCore;

namespace Lunaris.IntegrationTests.Api;

public sealed class AuthTests(SqlServerFixture sql) : ApiTestBase(sql)
{
    private const string Password = "correct-horse-battery";

    [Fact]
    public async Task Registered_customer_can_call_protected_endpoints()
    {
        var (client, auth) = await NewCustomerAsync("Ana@Example.com");

        var me = await client.GetFromJsonAsync<UserResponse>("/api/auth/me", Json);

        Assert.Equal("ana@example.com", me!.Email);
        Assert.Equal(UserRole.Customer, me.Role);
        Assert.Equal(auth.User.Id, me.Id);
    }

    [Fact]
    public async Task Password_is_stored_hashed()
    {
        var (_, auth) = await NewCustomerAsync();

        await using var db = await NewDbAsync();
        var hash = await db.Users.Where(u => u.Id == auth.User.Id).Select(u => u.PasswordHash).SingleAsync();
        Assert.DoesNotContain(Password, hash, StringComparison.Ordinal);
        Assert.True(hash.Length > 60);
    }

    [Fact]
    public async Task Email_can_only_be_registered_once_ignoring_case()
    {
        await NewCustomerAsync("dup@example.com");

        var response = await NewClient().PostAsJsonAsync("/api/auth/register", new RegisterRequest("DUP@example.com", Password));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory]
    [InlineData("not-an-email", Password)]
    [InlineData("short@example.com", "short")]
    public async Task Invalid_registration_is_rejected(string email, string password)
    {
        var response = await NewClient().PostAsJsonAsync("/api/auth/register", new RegisterRequest(email, password));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_get_the_same_answer()
    {
        await NewCustomerAsync("known@example.com");
        var client = NewClient();

        var wrongPassword = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("known@example.com", "wrong-password-123"));
        var unknownEmail = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("nobody@example.com", Password));

        Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        var a = await ReadJsonAsync(wrongPassword);
        var b = await ReadJsonAsync(unknownEmail);
        Assert.Equal(a.GetProperty("title").GetString(), b.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Protected_endpoints_require_a_token()
    {
        var response = await NewClient().GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Logout_invalidates_the_access_token_immediately()
    {
        var (client, _) = await NewCustomerAsync();

        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync("/api/auth/logout", null)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/api/auth/refresh", null)).StatusCode);
    }

    [Fact]
    public async Task Refresh_rotates_the_token_and_reusing_an_old_one_ends_the_session()
    {
        var client = NewClient(handleCookies: false);
        await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest("rotate@example.com", Password));
        var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("rotate@example.com", Password));
        var firstToken = RefreshCookie(login);

        var refreshed = await RefreshAsync(client, firstToken);
        Assert.Equal(HttpStatusCode.OK, refreshed.StatusCode);
        var secondToken = RefreshCookie(refreshed);
        Assert.NotEqual(firstToken, secondToken);
        var auth = (await refreshed.Content.ReadFromJsonAsync<AuthResponse>(Json))!;

        // Someone replays the first token (e.g. it was stolen).
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(client, firstToken)).StatusCode);

        // The whole session is gone, including for the legitimate holder.
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(client, secondToken)).StatusCode);
        using var me = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        me.Headers.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.SendAsync(me)).StatusCode);
    }

    [Fact]
    public async Task Refresh_cookie_is_http_only_secure_and_strict()
    {
        var response = await NewClient().PostAsJsonAsync("/api/auth/register", new RegisterRequest("cookie@example.com", Password));

        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(AuthEndpoints.RefreshCookie, StringComparison.Ordinal));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/api/auth", cookie, StringComparison.OrdinalIgnoreCase);
    }

    private static Task<HttpResponseMessage> RefreshAsync(HttpClient client, string refreshToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        request.Headers.Add("Cookie", $"{AuthEndpoints.RefreshCookie}={refreshToken}");
        return client.SendAsync(request);
    }

    private static string RefreshCookie(HttpResponseMessage response)
    {
        var header = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(AuthEndpoints.RefreshCookie + "=", StringComparison.Ordinal));
        return header.Split(';')[0][(AuthEndpoints.RefreshCookie.Length + 1)..];
    }
}
