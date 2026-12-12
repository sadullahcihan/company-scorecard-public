using CompanyScorecard.Application.Common.Exceptions;
using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Services.Repositories;

namespace CompanyScorecard.Application.Services;

/// <summary>Reads the organization's time zone once per request scope.</summary>
public sealed class OrganizationCalendar(
    ICurrentUser currentUser,
    IOrganizationRepository organizationRepository,
    TimeProvider timeProvider) : IOrganizationCalendar
{
    private TimeZoneInfo? _zone;

    public async Task<DateOnly> TodayAsync(CancellationToken cancellationToken) =>
        await ToLocalDateAsync(timeProvider.GetUtcNow(), cancellationToken);

    public async Task<DateOnly> ToLocalDateAsync(DateTimeOffset instant, CancellationToken cancellationToken)
    {
        var zone = await GetZoneAsync(cancellationToken);
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, zone).DateTime);
    }

    public async Task<DateTimeOffset> StartOfDayAsync(DateOnly date, CancellationToken cancellationToken)
    {
        var zone = await GetZoneAsync(cancellationToken);
        var midnight = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(midnight, zone.GetUtcOffset(midnight)).ToUniversalTime();
    }

    private async Task<TimeZoneInfo> GetZoneAsync(CancellationToken cancellationToken)
    {
        if (_zone is not null)
        {
            return _zone;
        }

        var organization = currentUser.OrganizationId is { } organizationId
            ? await organizationRepository.GetByIdAsync(organizationId, cancellationToken)
            : null;
        if (organization is null)
        {
            throw new AuthenticationFailedException(SecurityMessages.SessionEnded);
        }

        _zone = TimeZoneInfo.FindSystemTimeZoneById(organization.TimeZone);
        return _zone;
    }
}
