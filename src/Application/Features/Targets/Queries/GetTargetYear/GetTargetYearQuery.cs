using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Targets.Constants;
using CompanyScorecard.Application.Services;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.CrossCuttingConcerns.Exception.Types;
using NArchitecture.Core.Mediator;
using CoreValidationException = NArchitecture.Core.CrossCuttingConcerns.Exception.Types.ValidationException;

namespace CompanyScorecard.Application.Features.Targets.Queries.GetTargetYear;

/// <summary>
/// The Hedefler screen of one calendar year (spec 0016). <c>Year</c> is "current" or four digits and has no default; a year outside the
/// previous / current / next window is a 400. Owner, Finance and Viewer read it; Sales is refused (403).
/// </summary>
public sealed record GetTargetYearQuery(string? Year) : IRequest<TargetYearResponse>, ISecuredRequest
{
    public string[] Roles => RoleSets.TargetReaders;
}

public sealed class GetTargetYearQueryHandler(IOrganizationCalendar calendar, TargetYearReader reader)
    : IRequestHandler<GetTargetYearQuery, TargetYearResponse>
{
    public async Task<TargetYearResponse> Handle(GetTargetYearQuery request, CancellationToken cancellationToken)
    {
        var today = await calendar.TodayAsync(cancellationToken);
        var year = TargetYearWindow.Parse(request.Year, today);
        if (year is not { } selected || !TargetYearWindow.IsInside(selected, today))
        {
            throw new CoreValidationException([new ValidationExceptionModel { Property = "Year", Errors = [TargetsMessages.YearInvalid] }]);
        }

        return await reader.ReadAsync(selected, today, [], cancellationToken);
    }
}

public sealed class GetTargetYearQueryValidator : AbstractValidator<GetTargetYearQuery>
{
    public GetTargetYearQueryValidator()
    {
        RuleFor(q => q.Year).Must(year => year is TargetYearWindow.CurrentKey || (year is { Length: 4 } && year.All(char.IsAsciiDigit))).WithMessage(TargetsMessages.YearInvalid);
    }
}
