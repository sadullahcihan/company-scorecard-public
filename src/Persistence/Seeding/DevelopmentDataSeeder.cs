using CompanyScorecard.Application.Features.Quotes;
using CompanyScorecard.Application.Services.Passwords;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Persistence.Contexts;
using CompanyScorecard.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace CompanyScorecard.Persistence.Seeding;

/// <summary>
/// Demo data for Development only. <see cref="SeedAsync"/>: two organizations, each with an Owner, a Sales,
/// a Finance and a Viewer user and three customers — organizations and users are added when missing, customers
/// only with a new organization. <see cref="SeedDemoQuotesAsync"/> (Development start-up only; integration
/// tests seed their own data): per organization that has no quotes, four more customers and 13 quotes
/// covering every status (spec 0006, amendment A-1). Both are idempotent.
/// </summary>
public class DevelopmentDataSeeder(ScorecardDbContext context, IPasswordCredentialHasher hasher)
{
    private static readonly OrganizationSpec[] _organizations =
    [
        new(
            "Boreas Mühendislik A.Ş.",
            [
                new("selim@boreas.com.tr", "Selim Aydın", Role.Owner),
                new("burcu@boreas.com.tr", "Burcu Demir", Role.Sales),
                new("kerem@boreas.com.tr", "Kerem Arslan", Role.Finance),
                new("ayse@boreas.com.tr", "Ayşe Kara", Role.Viewer),
            ],
            [
                new("Ege Enerji A.Ş.", "Can Öztürk", ["enerji", "kilit müşteri"]),
                new("Marmara Tekstil San. Ltd.", "Zeynep Arslan", ["tekstil"]),
                new("Anadolu Gıda Ltd. Şti.", "Burak Çelik", ["gıda", "yeni"]),
            ],
            [
                new("İstanbul Liman İşletmeleri A.Ş.", "Melih Tan", ["liman", "kilit müşteri"]),
                new("Işık Otomotiv Yan Sanayi", "Gül Erdem", ["otomotiv"]),
                new("Akdeniz Seracılık Koop.", "Hasan Polat", ["tarım", "yeni"]),
                new("Çukurova Çimento A.Ş.", "Nur Yalçın", ["çimento", "enerji"]),
            ],
            [
                new("Fabrika otomasyonu", 395000m, "Hat kontrol yazılımı ve saha kurulumu"),
                new("Enerji verimliliği etüdü", 128500m, "Üç tesis için ölçüm ve rapor"),
                new("Kazan dairesi yenileme", 742000m, "Anahtar teslim kazan ve boru hattı"),
                new("Bakım sözleşmesi (yıllık)", 96000m, "Aylık periyodik bakım"),
                new("Pano ve kablolama", 214750m, "Dağıtım panoları ve kablo tavaları"),
                new("SCADA entegrasyonu", 468000m, "Mevcut PLC'lerin izleme sistemine bağlanması"),
                new("Soğutma kulesi revizyonu", 183300m, "Dolgu ve fan değişimi"),
                new("Isı geri kazanım hattı", 559900m, "Baca gazından proses suyu ısıtma"),
                new("Havalandırma projesi", 77400m, "Uygulama projesi ve keşif"),
                new("Jeneratör kurulumu", 305000m, "500 kVA jeneratör, ATS ve montaj"),
                new("Aydınlatma dönüşümü", 142600m, "LED dönüşümü, 3 depo"),
                new("Kompresör odası", 261800m, "Sıkıştırılmış hava hattı yenileme"),
                new("Kalite ölçüm cihazları", 54200m, "Kalibrasyonlu ölçüm seti"),
            ]),
        new(
            "Kuzey Yapı Ltd. Şti.",
            [
                new("mert@kuzeyyapi.com.tr", "Mert Yılmaz", Role.Owner),
                new("deniz@kuzeyyapi.com.tr", "Deniz Aksoy", Role.Sales),
                new("ozlem@kuzeyyapi.com.tr", "Özlem Kaya", Role.Finance),
                new("elif@kuzeyyapi.com.tr", "Elif Şahin", Role.Viewer),
            ],
            [
                new("Karadeniz Lojistik A.Ş.", "Deniz Koç", ["lojistik"]),
                new("İç Anadolu Yapı Kooperatifi", "Hakan Güneş", ["kooperatif", "kilit müşteri"]),
                new("Trakya Tarım Ürünleri Ltd.", "Selin Aksoy", ["tarım"]),
            ],
            [
                new("Ege Konut Yatırım A.Ş.", "Tuna Bilgin", ["konut", "kilit müşteri"]),
                new("Işıklar Eğitim Vakfı", "Aylin Özkan", ["eğitim"]),
                new("Bosphorus Otelcilik", "Cem Uysal", ["turizm", "yeni"]),
                new("Anıt Belediyesi", "Fatma Gür", ["kamu"]),
            ],
            [
                new("Depo binası kaba inşaat", 4850000m, "2 500 m² çelik karkas depo"),
                new("Ofis kat tadilatı", 635000m, "Üç kat iç mimari ve tesisat"),
                new("Okul bahçesi düzenleme", 312400m, "Peyzaj ve oyun alanı"),
                new("Otel cephe yenileme", 1280000m, "Giydirme cephe değişimi"),
                new("Yol ve altyapı", 2190000m, "Parsel içi yol, yağmur suyu hattı"),
                new("Konut sitesi ortak alanları", 845000m, "Havuz, otopark ve çevre düzeni"),
                new("Fabrika zemin kaplama", 276500m, "Epoksi zemin, 1 800 m²"),
                new("Çatı yalıtımı", 189900m, "Membran ve ısı yalıtımı"),
                new("Prefabrik ofis", 410000m, "Şantiye ofisi, 8 modül"),
                new("Cephe boyası", 98700m, "Dış cephe boya ve iskele"),
                new("Mutfak tadilatı (otel)", 523000m, "Endüstriyel mutfak yenileme"),
                new("İstinat duvarı", 367800m, "Betonarme istinat, 120 m"),
                new("Asansör kuyusu", 148000m, "Mevcut binaya asansör kuyusu"),
            ]),
    ];

