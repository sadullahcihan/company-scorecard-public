using System.Net;
using System.Text;
using System.Text.Json;
using CompanyScorecard.Application.Features.Customers.Constants;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NArchitecture.Core.Persistence.Paging;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

[Trait("Category", "Integration")]
public class ErrorTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private const string InternalDetail = "relation \"secret_internal_table\" does not exist (SQL: SELECT * FROM secret_internal_table)";

    [Fact]
    public async Task AC7_ServerError_IsPlainProblemDetails()
    {
        var failing = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddScoped<ICustomerRepository, FailingCustomerRepository>()));
        var client = failing.CreateClient();
        var token = await client.LoginAsync(SeededUsers.BoreasOwner, factory.OwnerPassword);
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);

        var response = await client.GetAsync("/api/customers", Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.InternalServerError);
        var body = await response.Content.ReadAsStringAsync(Ct);
        body.ShouldNotContain("secret_internal_table");
        body.ShouldNotContain("SQL");
        body.ShouldNotContain("Exception");
        body.ShouldNotContain(" at ");
        (await response.ReadJsonAsync()).GetProperty("detail").GetString()
            .ShouldBe("Beklenmeyen bir hata oluştu. Lütfen daha sonra tekrar deneyin.");
    }

    [Fact]
    public async Task AC7_MalformedLoginBody_IsPlainProblemDetails()
    {
        var client = factory.CreateClient();
        using var content = new StringContent("{\"email\":", Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/api/auth/login", content, Ct);

        await response.ShouldBePlainBadRequestAsync();
    }

    [Fact]
    public async Task AC7_NonNumericPageIndex_IsPlainProblemDetails()
    {
        var client = await factory.SignedInClientAsync(SeededUsers.BoreasOwner, factory.OwnerPassword);

        var response = await client.GetAsync("/api/customers?pageIndex=abc", Ct);

        await response.ShouldBePlainBadRequestAsync();
    }

    [Fact]
    public async Task AC7_HugePageIndex_IsValidationProblemNotServerError()
    {
        var client = await factory.SignedInClientAsync(SeededUsers.BoreasOwner, factory.OwnerPassword);

        // pageIndex * pageSize overflowed into a negative OFFSET and a 500 before the validator's upper bound.
        var response = await client.GetAsync("/api/customers?pageIndex=2147483647&pageSize=100", Ct);

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        StringsOf(await response.ReadJsonAsync()).ShouldContain(CustomersMessages.PageIndexTooLarge);
    }

    [Fact]
    public async Task UnbindableQueryValue_IsLoggedAtInformation_WithoutTheValue()
    {
        var logs = new CapturingLoggerProvider();
        var logged = factory.WithWebHostBuilder(builder => builder.ConfigureLogging(logging => logging.AddProvider(logs)));
        var client = logged.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", await client.LoginAsync(SeededUsers.BoreasOwner, factory.OwnerPassword));

        var response = await client.GetAsync("/api/customers?pageIndex=s3cr3t", Ct);

        await response.ShouldBePlainBadRequestAsync();
        var entries = logs.Entries;
        entries.ShouldNotContain(entry => entry.Level >= LogLevel.Error, string.Join(Environment.NewLine, entries));
        entries.ShouldNotContain(entry => entry.ToString().Contains("s3cr3t", StringComparison.Ordinal), string.Join(Environment.NewLine, entries));
        entries.ShouldContain(entry => entry.Level == LogLevel.Information && entry.Message.Contains("BadHttpRequestException", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AC7_UnsupportedContentType_IsPlainProblemDetails()
    {
        // Routing answers 415/405 from its own endpoint, which is not anonymous: with no token the answer is the 401 problem.
        var client = await factory.SignedInClientAsync(SeededUsers.BoreasOwner, factory.OwnerPassword);
        using var content = new StringContent("email=selim", Encoding.UTF8, "text/plain");

        var response = await client.PostAsync("/api/auth/login", content, Ct);

        await response.ShouldBePlainProblemAsync(HttpStatusCode.UnsupportedMediaType, "İstek biçimi desteklenmiyor.");
    }

    [Fact]
    public async Task AC7_WrongMethod_IsPlainProblemDetails()
    {
        // Routing answers 415/405 from its own endpoint, which is not anonymous: with no token the answer is the 401 problem.
        var client = await factory.SignedInClientAsync(SeededUsers.BoreasOwner, factory.OwnerPassword);

        var response = await client.GetAsync("/api/auth/login", Ct);

        await response.ShouldBePlainProblemAsync(HttpStatusCode.MethodNotAllowed, "Bu işlem bu adreste desteklenmiyor.");
    }

    [Fact]
    public async Task AC7_UnknownApiRoute_IsPlainProblemDetails()
    {
        var client = await factory.SignedInClientAsync(SeededUsers.BoreasOwner, factory.OwnerPassword);

        var response = await client.GetAsync("/api/no-such-thing", Ct);

        await response.ShouldBePlainProblemAsync(HttpStatusCode.NotFound, "İstenen adres bulunamadı.");
    }

    private static IEnumerable<string> StringsOf(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.String => [element.GetString()!],
        JsonValueKind.Object => element.EnumerateObject().SelectMany(p => StringsOf(p.Value)),
        JsonValueKind.Array => element.EnumerateArray().SelectMany(StringsOf),
        _ => [],
    };

    private sealed class FailingCustomerRepository : ICustomerRepository
    {
        public Task<IPaginate<Customer>> GetListAsync(int index, int size, CancellationToken cancellationToken) =>
            throw new InvalidOperationException(InternalDetail);

        public Task<Customer?> GetByIdAsync(Guid id, CancellationToken cancellationToken) => throw new InvalidOperationException(InternalDetail);

        public Task AddAsync(Customer customer, CancellationToken cancellationToken) => throw new InvalidOperationException(InternalDetail);

        public Task<bool> TitleExistsAsync(string title, Guid? excludeId, CancellationToken cancellationToken) =>
            throw new InvalidOperationException(InternalDetail);

        public Task<bool> HasQuotesAsync(Guid customerId, CancellationToken cancellationToken) =>
            throw new InvalidOperationException(InternalDetail);

        public void Remove(Customer customer) => throw new InvalidOperationException(InternalDetail);

        public Task SaveChangesAsync(CancellationToken cancellationToken) => throw new InvalidOperationException(InternalDetail);
    }
}
