using System.Globalization;
using CompanyScorecard.Application.Features.Quotes;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Persistence.Contexts;
using CompanyScorecard.Persistence.Repositories;

namespace CompanyScorecard.Persistence.Seeding.DemoTopUps;

/// <summary>
/// Spec 0008 demo data: per organization about 11 won, 5 lost and 3 abandoned quotes closed over the last 12 months
/// (one of each closed at <c>now</c>, so the first day of any month, quarter or year is filled) and six open quotes
/// aged 5, 20, 40, 55, 75 and 120 days, one past its validity date. Written the way the commands write them: numbers
/// from the counter, R0 once the quote left DRAFT, one event per create, send and closing.
/// </summary>
public sealed class KarneV1DemoTopUp : IDemoDataTopUp
{
    public const string MarkerKey = "karne-v1";

    private static readonly (string Title, decimal Amount)[] _catalog =
    [
        ("Üretim hattı modernizasyonu", 486000m),
        ("Yıllık bakım anlaşması", 72500m),
        ("Depo otomasyonu", 318400m),
        ("Enerji izleme sistemi", 129900m),
        ("Saha keşif ve raporlama", 38500m),
        ("Pano değişimi", 94200m),
        ("Yazılım lisansı ve kurulum", 156750m),
        ("Eğitim ve devreye alma", 24800m),
        ("Altyapı yenileme", 642000m),
        ("Kalite kontrol istasyonu", 207300m),
        ("Havalandırma revizyonu", 83600m),
        ("Aydınlatma projesi", 61250m),
        ("Su arıtma ünitesi", 275000m),
        ("Güvenlik kamerası sistemi", 47900m),
        ("Ofis tadilatı", 133400m),
        ("Proses ısıtma hattı", 398500m),
        ("Kompresör yenileme", 112800m),
        ("Dağıtım merkezi raf sistemi", 524000m),
        ("Ölçüm ve kalibrasyon seti", 31200m),
        ("Genişleme projesi etüdü", 88700m),
        ("Jeneratör bakım paketi", 56400m),
        ("Otopark düzenleme", 173900m),
        ("Atölye ekipmanı", 69300m),
        ("Soğutma sistemi", 244600m),
        ("Entegrasyon danışmanlığı", 99000m),
    ];

    // (closed N days ago, days between sending and closing, catalog index)
    private static readonly (int ClosedDaysAgo, int SentBeforeClose, int Item)[] _won =
        [(0, 12, 0), (3, 20, 1), (18, 15, 2), (40, 30, 3), (70, 25, 4), (100, 40, 5), (135, 20, 6), (170, 35, 7), (215, 18, 8), (260, 28, 9), (330, 45, 10)];

    private static readonly (int ClosedDaysAgo, int SentBeforeClose, int Item, LostReason Reason)[] _lost =
        [(0, 25, 11, LostReason.Price), (9, 14, 12, LostReason.Competitor), (55, 30, 13, LostReason.Timing), (125, 22, 14, LostReason.Price), (240, 40, 15, LostReason.Other)];

    private static readonly (int ClosedDaysAgo, int SentBeforeClose, int Item)[] _abandoned =
        [(0, 35, 16), (88, 50, 17), (195, 41, 18)];

    // (sent N days ago, validity from today in days, catalog index) — only the 55-day quote is past its validity date.
    private static readonly (int SentDaysAgo, int ValidDaysFromToday, int Item)[] _open =
        [(5, 25, 19), (20, 10, 20), (40, 4, 21), (55, -6, 22), (75, 12, 23), (120, 2, 24)];

    public string Key => MarkerKey;

    public async Task ApplyAsync(ScorecardDbContext context, DemoOrganization organization, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(organization.Organization.TimeZone);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);
        var written = new Writer(context, organization, now, zone);
        var index = 0;

        foreach (var (closedDaysAgo, sentBeforeClose, item) in _won)
        {
            await written.AddClosedAsync(QuoteStatus.Won, index++, item, closedDaysAgo, sentBeforeClose, null, cancellationToken);
        }

        foreach (var (closedDaysAgo, sentBeforeClose, item, reason) in _lost)
        {
            await written.AddClosedAsync(QuoteStatus.Lost, index++, item, closedDaysAgo, sentBeforeClose, reason, cancellationToken);
        }

        foreach (var (closedDaysAgo, sentBeforeClose, item) in _abandoned)
        {
            await written.AddClosedAsync(QuoteStatus.Abandoned, index++, item, closedDaysAgo, sentBeforeClose, null, cancellationToken);
        }

