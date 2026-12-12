using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CompanyScorecard.Integration.Tests.Infrastructure;

public static class SeededUsers
{
    public const string BoreasName = "Boreas Mühendislik A.Ş.";
    public const string KuzeyName = "Kuzey Yapı Ltd. Şti.";
    public const string BoreasOwner = "selim@boreas.com.tr";
    public const string BoreasViewer = "ayse@boreas.com.tr";
    public const string BoreasSales = "burcu@boreas.com.tr";
    public const string BoreasFinance = "kerem@boreas.com.tr";
    public const string KuzeyOwner = "mert@kuzeyyapi.com.tr";
    public const string KuzeySales = "deniz@kuzeyyapi.com.tr";
    public const string KuzeyFinance = "ozlem@kuzeyyapi.com.tr";
    public const string KuzeyViewer = "elif@kuzeyyapi.com.tr";

    /// <summary>Owner and Sales demo users share the owner seed password; Finance and Viewer the viewer one (plan 0006, Risks).</summary>
    public static bool UsesOwnerPassword(string email) =>
        email is BoreasOwner or BoreasSales or KuzeyOwner or KuzeySales;
}

public static class ApiClientExtensions
{
    public static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static async Task<string> LoginAsync(this HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        return body.RootElement.GetProperty("accessToken").GetString()!;
    }

