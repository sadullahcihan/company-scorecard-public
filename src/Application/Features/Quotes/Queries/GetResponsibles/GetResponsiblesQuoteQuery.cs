using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Quotes.Dtos;
using CompanyScorecard.Application.Services.Repositories;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Quotes.Queries.GetResponsibles;

/// <summary>The Owner and Sales users of the organization, by name, for the pipeline's "Responsible" filter.</summary>
public sealed record GetResponsiblesQuoteQuery : IRequest<IReadOnlyList<ResponsibleResponse>>, ISecuredRequest
{
    public string[] Roles => RoleSets.Readers;
}

public sealed class GetResponsiblesQuoteQueryHandler(IUserRepository userRepository)
    : IRequestHandler<GetResponsiblesQuoteQuery, IReadOnlyList<ResponsibleResponse>>
{
    public async Task<IReadOnlyList<ResponsibleResponse>> Handle(GetResponsiblesQuoteQuery request, CancellationToken cancellationToken)
    {
        var users = await userRepository.GetQuoteResponsiblesAsync(cancellationToken);
        return users.Select(u => new ResponsibleResponse(u.Id, u.FullName)).ToList();
    }
}
