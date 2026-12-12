using System.Diagnostics.CodeAnalysis;
using CompanyScorecard.Application.Common.Exceptions;
using CompanyScorecard.Application.Features.Auth.Constants;
using CompanyScorecard.Application.Services.Passwords;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using NArchitecture.Core.Application.Rules;

namespace CompanyScorecard.Application.Features.Auth.Rules;

public class AuthBusinessRules(IPasswordCredentialHasher hasher) : BaseBusinessRules
{
    /// <summary>
    /// Unknown e-mail (including a different letter case — e-mails match exactly) and wrong password
    /// fail the same way, with the same message. An unknown e-mail costs exactly one verification of the
    /// dummy credential, which is at the current parameters (CB-5). A stored credential that is not in the current
    /// format (the removed legacy format of spec 0005 included) never signs in and costs the same one dummy verification
    /// (spec 0017, requirement 13). Returns what the handler needs to decide on an upgrade (CB-3):
    /// <see cref="PasswordCheck.Success"/> or <see cref="PasswordCheck.SuccessUpgradeNeeded"/>.
    /// </summary>
    public PasswordCheck UserShouldExistAndPasswordShouldMatch([NotNull] User? user, string password)
    {
        var check = VerifyOrDummy(user, password);

        // A deactivated user fails the same way as a wrong password, and only after the one verification above, so neither the
        // body nor the timing tells them apart (spec 0012, requirement 8, AC-6).
        if (user is null || check == PasswordCheck.Failed || user.Status != UserStatus.Active)
        {
            throw new AuthenticationFailedException(AuthMessages.InvalidCredentials);
        }

        return check;
    }

    /// <summary>Exactly one verification at the current parameters for a missing user or a non-current credential; never a success for either.</summary>
    public PasswordCheck VerifyOrDummy(User? user, string password)
    {
        var stored = user is null ? null : new PasswordCredential(user.PasswordHash, user.PasswordSalt);
        if (stored is null || PasswordCredentialFormat.Describe(stored).Kind != PasswordCredentialKind.IdentityV3)
        {
            _ = hasher.Verify(hasher.Dummy, password);
            return PasswordCheck.Failed;
        }

        return hasher.Verify(stored, password);
    }
}