    public static async Task<HttpClient> SignedInClientAsync(this ScorecardApiFactory factory, string email, string password)
    {
        var client = factory.CreateClient();
        var token = await client.LoginAsync(email, password);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>Signs in a seeded user with the password their role was seeded with.</summary>
    public static Task<HttpClient> SignedInAsAsync(this ScorecardApiFactory factory, string email) =>
        factory.SignedInClientAsync(email, SeededUsers.UsesOwnerPassword(email) ? factory.OwnerPassword : factory.ViewerPassword);

    /// <summary>The first customer of a seeded organization (by title), for a quote.</summary>
    public static async Task<Guid> FirstCustomerIdAsync(this ScorecardApiFactory factory, string organizationName) =>
        (await factory.CustomersOfAsync(organizationName)).OrderBy(c => c.Title, StringComparer.Ordinal).First().Id;

    /// <summary>A validity date <paramref name="days"/> after the fake clock's local (Istanbul, UTC+3) date.</summary>
    public static DateOnly LocalDatePlus(this ScorecardApiFactory factory, int days) =>
        DateOnly.FromDateTime(factory.Clock.GetUtcNow().ToOffset(TimeSpan.FromHours(3)).DateTime).AddDays(days);

    /// <summary>POST /api/quotes with sensible defaults; returns the response for the caller to assert on.</summary>
    public static Task<HttpResponseMessage> PostQuoteAsync(
        this HttpClient client,
        ScorecardApiFactory factory,
        Guid customerId,
        string title = "Fabrika otomasyonu",
        decimal amount = 395000.50m,
        string? scopeNote = "Kapsam notu") =>
        client.PostAsJsonAsync("/api/quotes", new { customerId, title, amount, validUntil = factory.LocalDatePlus(30), scopeNote }, Ct);

    /// <summary>Creates a quote and returns its detail; fails the test if it is not 201.</summary>
    public static async Task<JsonElement> CreateQuoteAsync(
        this HttpClient client,
        ScorecardApiFactory factory,
        Guid customerId,
        string title = "Fabrika otomasyonu",
        decimal amount = 395000.50m)
    {
        var response = await client.PostQuoteAsync(factory, customerId, title, amount);
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        return await response.ReadJsonAsync();
    }

    public static Task<HttpResponseMessage> SendQuoteAsync(this HttpClient client, JsonElement quote) =>
        client.PostAsJsonAsync($"/api/quotes/{quote.GetProperty("id").GetGuid()}/send", new { version = quote.GetProperty("version").GetUInt32() }, Ct);

    public static async Task<JsonElement> SentQuoteAsync(this HttpClient client, ScorecardApiFactory factory, Guid customerId, string title = "Fabrika otomasyonu", decimal amount = 395000.50m)
    {
        var created = await client.CreateQuoteAsync(factory, customerId, title, amount);
        var sent = await client.SendQuoteAsync(created);
        sent.StatusCode.ShouldBe(HttpStatusCode.OK, await sent.Content.ReadAsStringAsync(Ct));
        return await sent.ReadJsonAsync();
    }

    public static Task<HttpResponseMessage> PostRevisionAsync(
        this HttpClient client,
        ScorecardApiFactory factory,
        JsonElement quote,
        decimal amount,
        string? changeNote = "Fiyat güncellendi",
        uint? version = null) =>
        client.PostAsJsonAsync(
            $"/api/quotes/{quote.GetProperty("id").GetGuid()}/revisions",
            new { amount, validUntil = factory.LocalDatePlus(30), scopeNote = "Güncel kapsam", changeNote, version = version ?? quote.GetProperty("version").GetUInt32() },
            Ct);

    public static Task<HttpResponseMessage> CloseQuoteAsync(
        this HttpClient client,
        JsonElement quote,
        string outcome,
        string? lostReason = null,
        string? lostNote = null) =>
        client.PostAsJsonAsync(
            $"/api/quotes/{quote.GetProperty("id").GetGuid()}/close",
            new { outcome, lostReason, lostNote, version = quote.GetProperty("version").GetUInt32() },
            Ct);

    public static async Task<JsonElement> GetQuoteAsync(this HttpClient client, Guid id)
    {
        var response = await client.GetAsync($"/api/quotes/{id}", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return await response.ReadJsonAsync();
    }

    /// <summary>The per-field messages of a 400 validation ProblemDetails: property → messages.</summary>
    public static async Task<Dictionary<string, string[]>> FieldErrorsAsync(this HttpResponseMessage response)
    {
        var problem = await response.ReadJsonAsync();
        return problem.GetProperty("errors").EnumerateArray().ToDictionary(
            e => e.GetProperty("property").GetString()!,
            e => e.GetProperty("errors").EnumerateArray().Select(m => m.GetString()!).ToArray(),
            StringComparer.Ordinal);
    }

    public static async Task<JsonElement> ReadJsonAsync(this HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        return document.RootElement.Clone();
    }

    public static async Task ShouldBeProblemAsync(this HttpResponseMessage response, HttpStatusCode status)
    {
        response.StatusCode.ShouldBe(status);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        var problem = await response.ReadJsonAsync();
        problem.GetProperty("status").GetInt32().ShouldBe((int)status);
        problem.GetProperty("detail").GetString().ShouldNotBeNullOrWhiteSpace();
    }

    /// <summary>A request the API cannot read: 400 ProblemDetails with the plain Turkish detail and no internals.</summary>
    public static Task ShouldBePlainBadRequestAsync(this HttpResponseMessage response) =>
        response.ShouldBePlainProblemAsync(HttpStatusCode.BadRequest, "İstek okunamadı.");

    /// <summary>ProblemDetails with the given status, the given plain Turkish detail and no internals.</summary>
    public static async Task ShouldBePlainProblemAsync(this HttpResponseMessage response, HttpStatusCode status, string detail)
    {
        await response.ShouldBeProblemAsync(status);
        var problem = await response.ReadJsonAsync();
        problem.GetProperty("detail").GetString().ShouldBe(detail);
        problem.GetProperty("title").GetString().ShouldNotBeNullOrWhiteSpace();
        problem.GetProperty("type").GetString().ShouldNotBeNullOrWhiteSpace();
        var body = await response.Content.ReadAsStringAsync(Ct);
        body.ShouldNotContain("Exception");
        body.ShouldNotContain("JSON", Case.Insensitive);
        body.ShouldNotContain("Microsoft.");
        body.ShouldNotContain("System.");
        body.ShouldNotContain(" at ");
    }
}

/// <summary>An organization created by a test for itself, so exact figures never depend on other tests' data (classes share one database).</summary>
public sealed record TestOrganization(Guid Id, string Name, Guid CustomerId, Guid OwnerId, string OwnerEmail, string SalesEmail, string FinanceEmail, string ViewerEmail);

/// <summary>A quote inserted straight into the database with the status, dates and amounts a Karne test needs.</summary>
public sealed record QuoteSeed(
    CompanyScorecard.Domain.Enums.QuoteStatus Status,
    decimal Amount,
    DateTimeOffset? SentAt = null,
    DateTimeOffset? ClosedAt = null,
    decimal? ContractAmount = null,
    DateOnly? ValidUntil = null);

public static class KarneTestData
{
    /// <summary>A fresh organization with its four role users (the run's owner password) and one customer.</summary>
    public static async Task<TestOrganization> CreateOrganizationAsync(this ScorecardApiFactory factory, string tag)
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var name = $"Karne Test {tag} {suffix}";
        var organization = new CompanyScorecard.Domain.Entities.Organization { Id = Guid.CreateVersion7(), Name = name };
        var customer = new CompanyScorecard.Domain.Entities.Customer { Id = Guid.CreateVersion7(), OrganizationId = organization.Id, Title = $"Müşteri {suffix}" };
        var users = new[]
        {
            (Role: CompanyScorecard.Domain.Enums.Role.Owner, Email: $"owner-{suffix}@karne.test"),
            (Role: CompanyScorecard.Domain.Enums.Role.Sales, Email: $"sales-{suffix}@karne.test"),
            (Role: CompanyScorecard.Domain.Enums.Role.Finance, Email: $"finance-{suffix}@karne.test"),
            (Role: CompanyScorecard.Domain.Enums.Role.Viewer, Email: $"viewer-{suffix}@karne.test"),
        }.Select(u =>
        {
            var credential = TestCredentials.Current(factory, factory.OwnerPassword);
            return new CompanyScorecard.Domain.Entities.User
            {
                Id = Guid.CreateVersion7(),
                OrganizationId = organization.Id,
                Email = u.Email,
                FullName = $"{u.Role} {suffix}",
                Role = u.Role,
                PasswordHash = credential.Hash,
                PasswordSalt = credential.Salt,
            };
        }).ToList();

        await factory.QueryDatabaseAsync(async context =>
        {
            context.Organizations.Add(organization);
            context.Customers.Add(customer);
            context.Users.AddRange(users);
            await context.SaveChangesAsync(ApiClientExtensions.Ct);
            return 0;
        });

        return new TestOrganization(
            organization.Id,
            name,
            customer.Id,
            users[0].Id,
            users[0].Email,
            users[1].Email,
            users[2].Email,
            users[3].Email);
    }

    /// <summary>Signs in one of the organization's users (all use the run's owner password).</summary>
    public static Task<HttpClient> SignedInAsync(this ScorecardApiFactory factory, string email) =>
        factory.SignedInClientAsync(email, factory.OwnerPassword);

    /// <summary>Inserts quotes into the organization; a closed quote is closed by its Owner.</summary>
    public static Task AddQuotesAsync(this ScorecardApiFactory factory, TestOrganization organization, IEnumerable<QuoteSeed> seeds) =>
        factory.QueryDatabaseAsync(async context =>
        {
            foreach (var seed in seeds)
            {
                var isClosed = seed.Status is CompanyScorecard.Domain.Enums.QuoteStatus.Won or CompanyScorecard.Domain.Enums.QuoteStatus.Lost or CompanyScorecard.Domain.Enums.QuoteStatus.Abandoned;
                var at = (seed.ClosedAt ?? seed.SentAt ?? factory.Clock.GetUtcNow()).ToUniversalTime();
                context.Quotes.Add(new CompanyScorecard.Domain.Entities.Quote
                {
                    Id = Guid.CreateVersion7(),
                    OrganizationId = organization.Id,
                    Number = "KRN-" + Guid.NewGuid().ToString("N")[..12],
                    Year = at.Year,
                    CustomerId = organization.CustomerId,
                    ResponsibleUserId = organization.OwnerId,
                    Title = "Karne test teklifi",
                    Status = seed.Status,
                    Amount = seed.Amount,
                    ValidUntil = seed.ValidUntil ?? DateOnly.FromDateTime(at.UtcDateTime).AddDays(30),
                    SentAt = seed.SentAt?.ToUniversalTime(),
                    ClosedAt = seed.ClosedAt?.ToUniversalTime(),
                    ClosedByUserId = isClosed ? organization.OwnerId : null,
                    ContractAmount = seed.ContractAmount,
                    CreatedAt = at,
                    LastChangedAt = at,
                });
            }

            await context.SaveChangesAsync(ApiClientExtensions.Ct);
            return 0;
        });

    public static async Task<JsonElement> GetKarneAsync(this HttpClient client, string period = "quarter")
    {
        var response = await client.GetAsync($"/api/scorecard/karne?period={period}", ApiClientExtensions.Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(ApiClientExtensions.Ct));
        return await response.ReadJsonAsync();
    }

    /// <summary>The fixed instant the Karne tests run at: Monday 7 Dec 2026 12:00 in Istanbul.</summary>
    public static DateTimeOffset KarneNow { get; } = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);
}

