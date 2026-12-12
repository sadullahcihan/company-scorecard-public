using System.Net;
using System.Text.Json;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;
using static CompanyScorecard.Integration.Tests.Infrastructure.ExpenseTestData;

namespace CompanyScorecard.Integration.Tests;

/// <summary>AC-6 (spec 0010 requirement 5): the list filters, search, paging and the period named in the heading. Today is 2026-12-07 unless a test sets the clock.</summary>
[Trait("Category", "Integration")]
public class ExpenseListTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    [Fact]
    public async Task AC6_PeriodsFilterByExpenseDate_AndTheHeadingNamesThem()
    {
        var organization = await factory.StartAsync("list-periods");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var december = await factory.AddExpenseAsync(organization, kira, 1m, "2026-12-01", paidOn: "2026-12-01");
        var october = await factory.AddExpenseAsync(organization, kira, 2m, "2026-10-01", paidOn: "2026-10-01");
        var september = await factory.AddExpenseAsync(organization, kira, 3m, "2026-09-30", paidOn: "2026-09-30");
        var january = await factory.AddExpenseAsync(organization, kira, 4m, "2026-01-15", paidOn: "2026-01-15");
        var lastYear = await factory.AddExpenseAsync(organization, kira, 5m, "2025-12-31", paidOn: "2025-12-31");

        var month = await owner.GetExpenseListAsync("period=month");
        var quarter = await owner.GetExpenseListAsync("period=quarter");
        var year = await owner.GetExpenseListAsync("period=year");
        var all = await owner.GetExpenseListAsync("period=all");

        month.ExpenseIdsOf().ShouldBe([december]);
        quarter.ExpenseIdsOf().ShouldBe([december, october]);
        year.ExpenseIdsOf().ShouldBe([december, october, september, january]);
        all.ExpenseIdsOf().ShouldBe([december, october, september, january, lastYear]);
        Period(month).ShouldBe(("month", "Aralık 2026", "2026-12-01", "2026-12-31"));
        Period(quarter).ShouldBe(("quarter", "2026 4. çeyrek", "2026-10-01", "2026-12-31"));
        Period(year).ShouldBe(("year", "2026 yılı", "2026-01-01", "2026-12-31"));
    }

    [Fact]
    public async Task AC6_Q3Q4Boundary_30Sep_01Oct()
    {
        var organization = await factory.StartAsync("list-q3q4");
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var thirtySep = await factory.AddExpenseAsync(organization, kira, 1m, "2026-09-30", paidOn: "2026-09-30");
        var firstOct = await factory.AddExpenseAsync(organization, kira, 2m, "2026-10-01", paidOn: "2026-10-01");

        // 23:59:59 on 30 Sep in Istanbul: the third quarter holds the 30th and not the 1st.
        factory.Clock.SetUtcNow(new DateTimeOffset(2026, 9, 30, 20, 59, 59, TimeSpan.Zero));
        var third = await (await factory.SignedInAsync(organization.OwnerEmail)).GetExpenseListAsync("period=quarter");
        third.ExpenseIdsOf().ShouldBe([thirtySep]);
        Period(third).Label.ShouldBe("2026 3. çeyrek");

        // One second later it is 1 Oct in Istanbul: the fourth quarter holds the 1st and not the 30th.
        factory.Clock.SetUtcNow(new DateTimeOffset(2026, 9, 30, 21, 0, 0, TimeSpan.Zero));
        var fourth = await (await factory.SignedInAsync(organization.OwnerEmail)).GetExpenseListAsync("period=quarter");
        fourth.ExpenseIdsOf().ShouldBe([firstOct]);
        Period(fourth).Label.ShouldBe("2026 4. çeyrek");
    }

    [Fact]
    public async Task AC6_TumuHasNoDateCondition()
    {
        var organization = await factory.StartAsync("list-all");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        await factory.AddExpenseAsync(organization, kira, 1m, "2020-01-01", paidOn: "2020-01-01");
        await factory.AddExpenseAsync(organization, kira, 2m, "2026-12-07", paidOn: "2026-12-07");

        var all = await owner.GetExpenseListAsync("period=all");

        all.GetProperty("count").GetInt32().ShouldBe(2);
        var period = all.GetProperty("period");
        period.GetProperty("key").GetString().ShouldBe("all");
        period.GetProperty("label").GetString().ShouldBe("Tüm zamanlar");
        period.GetProperty("from").ValueKind.ShouldBe(JsonValueKind.Null);
        period.GetProperty("to").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task AC6_FiltersCategoryPaymentJobGenel()
    {
        var organization = await factory.StartAsync("list-filters");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var taseron = await factory.CategoryIdAsync(organization, "Taşeron");
        var job = await factory.AddJobAsync(organization, 1000m, "Hat");
        var general = await factory.AddExpenseAsync(organization, kira, 10m, "2026-12-01", paidOn: "2026-12-01");
        var onJob = await factory.AddExpenseAsync(organization, taseron, 20m, "2026-12-02", "TO_PAY", dueOn: "2026-12-30", jobId: job.Id);
        var overdue = await factory.AddExpenseAsync(organization, kira, 30m, "2026-12-03", "TO_PAY", dueOn: "2026-12-04");

        (await owner.GetExpenseListAsync($"period=month&categoryId={taseron}")).ExpenseIdsOf().ShouldBe([onJob]);
        (await owner.GetExpenseListAsync("period=month&payment=paid")).ExpenseIdsOf().ShouldBe([general]);
        (await owner.GetExpenseListAsync("period=month&payment=toPay")).ExpenseIdsOf().ShouldBe([overdue, onJob]);
        (await owner.GetExpenseListAsync("period=month&payment=overdue")).ExpenseIdsOf().ShouldBe([overdue]);
        (await owner.GetExpenseListAsync("period=month&payment=all")).ExpenseIdsOf().Length.ShouldBe(3);
        (await owner.GetExpenseListAsync($"period=month&jobId={job.Id}")).ExpenseIdsOf().ShouldBe([onJob]);
        (await owner.GetExpenseListAsync("period=month&jobId=general")).ExpenseIdsOf().ShouldBe([overdue, general]);
        (await owner.GetExpenseListAsync($"period=month&categoryId={kira}&payment=toPay&jobId=general")).ExpenseIdsOf().ShouldBe([overdue]);
    }

    [Fact]
    public async Task AC6_SearchIsTurkishCaseInsensitive_istanbul_isik()
    {
        var organization = await factory.StartAsync("list-search");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var ulasim = await factory.CategoryIdAsync(organization, "Ulaşım");
        var supplier = await factory.AddExpenseAsync(organization, kira, 1m, "2026-12-01", paidOn: "2026-12-01", supplier: "İSTANBUL Nakliyat");
        var note = await factory.AddExpenseAsync(organization, kira, 2m, "2026-12-02", paidOn: "2026-12-02", note: "IŞIK armatürleri");
        var byCategory = await factory.AddExpenseAsync(organization, ulasim, 3m, "2026-12-03", paidOn: "2026-12-03");
        await factory.AddExpenseAsync(organization, kira, 4m, "2026-12-04", paidOn: "2026-12-04", supplier: "Başka", note: "başka");

        (await owner.GetExpenseListAsync("period=month&search=istanbul")).ExpenseIdsOf().ShouldBe([supplier]);
        (await owner.GetExpenseListAsync("period=month&search=ışık")).ExpenseIdsOf().ShouldBe([note]);
        (await owner.GetExpenseListAsync("period=month&search=I%C5%9EIK")).ExpenseIdsOf().ShouldBe([note]);
        (await owner.GetExpenseListAsync("period=month&search=ulaşım")).ExpenseIdsOf().ShouldBe([byCategory]);
        // Turkish rules: a capital I lower-cases to the dotless ı, so "ISTANBUL" does not find "İSTANBUL" (and the padding is trimmed).
        (await owner.GetExpenseListAsync("period=month&search=%20ISTANBUL%20")).ExpenseIdsOf().ShouldBe([]);
        (await owner.GetExpenseListAsync("period=month&search=yok-boyle-bir-sey")).GetProperty("count").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task AC6_PagesOf50_NewestFirst_TiesByCreated()
    {
        var organization = await factory.StartAsync("list-paging");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var created = new List<Guid>();
        var at = ExpenseTestData.Now.AddHours(-5);
        for (var index = 0; index < 55; index++)
        {
            // Days 1..5 of December, eleven per day, created one minute apart: ties on the date are broken by creation time.
            var day = (index / 11) + 1;
            created.Add(await factory.AddExpenseAsync(organization, kira, index + 1, $"2026-12-0{day}", paidOn: $"2026-12-0{day}", createdAt: at.AddMinutes(index)));
        }

        var first = await owner.GetExpenseListAsync("period=month&pageIndex=0");
        var second = await owner.GetExpenseListAsync("period=month&pageIndex=1");

        var expected = created.Select((id, index) => (id, day: (index / 11) + 1, index)).OrderByDescending(x => x.day).ThenByDescending(x => x.index).Select(x => x.id).ToList();
        first.ExpenseIdsOf().ShouldBe(expected.Take(50));
        second.ExpenseIdsOf().ShouldBe(expected.Skip(50));
        first.GetProperty("size").GetInt32().ShouldBe(50);
        first.GetProperty("pages").GetInt32().ShouldBe(2);
        first.GetProperty("hasNext").GetBoolean().ShouldBeTrue();
        first.GetProperty("hasPrevious").GetBoolean().ShouldBeFalse();
        second.GetProperty("hasNext").GetBoolean().ShouldBeFalse();
        second.GetProperty("hasPrevious").GetBoolean().ShouldBeTrue();
        first.GetProperty("count").GetInt32().ShouldBe(55);
        second.GetProperty("index").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task AC6_AMissingOrUnknownFilter_IsA400_NoDefaultIsGuessed()
    {
        var organization = await factory.StartAsync("list-bad-filters");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);

        foreach (var query in new[] { "", "period=week", "period=month&payment=late", "period=month&jobId=abc", "period=month&pageIndex=-1", "period=month&pageIndex=100001" })
        {
            var response = await owner.GetExpenseListResponseAsync(query);
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, query);
        }

        (await (await owner.GetExpenseListResponseAsync("")).FieldErrorsAsync())["Period"].ShouldHaveSingleItem();
    }

    [Fact]
    public async Task AC6_ItemsCarryTheJobAndTheStoredFields()
    {
        var organization = await factory.StartAsync("list-item-shape");
        var owner = await factory.SignedInAsync(organization.OwnerEmail);
        var kira = await factory.CategoryIdAsync(organization, "Kira");
        var job = await factory.AddJobAsync(organization, 1000m, "Hat otomasyonu");
        await factory.AddExpenseAsync(organization, kira, 12.5m, "2026-12-01", "TO_PAY", dueOn: "2026-12-03", jobId: job.Id, supplier: "Anka", note: "not");

        var item = (await owner.GetExpenseListAsync()).GetProperty("items").EnumerateArray().Single();

        item.GetProperty("job").GetProperty("number").GetString().ShouldBe(job.Number);
        item.GetProperty("job").GetProperty("title").GetString().ShouldBe("Hat otomasyonu");
        item.GetProperty("amount").GetRawText().ShouldBe("12.50");
        item.GetProperty("isOverdue").GetBoolean().ShouldBeTrue();
        item.GetProperty("overdueDays").GetInt32().ShouldBe(4);
        item.GetProperty("categoryId").GetGuid().ShouldBe(kira);
    }

    private static (string Key, string Label, string? From, string? To) Period(JsonElement list)
    {
        var period = list.GetProperty("period");
        return (period.GetProperty("key").GetString()!, period.GetProperty("label").GetString()!, period.GetProperty("from").GetString(), period.GetProperty("to").GetString());
    }
}
