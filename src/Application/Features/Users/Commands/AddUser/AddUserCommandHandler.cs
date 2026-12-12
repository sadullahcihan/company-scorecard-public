using CompanyScorecard.Application.Features.Organizations;
using CompanyScorecard.Application.Features.Users.Constants;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Passwords;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using NArchitecture.Core.CrossCuttingConcerns.Exception.Types;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Users.Commands.AddUser;

/// <summary>
/// Refuses a taken e-mail key at once (any organization, any status, any letter case), hashes the password with the current hasher (spec 0013),
/// adds the user to the caller's organization (the context stamps it from the token; an organization id in the request is never read) with one
/// event, and answers with the whole list. Two parallel additions with one key meet the unique index at save; <c>Translate</c> turns that into
/// the same refusal, never a 500.
/// </summary>
public sealed class AddUserCommandHandler(
    IUserRepository userRepository,
    IPasswordCredentialHasher hasher,
    UserEventWriter eventWriter,
    UserListReader reader,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<AddUserCommand, UsersChangedResponse>
{
    public async Task<UsersChangedResponse> Handle(AddUserCommand request, CancellationToken cancellationToken)
    {
        var name = request.FullName!.Trim();
        var email = request.Email!.Trim();
        var role = Enum.Parse<Role>(request.Role!);

        if (await userRepository.EmailKeyInUseAsync(User.ToEmailKey(email), cancellationToken))
        {
            throw new ValidationException([new ValidationExceptionModel { Property = "Email", Errors = [UsersMessages.EmailInUse] }]);
        }

        var credential = hasher.Create(request.Password!);
        var user = new User
        {
            Id = Guid.CreateVersion7(timeProvider.GetUtcNow()),
            OrganizationId = currentUser.OrganizationId!.Value,
            FullName = name,
            Email = email,
            Role = role,
            PasswordHash = credential.Hash,
            PasswordSalt = credential.Salt,

            // Spec 0017, requirement 6: the Owner typed this password, so the user must replace it at the first sign-in.
            PasswordChangeRequired = true,
        };

        userRepository.Add(user);
        await eventWriter.WriteAddedAsync(user.Id, name, role, cancellationToken);
        await userRepository.SaveChangesAsync(cancellationToken);
        return await reader.ReadChangedAsync(user.Id, cancellationToken);
    }
}