    /// <summary>The 13 demo quotes (statuses and revision chains); titles and amounts come from the organization's list, in order.</summary>
    private static readonly QuoteSpec[] _quotes =
    [
        // Closed history, oldest first.
        new(0, true, 59, 58, [], QuoteStatus.Won, 40, null, null, null),
        new(1, false, 55, 53, [new(50, 1.08m, "Teslim kapsamı genişletildi", 25)], QuoteStatus.Won, 34, null, null, null),
        new(2, true, 52, 50, [new(44, 0.92m, "İndirim talebi", 20)], QuoteStatus.Lost, 30, LostReason.Price, "Rakip yaklaşık %12 daha ucuz", null),
        new(3, true, 47, 45, [], QuoteStatus.Lost, 22, LostReason.Competitor, null, null),
        new(4, false, 40, 38, [], QuoteStatus.Lost, 12, LostReason.Timing, "Bütçe önümüzdeki yıla kaydı", null),
        new(5, true, 45, 43, [], QuoteStatus.Abandoned, 25, null, null, null),
        new(6, false, 21, null, [], QuoteStatus.Abandoned, 15, null, null, null),

        // Open pipeline.
        new(7, true, 44, 41, [new(30, 0.95m, "Fiyat güncellendi", 25), new(14, 1.04m, "Kapsama bakım eklendi", 30)], QuoteStatus.RevisedSent, null, null, null, 30),
        new(8, false, 27, 25, [new(9, 1.06m, "Termin değişti", 20)], QuoteStatus.RevisedSent, null, null, null, 20),
        new(9, true, 18, 16, [], QuoteStatus.Sent, null, null, null, 20),
        new(10, true, 59, 58, [], QuoteStatus.Sent, null, null, null, -5),
        new(11, false, 4, 3, [], QuoteStatus.Sent, null, null, null, 27),
        new(12, true, 2, null, [], QuoteStatus.Draft, null, null, null, 28),
    ];

