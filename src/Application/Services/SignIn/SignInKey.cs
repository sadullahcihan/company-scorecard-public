using System.Security.Cryptography;
using System.Text;
using CompanyScorecard.Domain.Entities;

namespace CompanyScorecard.Application.Services.SignIn;

/// <summary>
/// The key failed attempts are counted under (spec 0017, Definitions): the SHA-256 of the address key (<see cref="User.ToEmailKey"/>), so
/// letter-case variants share one counter and an address typed by anyone — a user's or not — is never stored (plan R1).
/// </summary>
public static class SignInKey
{
    public static byte[] Of(string email) => SHA256.HashData(Encoding.UTF8.GetBytes(User.ToEmailKey(email)));
}
