using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using FleetOps.Api.Features.Auth;
using FleetOps.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FleetOps.Api.Tests;

/// <summary>
/// Login (case-insensitive email, the same 401 for unknown email and wrong password) and <c>/api/auth/me</c>
/// (no token, foreign signing key, role claim) against a real PostgreSQL.
/// </summary>
[Collection(DatabaseCollection.Name)]
[Trait("Category", "Database")]
public sealed class AuthEndpointsTests(PostgresApiFixture fixture)
{
    private sealed record LoginResponseDto(string AccessToken, DateTimeOffset ExpiresAt, UserDto User);

    private sealed record UserDto(Guid Id, string Email, string DisplayName, string Role);

    [Fact]
    public async Task Login_with_valid_credentials_returns_token_and_role()
    {
        using var client = fixture.Factory.CreateClient();

        var operatorLogin = await LoginAsync(client, fixture.Operator.Email);
        var adminLogin = await LoginAsync(client, fixture.Admin.Email);

        Assert.False(string.IsNullOrWhiteSpace(operatorLogin.AccessToken));
        Assert.InRange(operatorLogin.ExpiresAt, DateTimeOffset.UtcNow.AddHours(8).AddMinutes(-1), DateTimeOffset.UtcNow.AddHours(8).AddMinutes(1));
        Assert.Equal(fixture.Operator.Id, operatorLogin.User.Id);
        Assert.Equal("Operator", operatorLogin.User.Role);
        Assert.Equal("Admin", adminLogin.User.Role);
    }

    [Fact]
    public async Task Login_email_is_case_insensitive_and_trimmed()
    {
        using var client = fixture.Factory.CreateClient();

        var login = await LoginAsync(client, "  Operator@Test.Local ");

        Assert.Equal(fixture.Operator.Id, login.User.Id);
    }

    [Fact]
    public async Task Login_with_wrong_password_returns_401()
    {
        using var client = fixture.Factory.CreateClient();

        var response = await PostLoginAsync(client, fixture.Operator.Email, "wrong-password");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_with_unknown_email_returns_same_401_as_wrong_password()
    {
        using var client = fixture.Factory.CreateClient();

        var wrongPassword = await PostLoginAsync(client, fixture.Operator.Email, "wrong-password");
        var unknownEmail = await PostLoginAsync(client, "nobody@test.local", PostgresApiFixture.Password);

        Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
        Assert.Equal(wrongPassword.StatusCode, unknownEmail.StatusCode);
        Assert.Equal(wrongPassword.Content.Headers.ContentType?.MediaType, unknownEmail.Content.Headers.ContentType?.MediaType);

        var wrongPasswordBody = await wrongPassword.Content.ReadFromJsonAsync<JsonElement>();
        var unknownEmailBody = await unknownEmail.Content.ReadFromJsonAsync<JsonElement>();
        foreach (var property in new[] { "status", "title", "type", "detail" })
        {
            Assert.Equal(PropertyText(wrongPasswordBody, property), PropertyText(unknownEmailBody, property));
        }

        Assert.Equal("Invalid email or password.", PropertyText(unknownEmailBody, "title"));
    }

    [Fact]
    public async Task Me_without_token_returns_401()
    {
        using var client = fixture.Factory.CreateClient();

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_with_token_returns_current_user()
    {
        using var client = fixture.Factory.CreateClient();
        var login = await LoginAsync(client, fixture.Admin.Email);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);

        var me = await client.GetFromJsonAsync<UserDto>("/api/auth/me");

        Assert.NotNull(me);
        Assert.Equal(fixture.Admin.Id, me.Id);
        Assert.Equal(fixture.Admin.Email, me.Email);
        Assert.Equal(fixture.Admin.DisplayName, me.DisplayName);
        Assert.Equal("Admin", me.Role);
    }

    [Fact]
    public async Task Me_with_token_signed_by_another_key_returns_401()
    {
        using var client = fixture.Factory.CreateClient();
        var jwt = fixture.Factory.Services.GetRequiredService<IOptions<JwtOptions>>().Value;
        var foreignKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes("another-signing-key-that-is-long-enough-1234"));
        var forgedToken = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            Expires = DateTime.UtcNow.AddHours(1),
            Claims = new Dictionary<string, object>
            {
                [AuthClaims.Subject] = fixture.Admin.Id.ToString(),
                [AuthClaims.Email] = fixture.Admin.Email,
                [AuthClaims.Role] = "Admin",
            },
            SigningCredentials = new SigningCredentials(foreignKey, SecurityAlgorithms.HmacSha256),
        });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", forgedToken);

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Issued_token_role_is_recognized_by_authorization()
    {
        using var client = fixture.Factory.CreateClient();
        var login = await LoginAsync(client, fixture.Admin.Email);
        var bearerOptions = fixture.Factory.Services
            .GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);

        var validation = await new JsonWebTokenHandler().ValidateTokenAsync(login.AccessToken, bearerOptions.TokenValidationParameters);

        Assert.True(validation.IsValid);
        var principal = new ClaimsPrincipal(validation.ClaimsIdentity);
        Assert.True(principal.IsInRole("Admin"));
        Assert.False(principal.IsInRole("Operator"));
        Assert.Equal(fixture.Admin.Id.ToString(), principal.Identity?.Name);
    }

    private static Task<HttpResponseMessage> PostLoginAsync(HttpClient client, string email, string password) =>
        client.PostAsJsonAsync("/api/auth/login", new { email, password });

    private static async Task<LoginResponseDto> LoginAsync(HttpClient client, string email)
    {
        var response = await PostLoginAsync(client, email, PostgresApiFixture.Password);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<LoginResponseDto>();
        Assert.NotNull(body);
        return body;
    }

    private static string? PropertyText(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) ? value.ToString() : null;
}