/// <summary>A job inserted straight into the database for a test (see <see cref="JobTestData"/>).</summary>
public sealed record SeededJob(Guid Id, string Number, Guid QuoteId, string Title, decimal ContractAmount, Guid ResponsibleId, Guid CustomerId);

/// <summary>
/// Jobs, plans, invoices and collections inserted per organization for read-side tests (list, detail, scope, isolation),
/// bypassing the API: the numbers come from the same counter statement the close command uses.
/// </summary>
public static class JobTestData
{
    public static DateOnly Date(int year, int month, int day) => new(year, month, day);

    /// <summary>A WON quote and its job (no plan, 30-day term); the responsible defaults to the organization's Owner.</summary>
    public static Task<SeededJob> AddJobAsync(
        this ScorecardApiFactory factory,
        TestOrganization organization,
        decimal contractAmount = 100000m,
        string title = "Hat otomasyonu",
        Guid? responsibleId = null,
        Guid? customerId = null,
        DateTimeOffset? lastChangedAt = null) =>
        factory.QueryDatabaseAsync(async context =>
        {
            var at = lastChangedAt ?? factory.Clock.GetUtcNow();
            var responsible = responsibleId ?? organization.OwnerId;
            var customer = customerId ?? organization.CustomerId;
            var quote = new CompanyScorecard.Domain.Entities.Quote
            {
                Id = Guid.CreateVersion7(),
                OrganizationId = organization.Id,
                Number = "TKF-" + Guid.NewGuid().ToString("N")[..12],
                Year = at.Year,
                CustomerId = customer,
                ResponsibleUserId = responsible,
                Title = title,
                Status = CompanyScorecard.Domain.Enums.QuoteStatus.Won,
                Amount = contractAmount,
                ValidUntil = DateOnly.FromDateTime(at.UtcDateTime).AddDays(30),
                SentAt = at,
                ClosedAt = at,
                ClosedByUserId = organization.OwnerId,
                ContractAmount = contractAmount,
                CreatedAt = at,
                LastChangedAt = at,
            };
            context.Quotes.Add(quote);
            await context.SaveChangesAsync(ApiClientExtensions.Ct);

            var sequence = await CompanyScorecard.Persistence.Repositories.JobNumberAllocator.NextAsync(context, organization.Id, ApiClientExtensions.Ct);
            var job = CompanyScorecard.Domain.Entities.Job.FromWonQuote(quote, CompanyScorecard.Domain.Entities.Job.FormatNumber(sequence), at);
            job.CreatedAt = at;
            context.Jobs.Add(job);
            await context.SaveChangesAsync(ApiClientExtensions.Ct);
            return new SeededJob(job.Id, job.Number, quote.Id, title, contractAmount, responsible, customer);
        });

