using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.JobTestData;

namespace CompanyScorecard.Integration.Tests.Infrastructure;

/// <summary>Seed and call helpers of the Hedefler tests (spec 0016). Kept apart from ApiClientExtensions.cs on purpose (plan 0016, Files).</summary>
public static class TargetsTestData
{
    /// <summary>10 Dec 2026 12:00 in Istanbul: "today" of the worked example (AC-1, AC-9).</summary>
    public static DateTimeOffset Today { get; } = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    /// <summary>The AC-1 targets of 2026, Oca–Ara (Ekim and Aralık are the final values after the AC-9 changes).</summary>
    public static decimal?[] Targets2026 { get; } = [180000, 180000, 200000, 200000, 220000, 220000, 200000, 150000, 220000, 300000, 280000, 320000];

    /// <summary>The AC-1 collections of 2026; Eylül on 30.09, Ekim on 01.10 (AC-2).</summary>
    public static decimal[] Collected2026 { get; } = [150000, 170000, 210000, 190000, 240000, 200000, 180000, 120000, 270000, 250000, 400000.50m, 30000];

    /// <summary>The previous year's collections: 110.000, 120.000 … 220.000 (total 1.980.000).</summary>
    public static decimal[] Collected2025 { get; } = Enumerable.Range(1, 12).Select(m => 100000m + (m * 10000m)).ToArray();

    public static DateTimeOffset At(int year, int month, int day, int hour = 9) => new(year, month, day, hour, 0, 0, TimeSpan.Zero);

    /// <summary>Plan item + invoice + the given collections on one job; the invoice amount is their sum.</summary>
    public static async Task AddCollectionsAsync(this ScorecardApiFactory factory, TestOrganization organization, SeededJob job, string number, params (DateOnly Date, decimal Amount, bool Cancelled)[] collections)
    {
        var total = collections.Sum(c => c.Amount);
        var date = collections[0].Date;
        await factory.AddInvoiceWithCollectionsAsync(organization, job, number, total, date, 30, false, collections);
    }

    /// <summary>Collections of one year on a fresh job: one per month on the 15th (day overrides, e.g. Ekim on the 1st).</summary>
    public static async Task AddYearOfCollectionsAsync(this ScorecardApiFactory factory, TestOrganization organization, int year, decimal[] amounts, IReadOnlyDictionary<int, int>? dayOf = null)
    {
        var job = await factory.AddJobAsync(organization, 500_000_000m, "Tahsilat işi " + year);
        for (var month = 1; month <= 12; month++)
        {
            var day = dayOf is not null && dayOf.TryGetValue(month, out var d) ? d : 15;
            await factory.AddCollectionsAsync(organization, job, $"T{year}-{month:D2}", (Date(year, month, day), amounts[month - 1], false));
        }
    }

    /// <summary>
    /// The AC-1 / AC-9 worked example on a fresh organization: 2025 and 2026 collections (a cancelled ₺100.000 in Ekim), 2026 targets saved through the API with the
    /// history of AC-9 (Ekim 360.000 → 300.000 on 03.11.2026, Aralık 300.000 → 320.000 on 20.11.2026); the clock ends at <see cref="Today"/>.
    /// </summary>
    public static async Task<TestOrganization> SeedTargetsWorkedExampleAsync(this ScorecardApiFactory factory, string tag)
    {
        factory.Clock.SetUtcNow(At(2026, 12, 1));
        var organization = await factory.CreateOrganizationAsync(tag);
        await factory.AddYearOfCollectionsAsync(organization, 2025, Collected2025);
        await factory.AddYearOfCollectionsAsync(organization, 2026, Collected2026, new Dictionary<int, int> { [9] = 30, [10] = 1, [12] = 5 });
        var job = await factory.AddJobAsync(organization, 1_000_000m, "İptalli");
        await factory.AddCollectionsAsync(organization, job, "T-IPTAL", (Date(2026, 10, 20), 100000m, true));

        var initial = Targets2026.ToArray();
        initial[9] = 360000;
        initial[11] = 300000;
        factory.Clock.SetUtcNow(At(2025, 12, 15));
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        await owner.PutTargetsOkAsync(2026, null, initial);

        factory.Clock.SetUtcNow(At(2026, 11, 3));
        owner = await factory.SignedInAsync(organization.OwnerEmail);
        var version = (await owner.GetTargetsAsync(2026)).VersionOrNull();
        initial[9] = 300000;
        await owner.PutTargetsOkAsync(2026, version, initial);

        factory.Clock.SetUtcNow(At(2026, 11, 20));
        owner = await factory.SignedInAsync(organization.OwnerEmail);
        version = (await owner.GetTargetsAsync(2026)).VersionOrNull();
        initial[11] = 320000;
        await owner.PutTargetsOkAsync(2026, version, initial);

        factory.Clock.SetUtcNow(Today);
        return organization;
    }