    public async Task SeedAsync(DevelopmentSeedPasswords passwords, CancellationToken cancellationToken = default)
    {
        foreach (var spec in _organizations)
        {
            var organization = await context.Organizations.SingleOrDefaultAsync(o => o.Name == spec.Name, cancellationToken);
            var isNew = organization is null;
            if (organization is null)
            {
                organization = new Organization { Id = Guid.CreateVersion7(), Name = spec.Name };
                context.Organizations.Add(organization);
            }

            // T-2 — written reason for IgnoreQueryFilters: Development seeding runs before any user is signed in, so
            // the tenant filter would hide every row. Only this organization's e-mail addresses are read (to add
            // the users that are missing); DevelopmentSeedTests/AC_Seeder checks each seeded row belongs to its own organization.
            var knownEmails = isNew
                ? []
                : await context.Users.IgnoreQueryFilters().Where(u => u.OrganizationId == organization.Id).Select(u => u.Email).ToListAsync(cancellationToken);

            foreach (var user in spec.Users.Where(u => !knownEmails.Contains(u.Email, StringComparer.Ordinal)))
            {
                var password = user.Role is Role.Owner or Role.Sales ? passwords.Owner : passwords.Viewer;
                context.Users.Add(CreateUser(organization, user.Email, user.FullName, user.Role, password));
            }

            if (isNew)
            {
                context.Customers.AddRange(spec.BaseCustomers.Select(c => CreateCustomer(organization, c)));
            }
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Development only (spec 0017, requirement 14): a seed user — one of this seeder's own e-mail addresses — whose stored credential is not
    /// in the current format (the removed legacy format of spec 0005) gets a current one made from the configured seed password for its role.
    /// Only the two credential columns of that row change, and only while they still hold what was read (compare-and-swap); seed users
    /// already current, every other user and every other column stay byte-identical, so a second start rewrites nothing. Returns how many
    /// were repaired. Called by <see cref="DevelopmentDatabaseInitializer"/> alone — nothing outside Development rewrites a credential.
    /// </summary>
    public async Task<int> RepairSeedCredentialsAsync(DevelopmentSeedPasswords passwords, CancellationToken cancellationToken = default)
    {
        var seeds = _organizations.SelectMany(o => o.Users).ToDictionary(u => u.Email, StringComparer.Ordinal);
        var emails = seeds.Keys.ToList();

        // T-2 — written reason for IgnoreQueryFilters: Development start-up has no signed-in user; only the seeder's own e-mail addresses
        // are read, matched exactly. The write is UserRepository.TryReplaceCredentialAsync (one row by id, the two credential columns).
        var users = await context.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => emails.Contains(u.Email))
            .Select(u => new { u.Id, u.Email, u.PasswordHash, u.PasswordSalt })
            .ToListAsync(cancellationToken);

        var repaired = 0;
        var repository = new UserRepository(context);
        foreach (var user in users)
        {
            // Byte-exact, case-sensitive even if a database collation ever compared otherwise.
            if (!seeds.TryGetValue(user.Email, out var seed)
                || PasswordCredentialFormat.Describe(new PasswordCredential(user.PasswordHash, user.PasswordSalt)).Kind == PasswordCredentialKind.IdentityV3)
            {
                continue;
            }

            var password = seed.Role is Role.Owner or Role.Sales ? passwords.Owner : passwords.Viewer;
            if (await repository.TryReplaceCredentialAsync(user.Id, user.PasswordHash, hasher.Create(password), cancellationToken))
            {
                repaired++;
            }
        }

        return repaired;
    }

    /// <summary>
    /// A filled pipeline for each demo organization that has no quotes yet. Written the way the commands write
    /// them: numbers from the counter, R0 only once the quote left DRAFT, one event log entry per create, send,
    /// revision and closing; dates are relative to the clock so the screen always looks current.
    /// </summary>
    public async Task SeedDemoQuotesAsync(TimeProvider timeProvider, CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow();
        var zone = TimeZoneInfo.FindSystemTimeZoneById(Organization.DefaultTimeZone);

        foreach (var spec in _organizations)
        {
            var organization = await context.Organizations.SingleOrDefaultAsync(o => o.Name == spec.Name, cancellationToken);
            if (organization is null)
            {
                continue;
            }

            // T-2 — written reason: no signed-in user at start-up; the check is scoped to the one organization being seeded.
            if (await context.Quotes.IgnoreQueryFilters().AnyAsync(q => q.OrganizationId == organization.Id, cancellationToken))
            {
                continue;
            }

            var users = await context.Users.IgnoreQueryFilters().Where(u => u.OrganizationId == organization.Id).ToListAsync(cancellationToken);
            var owner = users.Single(u => u.Role == Role.Owner);
            var sales = users.Single(u => u.Role == Role.Sales);
            var existingTitles = (await context.Customers.IgnoreQueryFilters().Where(c => c.OrganizationId == organization.Id).ToListAsync(cancellationToken))
                .ToDictionary(c => c.Title, StringComparer.Ordinal);

            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            foreach (var extra in spec.ExtraCustomers.Where(c => !existingTitles.ContainsKey(c.Title)))
            {
                var customer = CreateCustomer(organization, extra);
                context.Customers.Add(customer);
                existingTitles[extra.Title] = customer;
            }

            var customers = spec.BaseCustomers.Concat(spec.ExtraCustomers).Select(c => existingTitles[c.Title]).ToList();
            var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(now, zone).DateTime);

            for (var i = 0; i < _quotes.Length; i++)
            {
                var quoteSpec = _quotes[i];
                var (title, baseAmount, scope) = (spec.QuoteTitles[i].Title, spec.QuoteTitles[i].Amount, spec.QuoteTitles[i].Scope);
                var responsible = quoteSpec.BySales ? sales : owner;
                var customer = customers[(i + quoteSpec.CustomerIndexOffset) % customers.Count];
                await AddQuoteAsync(organization, quoteSpec, title, baseAmount, scope, customer, responsible, owner, today, now, zone, cancellationToken);
            }

            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
    }

    private async Task AddQuoteAsync(
        Organization organization,
        QuoteSpec spec,
        string title,
        decimal baseAmount,
        string scope,
        Customer customer,
        User responsible,
        User owner,
        DateOnly today,
        DateTimeOffset now,
        TimeZoneInfo zone,
        CancellationToken cancellationToken)
    {
        var createdAt = now.AddDays(-spec.CreatedDaysAgo);
        var year = TimeZoneInfo.ConvertTime(createdAt, zone).Year;
        var number = await QuoteNumberAllocator.NextAsync(context, organization.Id, year, cancellationToken);
        var numberText = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"TKF-{year}-{number:000}");

        var baseValidUntil = today.AddDays(spec.ValidDaysFromToday ?? (10 - (spec.ClosedDaysAgo ?? 0)));
        var quote = new Quote
        {
            Id = Guid.CreateVersion7(createdAt),
            OrganizationId = organization.Id,
            Number = numberText,
            Year = year,
            CustomerId = customer.Id,
            ResponsibleUserId = responsible.Id,
            Title = title,
            Status = spec.Status,
            Amount = baseAmount,
            ValidUntil = baseValidUntil,
            ScopeNote = scope,
            CurrentRevision = 0,
            CreatedAt = createdAt,
            LastChangedAt = createdAt,
        };
        context.Quotes.Add(quote);
        AddEvent(quote, QuoteEventType.Created, QuoteEventDetails.Created(numberText), responsible, createdAt);

        var sentAt = spec.SentDaysAgo is { } sentDaysAgo ? now.AddDays(-sentDaysAgo) : (DateTimeOffset?)null;
        var leftDraftAt = sentAt ?? (spec.Status == QuoteStatus.Abandoned ? now.AddDays(-spec.ClosedDaysAgo!.Value) : (DateTimeOffset?)null);
        if (leftDraftAt is not null)
        {
            // R0 exactly as the draft stood when it left DRAFT.
            AddRevision(quote, 0, baseAmount, baseValidUntil, scope, null, responsible, createdAt);
        }

        if (sentAt is { } sent)
        {
            quote.SentAt = sent;
            quote.LastChangedAt = sent;
            AddEvent(quote, QuoteEventType.Sent, QuoteEventDetails.Sent(numberText), responsible, sent);
        }

        foreach (var (revision, index) in spec.Revisions.Select((r, i) => (r, i + 1)))
        {
            var at = now.AddDays(-revision.DaysAgo);
            var amount = decimal.Round(baseAmount * revision.AmountFactor, 0, MidpointRounding.AwayFromZero);
            var validUntil = today.AddDays(revision.ValidDaysFromToday);
            AddRevision(quote, index, amount, validUntil, scope, revision.Note, responsible, at);
            quote.CurrentRevision = index;
            quote.Amount = amount;
            quote.ValidUntil = validUntil;
            quote.LastChangedAt = at;
            AddEvent(quote, QuoteEventType.Revised, QuoteEventDetails.Revised(numberText, index), responsible, at);
        }

        if (spec.ClosedDaysAgo is { } closedDaysAgo)
        {
            var closedAt = now.AddDays(-closedDaysAgo);
            quote.ClosedAt = closedAt;
            quote.ClosedByUserId = owner.Id;
            quote.LastChangedAt = closedAt;
            switch (spec.Status)
            {
                case QuoteStatus.Won:
                    quote.ContractAmount = quote.Amount;
                    AddEvent(quote, QuoteEventType.Won, QuoteEventDetails.Won(numberText), owner, closedAt);
                    break;
                case QuoteStatus.Lost:
                    quote.LostReason = spec.LostReason;
                    quote.LostNote = spec.LostNote;
                    AddEvent(quote, QuoteEventType.Lost, QuoteEventDetails.Lost(numberText, spec.LostReason!.Value), owner, closedAt);
                    break;
                default:
                    AddEvent(quote, QuoteEventType.Abandoned, QuoteEventDetails.Abandoned(numberText), owner, closedAt);
                    break;
            }
        }
    }

