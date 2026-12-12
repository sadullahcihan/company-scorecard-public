using CompanyScorecard.Domain.Entities;

namespace CompanyScorecard.Application.Services;

public sealed record AccessTokenResult(string Token, DateTimeOffset ExpiresAt);

/// <summary>Issues the 15-minute access token carrying user id, organization and role.</summary>
public interface IAccessTokenFactory
{
    AccessTokenResult Create(User user);
}
