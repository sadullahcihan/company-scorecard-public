using System.Net;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>Spec 0017, requirement 12 and AC-10: 20 sign-in requests per client address per minute, on the fake clock.</summary>
[Trait("Category", "Integration")]
public class SignInRateLimitTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private const string RateText = "Çok fazla giriş denemesi. Bir dakika sonra yeniden dene.";

    [Fact]
    public async Task AC10_TwentyFirstRequest_429_NoVerify_NoCount()
    {
        var counter = new CountingHasher(factory.Hasher);
        var host = factory.WithCountingHasher(counter);
        var client = From(host, "203.0.113.10");
        factory.FreshClock();
        var target = $"hedef-{Guid.NewGuid():N}@boreas.example";

        // 20 requests spread over many addresses keys, each answered normally (no key reaches its lock)
        for (var i = 0; i < 20; i++)
        {
            await (await client.SignInAsync($"tara-{i}-{Guid.NewGuid():N}@boreas.example", "yanlis-sifre-123")).ShouldBeProblemAsync(HttpStatusCode.Unauthorized);
        }

        counter.Clear();
        var refused = await client.SignInAsync(target, "yanlis-sifre-123");

        await ShouldBeRateLimitedAsync(refused);
        counter.Verified.ShouldBeEmpty("no password is verified");
        (await factory.FailuresOfAsync(target)).ShouldBeEmpty("nothing is counted toward any address key");
        await ShouldBeRateLimitedAsync(await client.SignInAsync(SeededUsers.BoreasOwner, factory.OwnerPassword));
    }

    [Fact]
    public async Task AC10_OtherAddressUnaffected()
    {
        factory.FreshClock();
        await ExhaustAsync(From(factory, "203.0.113.20"));

        (await From(factory, "203.0.113.21").SignInAsync(SeededUsers.BoreasOwner, factory.OwnerPassword)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AC10_AfterTheMinute_SignsIn()
    {
        factory.FreshClock();
        var client = From(factory, "203.0.113.30");
        await ExhaustAsync(client);

        factory.Clock.Advance(TimeSpan.FromSeconds(59));
        await ShouldBeRateLimitedAsync(await client.SignInAsync(SeededUsers.BoreasOwner, factory.OwnerPassword));

        factory.Clock.Advance(TimeSpan.FromSeconds(1));
        (await client.SignInAsync(SeededUsers.BoreasOwner, factory.OwnerPassword)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AC10_AuthenticatedNeverLimited()
    {
        factory.FreshClock();
        var client = From(factory, "203.0.113.40");
        var token = await client.LoginAsync(SeededUsers.BoreasViewer, factory.ViewerPassword);
        await ExhaustAsync(client, count: 19);
        await ShouldBeRateLimitedAsync(await client.SignInAsync(SeededUsers.BoreasViewer, factory.ViewerPassword));
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);

        for (var i = 0; i < 30; i++)
        {
            (await client.GetAsync("/api/me", Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task AC10_ForwardedHeaderIgnoredUnlessTrusted()
    {
        factory.FreshClock();

        // Default (no trusted proxy): a changing X-Forwarded-For does not make new clients.
        var untrusted = From(factory, "203.0.113.50");
        await ExhaustAsync(untrusted, forwarded: true);
        await ShouldBeRateLimitedAsync(await Forwarded(untrusted, "198.51.100.99").SignInAsync(SeededUsers.BoreasOwner, factory.OwnerPassword));

        // A listed proxy: the forwarded address is the client.
        using var behindProxy = factory.WithWebHostBuilder(builder => builder.UseSetting("Network:TrustedProxies:0", "203.0.113.60"));
        var proxied = From(behindProxy, "203.0.113.60");
        await ExhaustAsync(proxied, forwarded: true);
        (await Forwarded(proxied, "198.51.100.200").SignInAsync(SeededUsers.BoreasOwner, factory.OwnerPassword)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static HttpClient From(WebApplicationFactory<Program> host, string address)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Add(ClientAddressStartupFilter.HeaderName, address);
        return client;
    }

    private static HttpClient Forwarded(HttpClient client, string address)
    {
        client.DefaultRequestHeaders.Remove("X-Forwarded-For");
        client.DefaultRequestHeaders.Add("X-Forwarded-For", address);
        return client;
    }

    private static async Task ExhaustAsync(HttpClient client, bool forwarded = false, int count = 20)
    {
        for (var i = 0; i < count; i++)
        {
            if (forwarded)
            {
                Forwarded(client, $"198.51.100.{i + 1}");
            }

            var response = await client.SignInAsync($"tara-{i}-{Guid.NewGuid():N}@boreas.example", "yanlis-sifre-123");
            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }
    }

    private static async Task ShouldBeRateLimitedAsync(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        var body = await response.ReadJsonAsync();
        body.GetProperty("code").GetString().ShouldBe("RATE_LIMITED");
        body.GetProperty("detail").GetString().ShouldBe(RateText);
        response.Headers.RetryAfter.ShouldBeNull();
    }
}