    public static Task<HttpResponseMessage> PutTargetsAsync(this HttpClient client, int year, uint? version, decimal?[] amounts) =>
        client.PutAsJsonAsync(
            $"/api/targets/{year}",
            new { version, months = amounts.Select((amount, index) => new { month = index + 1, amount }).ToArray() },
            Ct);

    public static async Task<JsonElement> PutTargetsOkAsync(this HttpClient client, int year, uint? version, decimal?[] amounts)
    {
        var response = await client.PutTargetsAsync(year, version, amounts);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return await response.ReadJsonAsync();
    }

    public static async Task<JsonElement> GetTargetsAsync(this HttpClient client, int year)
    {
        var response = await client.GetAsync($"/api/targets?year={year}", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return await response.ReadJsonAsync();
    }

    public static uint? VersionOrNull(this JsonElement year) =>
        year.GetProperty("version").ValueKind == JsonValueKind.Null ? null : year.GetProperty("version").GetUInt32();

    /// <summary>The Karne's target band; fails when it is null.</summary>
    public static JsonElement TargetOf(this JsonElement karne)
    {
        var band = karne.GetProperty("target");
        band.ValueKind.ShouldBe(JsonValueKind.Object);
        return band;
    }

    public static JsonElement MonthOf(this JsonElement year, int month) => year.GetProperty("months")[month - 1];

    public static JsonElement QuarterOf(this JsonElement year, int quarter) => year.GetProperty("quarters")[quarter - 1];

    public static decimal? Num(this JsonElement element, string name) =>
        element.GetProperty(name).ValueKind == JsonValueKind.Null ? null : element.GetProperty(name).GetDecimal();

    public static int? Int(this JsonElement element, string name) =>
        element.GetProperty(name).ValueKind == JsonValueKind.Null ? null : element.GetProperty(name).GetInt32();

    public static Task<List<CompanyScorecard.Domain.Entities.EventLog>> TargetEventsAsync(this ScorecardApiFactory factory, TestOrganization organization) =>
        factory.QueryDatabaseAsync(context =>
            context.EventLogs.IgnoreQueryFilters().Where(e => e.OrganizationId == organization.Id && e.EntityType == "Target").OrderBy(e => e.CreatedAt).ThenBy(e => e.Detail).ToListAsync(Ct));

    public static Task<int> TargetRowCountAsync(this ScorecardApiFactory factory, TestOrganization organization) =>
        factory.QueryDatabaseAsync(context =>
            context.Targets.IgnoreQueryFilters().CountAsync(t => t.OrganizationId == organization.Id, Ct));

    /// <summary>The (old, new) amounts of a target history record; the stored payload is jsonb, so key order and spacing are the database's.</summary>
    public static (decimal? Old, decimal? New) OldNew(this CompanyScorecard.Domain.Entities.EventLog entry)
    {
        var root = JsonDocument.Parse(entry.Payload!).RootElement;
        return (root.Num("old"), root.Num("new"));
    }
}
