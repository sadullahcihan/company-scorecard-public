namespace CompanyScorecard.Persistence.Migrations;

/// <summary>
/// The backfill of the <c>JobsRevenue</c> migration (spec 0009 requirement 2), held in a constant so a test can run it a
/// second time. It gives every WON quote without a job its job, numbered per organization in closing order (then quote
/// number) after the organization's counter, writes one "JobCreated" event per job with no actor ("Sistem"), and
/// moves the counter to the highest number given. A quote that already has a job gets nothing, so a second run changes
/// nothing. Quote status is stored as the enum name ('Won').
/// </summary>
public static class JobsBackfillSql
{
    public const string Script = """
        WITH wins AS (
            SELECT q.id AS quote_id,
                   q.organization_id,
                   q.customer_id,
                   q.responsible_user_id,
                   q.title,
                   q.number AS quote_number,
                   COALESCE(q.contract_amount, q.amount) AS contract_amount,
                   COALESCE(q.closed_at, q.last_changed_at) AS closed_at,
                   row_number() OVER (PARTITION BY q.organization_id ORDER BY COALESCE(q.closed_at, q.last_changed_at), q.number) AS rn
            FROM quotes q
            WHERE q.status = 'Won'
              AND NOT EXISTS (SELECT 1 FROM jobs j WHERE j.quote_id = q.id)
        ),
        numbered AS (
            SELECT w.*,
                   'IS-' || lpad((COALESCE(c.last_number, 0) + w.rn)::text, 3, '0') AS number
            FROM wins w
            LEFT JOIN job_number_counters c ON c.organization_id = w.organization_id
        ),
        inserted AS (
            INSERT INTO jobs (id, organization_id, number, quote_id, customer_id, responsible_user_id, title,
                              contract_amount, payment_term_days, last_changed_at, created_at)
            SELECT gen_random_uuid(), n.organization_id, n.number, n.quote_id, n.customer_id, n.responsible_user_id, n.title,
                   n.contract_amount, 30, n.closed_at, n.closed_at
            FROM numbered n
            RETURNING id, organization_id, number, quote_id, contract_amount, created_at
        ),
        logged AS (
            INSERT INTO event_logs (id, organization_id, entity_type, entity_id, event, actor_user_id, detail, created_at)
            SELECT gen_random_uuid(), i.organization_id, 'Job', i.id, 'JobCreated', NULL,
                   'job=' || i.number || '; quote=' || (SELECT q.number FROM quotes q WHERE q.id = i.quote_id)
                       || '; amount=' || i.contract_amount::text,
                   i.created_at
            FROM inserted i
        )
        INSERT INTO job_number_counters (organization_id, last_number)
        SELECT i.organization_id, max(substring(i.number FROM 4)::int)
        FROM inserted i
        GROUP BY i.organization_id
        ON CONFLICT (organization_id) DO UPDATE
            SET last_number = GREATEST(job_number_counters.last_number, EXCLUDED.last_number);
        """;
}