    /// <summary>Appends a plan item (position = after the existing ones).</summary>
    public static Task<Guid> AddPlanItemAsync(
        this ScorecardApiFactory factory,
        TestOrganization organization,
        SeededJob job,
        string name,
        decimal amount,
        DateOnly expectedDate,
        CompanyScorecard.Domain.Enums.PlanItemType type = CompanyScorecard.Domain.Enums.PlanItemType.Installment) =>
        factory.QueryDatabaseAsync(async context =>
        {
            var position = await context.PlanItems.IgnoreQueryFilters().CountAsync(p => p.JobId == job.Id, ApiClientExtensions.Ct);
            var item = new CompanyScorecard.Domain.Entities.PlanItem
            {
                OrganizationId = organization.Id,
                JobId = job.Id,
                Position = position,
                Name = name,
                Type = type,
                ExpectedDate = expectedDate,
                Amount = amount,
            };
            context.PlanItems.Add(item);
            await context.SaveChangesAsync(ApiClientExtensions.Ct);
            return item.Id;
        });

    /// <summary>An invoice on a plan item (its amount equals the item's), created by the Finance user; optionally already cancelled.</summary>
    public static Task<Guid> AddInvoiceAsync(
        this ScorecardApiFactory factory,
        TestOrganization organization,
        SeededJob job,
        Guid planItemId,
        string number,
        DateOnly invoiceDate,
        int paymentTermDays = 30,
        bool cancelled = false) =>
        factory.QueryDatabaseAsync(async context =>
        {
            var item = await context.PlanItems.IgnoreQueryFilters().AsNoTracking().SingleAsync(p => p.Id == planItemId, ApiClientExtensions.Ct);
            var finance = await context.Users.IgnoreQueryFilters().AsNoTracking().SingleAsync(u => u.Email == organization.FinanceEmail, ApiClientExtensions.Ct);
            var invoice = new CompanyScorecard.Domain.Entities.Invoice
            {
                OrganizationId = organization.Id,
                JobId = job.Id,
                PlanItemId = planItemId,
                Number = number,
                InvoiceDate = invoiceDate,
                Amount = item.Amount,
                PaymentTermDays = paymentTermDays,
                DueDate = invoiceDate.AddDays(paymentTermDays),
                CreatedByUserId = finance.Id,
            };
            if (cancelled)
            {
                invoice.CancelledAt = factory.Clock.GetUtcNow();
                invoice.CancelledByUserId = finance.Id;
                invoice.CancelReason = "Hatalı fatura";
            }

            context.Invoices.Add(invoice);
            await context.SaveChangesAsync(ApiClientExtensions.Ct);
            return invoice.Id;
        });

    /// <summary>A collection on an invoice, created by the Finance user; optionally already cancelled.</summary>
    public static Task<Guid> AddCollectionAsync(
        this ScorecardApiFactory factory,
        TestOrganization organization,
        SeededJob job,
        Guid invoiceId,
        DateOnly date,
        decimal amount,
        bool cancelled = false) =>
        factory.QueryDatabaseAsync(async context =>
        {
            var finance = await context.Users.IgnoreQueryFilters().AsNoTracking().SingleAsync(u => u.Email == organization.FinanceEmail, ApiClientExtensions.Ct);
            var collection = new CompanyScorecard.Domain.Entities.Collection
            {
                OrganizationId = organization.Id,
                JobId = job.Id,
                InvoiceId = invoiceId,
                CollectionDate = date,
                Amount = amount,
                Note = null,
                CreatedByUserId = finance.Id,
            };
            if (cancelled)
            {
                collection.CancelledAt = factory.Clock.GetUtcNow();
                collection.CancelledByUserId = finance.Id;
                collection.CancelReason = "Yanlış tutar";
            }

            context.Collections.Add(collection);
            await context.SaveChangesAsync(ApiClientExtensions.Ct);
            return collection.Id;
        });