    private void AddRevision(Quote quote, int number, decimal amount, DateOnly validUntil, string? scope, string? note, User by, DateTimeOffset at) =>
        context.QuoteRevisions.Add(new QuoteRevision
        {
            Id = Guid.CreateVersion7(at),
            OrganizationId = quote.OrganizationId,
            QuoteId = quote.Id,
            Number = number,
            Amount = amount,
            ValidUntil = validUntil,
            ScopeNote = scope,
            ChangeNote = note,
            CreatedByUserId = by.Id,
            CreatedAt = at,
        });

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

    private User CreateUser(Organization organization, string email, string fullName, Role role, string password)
    {
        var credential = hasher.Create(password);
        return new User
        {
            OrganizationId = organization.Id,
            Email = email,
            FullName = fullName,
            Role = role,
            PasswordHash = credential.Hash,
            PasswordSalt = credential.Salt,
        };
    }

    private static Customer CreateCustomer(Organization organization, CustomerSpec spec) =>
        new() { Id = Guid.CreateVersion7(), OrganizationId = organization.Id, Title = spec.Title, Contact = spec.Contact, Tags = [.. spec.Tags] };

    private sealed record UserSpec(string Email, string FullName, Role Role);

    private sealed record CustomerSpec(string Title, string Contact, string[] Tags);

    private sealed record QuoteTitleSpec(string Title, decimal Amount, string Scope);

    private sealed record RevisionSpec(int DaysAgo, decimal AmountFactor, string Note, int ValidDaysFromToday);

    /// <param name="CustomerIndexOffset">Spreads the quotes over the seven customers.</param>
    /// <param name="BySales">Responsible is the Sales user (else the Owner); the Owner closes every closed quote.</param>
    private sealed record QuoteSpec(
        int CustomerIndexOffset,
        bool BySales,
        int CreatedDaysAgo,
        int? SentDaysAgo,
        RevisionSpec[] Revisions,
        QuoteStatus Status,
        int? ClosedDaysAgo,
        LostReason? LostReason,
        string? LostNote,
        int? ValidDaysFromToday);

    private sealed record OrganizationSpec(
        string Name,
        UserSpec[] Users,
        CustomerSpec[] BaseCustomers,
        CustomerSpec[] ExtraCustomers,
        QuoteTitleSpec[] QuoteTitles);
}
