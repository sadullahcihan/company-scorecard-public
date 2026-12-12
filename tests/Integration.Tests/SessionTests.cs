using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

[Trait("Category", "Integration")]
public class SessionTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC3_MissingTamperedExpiredToken_Gets401()
    {
        var client = factory.CreateClient();
        var token = await client.LoginAsync(SeededUsers.BoreasOwner, factory.OwnerPassword);

        // Missing.
        await (await client.GetAsync("/api/me", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        await (await client.GetAsync("/api/customers", Ct)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);

        // Tampered: one character of the payload changed, so the signature no longer matches.
        var parts = token.Split('.');
        var tampered = $"{parts[0]}.{parts[1][..^2]}{(parts[1][^2] == 'A' ? 'B' : 'A')}{parts[1][^1]}.{parts[2]}";
        await (await Send(client, tampered)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        await (await Send(client, token + "x")).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);

        // Valid until the 15 minutes are over, refused from then on.
        (await Send(client, token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        factory.Clock.Advance(TimeSpan.FromMinutes(15) - TimeSpan.FromSeconds(1));
        (await Send(client, token)).StatusCode.ShouldBe(HttpStatusCode.OK);
        factory.Clock.Advance(TimeSpan.FromSeconds(1));
        var expired = await Send(client, token);
        await expired.ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        (await expired.ReadJsonAsync()).GetProperty("detail").GetString().ShouldBe("Oturumunuz sona erdi. Lütfen yeniden giriş yapın.");
    }

    [Fact]
    public async Task AC3_TokenSignedWithAnotherKey_Gets401()
    {
        var client = factory.CreateClient();
        var token = await client.LoginAsync(SeededUsers.BoreasOwner, factory.OwnerPassword);
        (await Send(client, token)).StatusCode.ShouldBe(HttpStatusCode.OK);

        // Same header and claims, signed with HS256 under a key the API does not know.
        var parts = token.Split('.');
        var signingInput = $"{parts[0]}.{parts[1]}";
        var foreignSignature = HMACSHA256.HashData(RandomNumberGenerator.GetBytes(48), Encoding.ASCII.GetBytes(signingInput));
        var foreign = $"{signingInput}.{Base64Url(foreignSignature)}";

        await (await Send(client, foreign)).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AC3_UnsignedAlgNoneToken_Gets401()
    {
        var client = factory.CreateClient();
        var token = await client.LoginAsync(SeededUsers.BoreasOwner, factory.OwnerPassword);
        (await Send(client, token)).StatusCode.ShouldBe(HttpStatusCode.OK);

        // Same claims, header switched to "alg": "none" and the signature dropped.
        var payload = token.Split('.')[1];
        var header = Base64Url(Encoding.UTF8.GetBytes("""{"alg":"none","typ":"JWT"}"""));

        await (await Send(client, $"{header}.{payload}.")).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        await (await Send(client, $"{header}.{payload}")).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static Task<HttpResponseMessage> Send(HttpClient client, string token)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client.SendAsync(request, Ct);
    }
}
