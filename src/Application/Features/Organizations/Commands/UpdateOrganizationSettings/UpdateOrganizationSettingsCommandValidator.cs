using CompanyScorecard.Application.Features.Organizations.Constants;
using FluentValidation;

namespace CompanyScorecard.Application.Features.Organizations.Commands.UpdateOrganizationSettings;

public sealed class UpdateOrganizationSettingsCommandValidator : AbstractValidator<UpdateOrganizationSettingsCommand>
{
    public UpdateOrganizationSettingsCommandValidator()
    {
        RuleFor(c => c.Name)
            .Must(name => !string.IsNullOrWhiteSpace(name)).WithMessage(OrganizationsMessages.NameRequired)
            .Must(name => string.IsNullOrWhiteSpace(name) || name.Trim().Length <= OrganizationsMessages.NameMaxLength).WithMessage(OrganizationsMessages.NameTooLong);
        RuleFor(c => c.FiscalYearStartMonth)
            .Must(month => month is >= 1 and <= 12).WithMessage(OrganizationsMessages.FiscalYearStartMonthInvalid);
        RuleFor(c => c.Version)
            .Must(version => version is not null).WithMessage(OrganizationsMessages.VersionRequired);
    }
}
