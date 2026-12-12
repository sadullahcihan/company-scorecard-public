using System.Diagnostics;
using CompanyScorecard.Integration.Tests.Infrastructure;
using Npgsql;
using Shouldly;
using static CompanyScorecard.Integration.Tests.Infrastructure.ApiClientExtensions;

namespace CompanyScorecard.Integration.Tests;

/// <summary>The response budget of plan 0009 (Risks): the list and a detail answer under two seconds at pilot scale.</summary>
[Trait("Category", "Integration")]
public class JobBudgetTests(ScorecardApiFactory factory) : IClassFixture<ScorecardApiFactory>
{
    private static readonly DateTimeOffset _now = new(2026, 12, 7, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Budget_TwoThousandJobsPerOrganization_ListAndDetailUnderTwoSeconds()
    {
        factory.Clock.SetUtcNow(_now);
        var first = await factory.CreateOrganizationAsync("budget-1");
        var second = await factory.CreateOrganizationAsync("budget-2");
        foreach (var organization in new[] { first, second })
        {
            await SeedAsync(organization);
        }

        var owner = await factory.SignedInAsync(first.OwnerEmail);

        // Warm the connection pool, the query plans and the JIT once, then measure.
        await owner.GetJobListAsync();

        var listWatch = Stopwatch.StartNew();
        var list = await owner.GetJobListAsync();
        listWatch.Stop();
        var overdueWatch = Stopwatch.StartNew();
        var overdue = await owner.GetJobListAsync("collection=overdue&status=all");
        overdueWatch.Stop();
        var searchWatch = Stopwatch.StartNew();
        await owner.GetJobListAsync("status=all&search=istanbul");
        searchWatch.Stop();
        var detailId = list.IdsOf()[0];
        var detailWatch = Stopwatch.StartNew();
        var detail = await owner.GetJobAsync(detailId);
        detailWatch.Stop();

        var closed = await owner.GetJobListAsync("status=closed");
        (list.GetProperty("count").GetInt32() + closed.GetProperty("count").GetInt32()).ShouldBe(2000); // open + COMPLETED
        closed.GetProperty("count").GetInt32().ShouldBeGreaterThan(0);
        list.GetProperty("items").GetArrayLength().ShouldBe(50);
        overdue.GetProperty("count").GetInt32().ShouldBeGreaterThan(0);
        detail.GetProperty("planItems").GetArrayLength().ShouldBe(4);
        TestContext.Current.SendDiagnosticMessage(
            $"budget: list {listWatch.ElapsedMilliseconds} ms, overdue {overdueWatch.ElapsedMilliseconds} ms, search {searchWatch.ElapsedMilliseconds} ms, detail {detailWatch.ElapsedMilliseconds} ms");
        listWatch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(2), $"list took {listWatch.ElapsedMilliseconds} ms");
        overdueWatch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(2), $"overdue list took {overdueWatch.ElapsedMilliseconds} ms");
        searchWatch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(2), $"search took {searchWatch.ElapsedMilliseconds} ms");
        detailWatch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(2), $"detail took {detailWatch.ElapsedMilliseconds} ms");
    }

    /// <summary>2,000 jobs × 4 items, each with an invoice; collections vary so jobs are open, partly paid, overdue and completed.</summary>
    private async Task SeedAsync(TestOrganization organization)
    {
        var finance = await factory.UserIdAsync(organization.FinanceEmail);
        var customerId = organization.CustomerId;
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(
            """
            INSERT INTO quotes (id, organization_id, number, year, customer_id, responsible_user_id, title, status, amount, valid_until,
                                current_revision, closed_at, closed_by_user_id, contract_amount, last_changed_at, created_at)
            SELECT gen_random_uuid(), @org, 'B-' || g, 2026, @customer, @owner, 'İstanbul iş ' || g, 'Won', 4000, DATE '2027-01-01',
                   0, now(), @owner, 4000, now() - (g || ' minutes')::interval, now()
            FROM generate_series(1, 2000) g;
            """,
            connection);
        command.Parameters.AddWithValue("org", organization.Id);
        command.Parameters.AddWithValue("customer", customerId);
        command.Parameters.AddWithValue("owner", organization.OwnerId);
        await command.ExecuteNonQueryAsync(Ct);

        await using var jobs = new NpgsqlCommand(
            """
            INSERT INTO jobs (id, organization_id, number, quote_id, customer_id, responsible_user_id, title, contract_amount, payment_term_days, last_changed_at, created_at)
            SELECT gen_random_uuid(), q.organization_id, 'IS-' || lpad(substring(q.number from 3)::text, 4, '0'), q.id, q.customer_id, q.responsible_user_id,
                   q.title, 4000, 30, q.last_changed_at, q.created_at
            FROM quotes q WHERE q.organization_id = @org AND q.number LIKE 'B-%';

            INSERT INTO plan_items (id, organization_id, job_id, position, name, type, expected_date, amount, created_at)
            SELECT gen_random_uuid(), j.organization_id, j.id, p, 'Taksit ' || p, 'Installment', DATE '2026-09-01' + (p * 10), 1000, now()
            FROM jobs j CROSS JOIN generate_series(1, 4) p WHERE j.organization_id = @org;

            INSERT INTO invoices (id, organization_id, job_id, plan_item_id, number, invoice_date, amount, payment_term_days, due_date, created_by_user_id, created_at)
            SELECT gen_random_uuid(), pi.organization_id, pi.job_id, pi.id, 'F-' || substr(pi.id::text, 1, 8) || '-' || substr(pi.organization_id::text, 1, 4),
                   DATE '2026-09-01' + (pi.position * 10), 1000, 30, DATE '2026-09-01' + (pi.position * 10) + 30, @finance, now()
            FROM plan_items pi WHERE pi.organization_id = @org;

            -- One job in five is fully collected (COMPLETED); the rest are paid by half or not at all (overdue or open).
            INSERT INTO collections (id, organization_id, job_id, invoice_id, collection_date, amount, created_by_user_id, created_at)
            SELECT gen_random_uuid(), i.organization_id, i.job_id, i.id, i.invoice_date,
                   CASE WHEN (abs(hashtext(i.job_id::text)) % 5) = 0 THEN 1000 ELSE 500 END, @finance, now()
            FROM invoices i WHERE i.organization_id = @org AND (abs(hashtext(i.job_id::text)) % 5) <> 1;
            """,
            connection);
        jobs.Parameters.AddWithValue("org", organization.Id);
        jobs.Parameters.AddWithValue("finance", finance);
        await jobs.ExecuteNonQueryAsync(Ct);

        // A bulk load is followed by statistics (autovacuum would do it within a minute in a real database).
        await using var analyze = new NpgsqlCommand("ANALYZE", connection);
        await analyze.ExecuteNonQueryAsync(Ct);
    }
}