        foreach (var (sentDaysAgo, validDaysFromToday, item) in _open)
        {
            await written.AddOpenAsync(index++, item, sentDaysAgo, today.AddDays(validDaysFromToday), cancellationToken);
        }
    }

    private sealed class Writer(ScorecardDbContext context, DemoOrganization organization, DateTimeOffset now, TimeZoneInfo zone)
    {
        public Task AddClosedAsync(QuoteStatus status, int index, int item, int closedDaysAgo, int sentBeforeClose, LostReason? reason, CancellationToken cancellationToken)
        {
            var closedAt = now.AddDays(-closedDaysAgo);
            var sentAt = closedAt.AddDays(-sentBeforeClose);
            var validUntil = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(sentAt, zone).DateTime).AddDays(30);
            return AddAsync(status, index, item, sentAt, validUntil, closedAt, reason, cancellationToken);
        }

        public Task AddOpenAsync(int index, int item, int sentDaysAgo, DateOnly validUntil, CancellationToken cancellationToken) =>
            AddAsync(QuoteStatus.Sent, index, item, now.AddDays(-sentDaysAgo), validUntil, null, null, cancellationToken);

        private async Task AddAsync(
            QuoteStatus status,
            int index,
            int item,
            DateTimeOffset sentAt,
            DateOnly validUntil,
            DateTimeOffset? closedAt,
            LostReason? reason,
            CancellationToken cancellationToken)
        {
            var (title, amount) = _catalog[item];
            var responsible = index % 2 == 0 ? organization.Owner : organization.Sales;
            var customer = organization.Customers[index % organization.Customers.Count];
            var createdAt = sentAt.AddDays(-2);
            var year = TimeZoneInfo.ConvertTime(createdAt, zone).Year;
            var number = await QuoteNumberAllocator.NextAsync(context, organization.Organization.Id, year, cancellationToken);
            var numberText = string.Create(CultureInfo.InvariantCulture, $"TKF-{year}-{number:000}");
            const string scope = "Demo verisi (Karne)";

            var quote = new Quote
            {
                Id = Guid.CreateVersion7(createdAt),
                OrganizationId = organization.Organization.Id,
                Number = numberText,
                Year = year,
                CustomerId = customer.Id,
                ResponsibleUserId = responsible.Id,
                Title = title,
                Status = status,
                Amount = amount,
                ValidUntil = validUntil,
                ScopeNote = scope,
                CurrentRevision = 0,
                SentAt = sentAt,
                CreatedAt = createdAt,
                LastChangedAt = sentAt,
            };
            context.Quotes.Add(quote);
            AddEvent(quote, QuoteEventType.Created, QuoteEventDetails.Created(numberText), responsible, createdAt);

            // R0 exactly as the draft stood when it left DRAFT.
            context.QuoteRevisions.Add(new QuoteRevision
            {
                Id = Guid.CreateVersion7(createdAt),
                OrganizationId = quote.OrganizationId,
                QuoteId = quote.Id,
                Number = 0,
                Amount = amount,
                ValidUntil = validUntil,
                ScopeNote = scope,
                CreatedByUserId = responsible.Id,
                CreatedAt = createdAt,
            });
            AddEvent(quote, QuoteEventType.Sent, QuoteEventDetails.Sent(numberText), responsible, sentAt);

            if (closedAt is not { } closed)
            {
                return;
            }

            quote.ClosedAt = closed;
            quote.ClosedByUserId = organization.Owner.Id;
            quote.LastChangedAt = closed;
            switch (status)
            {
                case QuoteStatus.Won:
                    quote.ContractAmount = amount;
                    AddEvent(quote, QuoteEventType.Won, QuoteEventDetails.Won(numberText), organization.Owner, closed);
                    break;
                case QuoteStatus.Lost:
                    quote.LostReason = reason;
                    AddEvent(quote, QuoteEventType.Lost, QuoteEventDetails.Lost(numberText, reason!.Value), organization.Owner, closed);
                    break;
                default:
                    AddEvent(quote, QuoteEventType.Abandoned, QuoteEventDetails.Abandoned(numberText), organization.Owner, closed);
                    break;
            }
        }

        private void AddEvent(Quote quote, QuoteEventType type, string detail, User actor, DateTimeOffset at) =>
            context.EventLogs.Add(new EventLog
            {
                Id = Guid.CreateVersion7(at),
                OrganizationId = quote.OrganizationId,
                EntityType = QuoteEventWriter.EntityType,
                EntityId = quote.Id,
                Event = type.ToString(),
                ActorUserId = actor.Id,
                Detail = detail,
                CreatedAt = at,
            });
    }
}