    /// <summary>Plan item + invoice + collections in one go: returns (item id, invoice id).</summary>
    public static async Task<(Guid ItemId, Guid InvoiceId)> AddInvoicedItemAsync(
        this ScorecardApiFactory factory,
        TestOrganization organization,
        SeededJob job,
        string itemName,
        decimal amount,
        DateOnly expectedDate,
        string invoiceNumber,
        DateOnly invoiceDate,
        int paymentTermDays = 30,
        params decimal[] collections)
    {
        var itemId = await factory.AddPlanItemAsync(organization, job, itemName, amount, expectedDate);
        var invoiceId = await factory.AddInvoiceAsync(organization, job, itemId, invoiceNumber, invoiceDate, paymentTermDays);
        foreach (var collected in collections)
        {
            await factory.AddCollectionAsync(organization, job, invoiceId, invoiceDate.AddDays(1), collected);
        }

        return (itemId, invoiceId);
    }

    public static async Task<JsonElement> GetJobAsync(this HttpClient client, Guid id)
    {
        var response = await client.GetAsync($"/api/jobs/{id}", ApiClientExtensions.Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(ApiClientExtensions.Ct));
        return await response.ReadJsonAsync();
    }

    public static async Task<JsonElement> GetJobListAsync(this HttpClient client, string query = "")
    {
        var response = await client.GetAsync("/api/jobs" + (query.Length == 0 ? string.Empty : "?" + query), ApiClientExtensions.Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(ApiClientExtensions.Ct));
        return await response.ReadJsonAsync();
    }

    public static string[] NumbersOf(this JsonElement list) =>
        list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("number").GetString()!).ToArray();

    /// <summary>The ids of a job list in order.</summary>
    public static Guid[] IdsOf(this JsonElement list) =>
        list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ToArray();
}

public static class JobTestUsers
{
    /// <summary>Another user of the organization (the run's owner password) — e.g. a second Sales colleague.</summary>
    public static async Task<(Guid Id, string Email)> AddUserAsync(this ScorecardApiFactory factory, TestOrganization organization, CompanyScorecard.Domain.Enums.Role role, string tag)
    {
        var email = $"{tag}-{Guid.NewGuid().ToString("N")[..8]}@karne.test";
        var credential = TestCredentials.Current(factory, factory.OwnerPassword);
        var user = new CompanyScorecard.Domain.Entities.User
        {
            Id = Guid.CreateVersion7(),
            OrganizationId = organization.Id,
            Email = email,
            FullName = $"{role} {tag}",
            Role = role,
            PasswordHash = credential.Hash,
            PasswordSalt = credential.Salt,
        };
        await factory.QueryDatabaseAsync(async context =>
        {
            context.Users.Add(user);
            await context.SaveChangesAsync(ApiClientExtensions.Ct);
            return 0;
        });
        return (user.Id, email);
    }

    /// <summary>Appends a job event straight into the log (a null actor is "Sistem").</summary>
    public static Task AddJobEventAsync(this ScorecardApiFactory factory, TestOrganization organization, SeededJob job, string @event, string? detail, Guid? actorId, DateTimeOffset at) =>
        factory.QueryDatabaseAsync(async context =>
        {
            context.EventLogs.Add(new CompanyScorecard.Domain.Entities.EventLog
            {
                OrganizationId = organization.Id,
                EntityType = "Job",
                EntityId = job.Id,
                Event = @event,
                ActorUserId = actorId,
                Detail = detail,
                CreatedAt = at,
            });
            await context.SaveChangesAsync(ApiClientExtensions.Ct);
            return 0;
        });
}

public static class JobPlanClient
{
    /// <summary>One plan item of a PUT body.</summary>
    public static object Item(string name, decimal amount, string date = "2026-12-31", string type = "INSTALLMENT", Guid? id = null) =>
        new { id, name, type, expectedDate = date, amount };

    public static async Task<uint> VersionOfAsync(this HttpClient client, Guid jobId) =>
        (await client.GetJobAsync(jobId)).GetProperty("version").GetUInt32();

    /// <summary>PUT /api/jobs/{id}/plan with the job's current version unless one is given.</summary>
    public static async Task<HttpResponseMessage> SavePlanAsync(this HttpClient client, Guid jobId, object[] items, uint? version = null) =>
        await client.PutAsJsonAsync($"/api/jobs/{jobId}/plan", new { items, version = version ?? await client.VersionOfAsync(jobId) }, ApiClientExtensions.Ct);

    public static async Task<JsonElement> SavedPlanAsync(this HttpClient client, Guid jobId, params object[] items)
    {
        var response = await client.SavePlanAsync(jobId, items);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(ApiClientExtensions.Ct));
        return await response.ReadJsonAsync();
    }
}

