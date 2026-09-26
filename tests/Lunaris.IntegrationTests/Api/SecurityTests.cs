using System.Net;
using System.Net.Http.Json;
using Lunaris.Api.Features.Auth;

namespace Lunaris.IntegrationTests.Api;

public sealed class SecurityTests(SqlServerFixture sql) : ApiTestBase(sql)
{
    protected override int LoginPerMinute => 3;

    [Fact]
    public async Task Login_is_rate_limited()
    {
        var client = NewClient();
        var attempt = new LoginRequest("victim@example.com", "guess-number-n");

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 5; i++)
        {
            statuses.Add((await client.PostAsJsonAsync("/api/auth/login", attempt)).StatusCode);
        }

        Assert.Equal([HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized,
            HttpStatusCode.TooManyRequests, HttpStatusCode.TooManyRequests], statuses);
    }

    [Fact]
    public async Task Responses_carry_security_headers_and_no_server_banner()
    {
        var response = await NewClient().GetAsync("/api/catalog");

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Contains("default-src 'none'", response.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
        Assert.False(response.Headers.Contains("Server"));
    }

    [Theory]
    [InlineData(LunarisApiFactory.AllowedOrigin, true)]
    [InlineData("https://evil.example", false)]
    public async Task Cors_only_allows_the_configured_frontend(string origin, bool allowed)
    {
        using var preflight = new HttpRequestMessage(HttpMethod.Options, "/api/checkout");
        preflight.Headers.Add("Origin", origin);
        preflight.Headers.Add("Access-Control-Request-Method", "POST");
        preflight.Headers.Add("Access-Control-Request-Headers", "authorization,content-type,idempotency-key");

        var response = await NewClient().SendAsync(preflight);

        Assert.Equal(allowed, response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values) && values.Single() == origin);
    }

    [Fact]
    public async Task Malformed_json_is_a_bad_request_not_a_server_error()
    {
        var response = await NewClient().PostAsync("/api/cart/quote", new StringContent("{ \"lines\": [ {", System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