/// <summary>The money writes of a job at the API: invoice, collection, cancellations, payment term (each with the job's current version unless one is given).</summary>
public static class JobMoneyClient
{
    public static async Task<HttpResponseMessage> InvoiceAsync(this HttpClient client, Guid jobId, Guid itemId, string number, string date, decimal amount, uint? version = null) =>
        await client.PostAsJsonAsync($"/api/jobs/{jobId}/plan-items/{itemId}/invoice", new { number, invoiceDate = date, amount, version = version ?? await client.VersionOfAsync(jobId) }, ApiClientExtensions.Ct);

    public static async Task<HttpResponseMessage> CollectAsync(this HttpClient client, Guid jobId, Guid invoiceId, string date, decimal amount, string? note = null, uint? version = null) =>
        await client.PostAsJsonAsync($"/api/jobs/{jobId}/invoices/{invoiceId}/collections", new { date, amount, note, version = version ?? await client.VersionOfAsync(jobId) }, ApiClientExtensions.Ct);

    public static async Task<HttpResponseMessage> CancelInvoiceAsync(this HttpClient client, Guid jobId, Guid invoiceId, string? reason, uint? version = null) =>
        await client.PostAsJsonAsync($"/api/jobs/{jobId}/invoices/{invoiceId}/cancel", new { reason, version = version ?? await client.VersionOfAsync(jobId) }, ApiClientExtensions.Ct);

    public static async Task<HttpResponseMessage> CancelCollectionAsync(this HttpClient client, Guid jobId, Guid collectionId, string? reason, uint? version = null) =>
        await client.PostAsJsonAsync($"/api/jobs/{jobId}/collections/{collectionId}/cancel", new { reason, version = version ?? await client.VersionOfAsync(jobId) }, ApiClientExtensions.Ct);

    public static async Task<HttpResponseMessage> ChangeTermAsync(this HttpClient client, Guid jobId, int days, uint? version = null) =>
        await client.PutAsJsonAsync($"/api/jobs/{jobId}/payment-term", new { days, version = version ?? await client.VersionOfAsync(jobId) }, ApiClientExtensions.Ct);

    public static Task<HttpResponseMessage> PostRawAsync(this HttpClient client, string path, string json) =>
        client.PostAsync(path, new StringContent(json, System.Text.Encoding.UTF8, "application/json"), ApiClientExtensions.Ct);

    /// <summary>Expects the status and returns the body (the refreshed job detail on success).</summary>
    public static async Task<JsonElement> ExpectAsync(this Task<HttpResponseMessage> request, HttpStatusCode status)
    {
        var response = await request;
        response.StatusCode.ShouldBe(status, await response.Content.ReadAsStringAsync(ApiClientExtensions.Ct));
        return await response.ReadJsonAsync();
    }

    /// <summary>The plan item of a detail by name.</summary>
    public static JsonElement ItemNamed(this JsonElement detail, string name) =>
        detail.GetProperty("planItems").EnumerateArray().Single(i => i.GetProperty("name").GetString() == name);

    /// <summary>The (first) invoice of the item of a detail by name.</summary>
    public static JsonElement InvoiceOf(this JsonElement detail, string itemName) =>
        detail.ItemNamed(itemName).GetProperty("invoices").EnumerateArray().First();

    /// <summary>Plan with one item of the whole contract saved through the API; returns the item id.</summary>
    public static async Task<Guid> PlannedItemAsync(this HttpClient client, Guid jobId, string name, decimal amount, string date = "2026-12-31") =>
        (await client.SavedPlanAsync(jobId, JobPlanClient.Item(name, amount, date))).ItemNamed(name).GetProperty("id").GetGuid();
}

public static class OrganizationTestData
{
    /// <summary>Adds a user of the given role and name to an organization (signs in with the run's owner password); returns the e-mail.</summary>
    public static async Task<string> AddNamedUserAsync(this ScorecardApiFactory factory, TestOrganization organization, CompanyScorecard.Domain.Enums.Role role, string fullName)
    {
        var email = $"{Guid.NewGuid():N}@ayarlar.test";
        var credential = TestCredentials.Current(factory, factory.OwnerPassword);
        await factory.QueryDatabaseAsync(async context =>
        {
            context.Users.Add(new CompanyScorecard.Domain.Entities.User
            {
                Id = Guid.CreateVersion7(),
                OrganizationId = organization.Id,
                Email = email,
                FullName = fullName,
                Role = role,
                PasswordHash = credential.Hash,
                PasswordSalt = credential.Salt,
            });
            await context.SaveChangesAsync(ApiClientExtensions.Ct);
            return 0;
        });
        return email;
    }

    public static async Task<JsonElement> GetSettingsAsync(this HttpClient client)
    {
        var response = await client.GetAsync("/api/organization/settings", ApiClientExtensions.Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(ApiClientExtensions.Ct));
        return await response.ReadJsonAsync();
    }

    /// <summary>PUT /api/organization/settings with an arbitrary body (so a test can send a missing, text or extra member).</summary>
    public static Task<HttpResponseMessage> PutSettingsAsync(this HttpClient client, object body) =>
        client.PutAsJsonAsync("/api/organization/settings", body, ApiClientExtensions.Ct);

    /// <summary>PUT with the three fields the contract names.</summary>
    public static Task<HttpResponseMessage> PutSettingsAsync(this HttpClient client, string? name, int month, uint version) =>
        client.PutSettingsAsync(new { name, fiscalYearStartMonth = month, version });

    public static uint VersionOfSettings(this JsonElement settings) => settings.GetProperty("version").GetUInt32();

    /// <summary>The event log entries about the organization row itself, oldest first.</summary>
    public static Task<List<CompanyScorecard.Domain.Entities.EventLog>> OrganizationEventsAsync(this ScorecardApiFactory factory, TestOrganization organization) =>
        factory.QueryDatabaseAsync(context =>
            context.EventLogs.IgnoreQueryFilters().AsNoTracking()
                .Where(e => e.OrganizationId == organization.Id && e.EntityType == "Organization")
                .OrderBy(e => e.CreatedAt).ThenBy(e => e.Id).ToListAsync(ApiClientExtensions.Ct));
}

/// <summary>Helpers of the expense tests (spec 0010): bodies, API calls and rows inserted straight into the database.</summary>
public static class ExpenseTestData
{
    /// <summary>Monday 7 Dec 2026 12:00 in Istanbul (09:00 UTC): "today" is 2026-12-07 unless a test sets the clock.</summary>
    public static DateTimeOffset Now { get; } = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    /// <summary>Sets the clock to <see cref="Now"/> and creates a fresh organization (with the six default categories).</summary>
    public static Task<TestOrganization> StartAsync(this ScorecardApiFactory factory, string tag)
    {
        factory.Clock.SetUtcNow(Now);
        return factory.CreateOrganizationAsync(tag);
    }

    /// <summary>The id of a category of the organization by name (the six defaults exist from creation).</summary>
    public static Task<Guid> CategoryIdAsync(this ScorecardApiFactory factory, TestOrganization organization, string name = "Kira") =>
        factory.QueryDatabaseAsync(context =>
            context.ExpenseCategories.IgnoreQueryFilters().Where(c => c.OrganizationId == organization.Id && c.Name == name).Select(c => c.Id).SingleAsync(ApiClientExtensions.Ct));

    /// <summary>A write body (camelCase keys); a paid expense carries <c>paidOn</c>, a to-pay one <c>dueOn</c>.</summary>
    public static Dictionary<string, object?> Body(
        Guid categoryId,
        decimal amount = 1000m,
        string expenseDate = "2026-12-01",
        string paymentStatus = "PAID",
        string? paidOn = "2026-12-01",
        string? dueOn = null,
        Guid? jobId = null,
        string? supplier = null,
        string? note = null) =>
        new()
        {
            ["expenseDate"] = expenseDate,
            ["amount"] = amount,
            ["categoryId"] = categoryId,
            ["supplier"] = supplier,
            ["note"] = note,
            ["jobId"] = jobId,
            ["paymentStatus"] = paymentStatus,
            ["paidOn"] = paymentStatus == "PAID" ? paidOn : null,
            ["dueOn"] = dueOn,
        };

    public static Dictionary<string, object?> ToPayBody(Guid categoryId, decimal amount = 1000m, string expenseDate = "2026-12-01", string dueOn = "2026-12-20", Guid? jobId = null, string? supplier = null, string? note = null) =>
        Body(categoryId, amount, expenseDate, "TO_PAY", null, dueOn, jobId, supplier, note);

    public static Dictionary<string, object?> With(this Dictionary<string, object?> body, string key, object? value)
    {
        var copy = new Dictionary<string, object?>(body) { [key] = value };
        return copy;
    }

    public static Task<HttpResponseMessage> PostExpenseAsync(this HttpClient client, object body) =>
        client.PostAsJsonAsync("/api/expenses", body, ApiClientExtensions.Ct);

    /// <summary>Creates an expense through the API (expects 201) and returns the item.</summary>
    public static Task<JsonElement> CreateExpenseAsync(this HttpClient client, object body) => client.PostExpenseAsync(body).ExpectAsync(HttpStatusCode.Created);

    public static Task<HttpResponseMessage> PutExpenseAsync(this HttpClient client, Guid id, Dictionary<string, object?> body, uint version) =>
        client.PutAsJsonAsync($"/api/expenses/{id}", body.With("version", version), ApiClientExtensions.Ct);

    public static Task<HttpResponseMessage> PayExpenseAsync(this HttpClient client, Guid id, string paidOn, uint version) =>
        client.PostAsJsonAsync($"/api/expenses/{id}/pay", new { paidOn, version }, ApiClientExtensions.Ct);

    public static Task<HttpResponseMessage> DeleteExpenseAsync(this HttpClient client, Guid id, uint? version) =>
        client.DeleteAsync(version is null ? $"/api/expenses/{id}" : $"/api/expenses/{id}?version={version}", ApiClientExtensions.Ct);

    public static Task<HttpResponseMessage> GetExpenseAsync(this HttpClient client, Guid id) => client.GetAsync($"/api/expenses/{id}", ApiClientExtensions.Ct);

    public static Task<HttpResponseMessage> GetExpenseListResponseAsync(this HttpClient client, string query) =>
        client.GetAsync($"/api/expenses?{query}", ApiClientExtensions.Ct);

    public static Task<JsonElement> GetExpenseListAsync(this HttpClient client, string query = "period=month") =>
        client.GetExpenseListResponseAsync(query).ExpectAsync(HttpStatusCode.OK);

    public static Guid[] ExpenseIdsOf(this JsonElement list) =>
        list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetGuid()).ToArray();

    public static uint VersionOf(this JsonElement item) => item.GetProperty("version").GetUInt32();

    public static Guid IdOf(this JsonElement item) => item.GetProperty("id").GetGuid();

    public static async Task<JsonElement> GetCategoriesAsync(this HttpClient client) =>
        await client.GetAsync("/api/expense-categories", ApiClientExtensions.Ct).ExpectAsync(HttpStatusCode.OK);

    public static async Task<JsonElement> CategoryNamedAsync(this HttpClient client, string name) =>
        (await client.GetCategoriesAsync()).EnumerateArray().Single(c => c.GetProperty("name").GetString() == name);

    public static Task<HttpResponseMessage> PostCategoryAsync(this HttpClient client, string? name) =>
        client.PostAsJsonAsync("/api/expense-categories", new { name }, ApiClientExtensions.Ct);

    public static Task<HttpResponseMessage> RenameCategoryAsync(this HttpClient client, Guid id, string? name, uint version) =>
        client.PutAsJsonAsync($"/api/expense-categories/{id}", new { name, version }, ApiClientExtensions.Ct);

    public static Task<HttpResponseMessage> DeleteCategoryAsync(this HttpClient client, Guid id, uint? version) =>
        client.DeleteAsync(version is null ? $"/api/expense-categories/{id}" : $"/api/expense-categories/{id}?version={version}", ApiClientExtensions.Ct);

    /// <summary>Inserts an expense straight into the database (the API's rules are not run); returns its id.</summary>
    public static Task<Guid> AddExpenseAsync(
        this ScorecardApiFactory factory,
        TestOrganization organization,
        Guid categoryId,
        decimal amount,
        string expenseDate,
        string paymentStatus = "PAID",
        string? paidOn = null,
        string? dueOn = null,
        Guid? jobId = null,
        string? supplier = null,
        string? note = null,
        DateTimeOffset? createdAt = null) =>
        factory.QueryDatabaseAsync(async context =>
        {
            var paid = paymentStatus == "PAID";
            var expense = new CompanyScorecard.Domain.Entities.Expense
            {
                Id = Guid.CreateVersion7(),
                OrganizationId = organization.Id,
                ExpenseDate = DateOnly.Parse(expenseDate, System.Globalization.CultureInfo.InvariantCulture),
                Amount = amount,
                CategoryId = categoryId,
                Supplier = supplier,
                Note = note,
                JobId = jobId,
                PaymentStatus = paid ? CompanyScorecard.Domain.Enums.PaymentStatus.Paid : CompanyScorecard.Domain.Enums.PaymentStatus.ToPay,
                PaidOn = paid ? DateOnly.Parse(paidOn ?? expenseDate, System.Globalization.CultureInfo.InvariantCulture) : null,
                DueOn = paid ? null : DateOnly.Parse(dueOn ?? expenseDate, System.Globalization.CultureInfo.InvariantCulture),
                CreatedByUserId = organization.OwnerId,
                CreatedAt = createdAt ?? factory.Clock.GetUtcNow(),
            };
            context.Expenses.Add(expense);
            await context.SaveChangesAsync(ApiClientExtensions.Ct);
            return expense.Id;
        });

    /// <summary>The event log entries of one record, oldest first (the test reads the log directly, bypassing the tenant filter).</summary>
    public static Task<List<CompanyScorecard.Domain.Entities.EventLog>> EventsOfRecordAsync(this ScorecardApiFactory factory, Guid entityId) =>
        factory.QueryDatabaseAsync(context =>
            context.EventLogs.IgnoreQueryFilters().AsNoTracking().Where(e => e.EntityId == entityId).OrderBy(e => e.CreatedAt).ThenBy(e => e.Id).ToListAsync(ApiClientExtensions.Ct));

    public static Task<int> ExpenseCountAsync(this ScorecardApiFactory factory, TestOrganization organization) =>
        factory.QueryDatabaseAsync(context => context.Expenses.IgnoreQueryFilters().CountAsync(e => e.OrganizationId == organization.Id, ApiClientExtensions.Ct));
}
