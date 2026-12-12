using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Customers.Rules;
using CompanyScorecard.Application.Features.Quotes.Dtos;
using CompanyScorecard.Application.Features.Quotes.Rules;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Quotes.Commands.UpdateDraft;

/// <summary>A draft's edit overwrites R0 (spec 0006 requirement 3). <c>Version</c> is the xmin the caller read.</summary>
public sealed record UpdateDraftQuoteCommand(
    Guid Id,
    Guid? CustomerId,
    string? Title,
    decimal? Amount,
    DateOnly? ValidUntil,
    string? ScopeNote,
    uint? Version) : IRequest<QuoteDetailResponse>, ISecuredRequest, ITransactionalRequest
{
    public string[] Roles => RoleSets.QuoteWriters;
}

public sealed class UpdateDraftQuoteCommandHandler(
    IQuoteRepository quoteRepository,
    ICustomerRepository customerRepository,
    IOrganizationCalendar calendar,
    TimeProvider timeProvider,
    QuoteBusinessRules quoteRules,
    CustomerBusinessRules customerRules,
    QuoteReader reader) : IRequestHandler<UpdateDraftQuoteCommand, QuoteDetailResponse>
{
    public async Task<QuoteDetailResponse> Handle(UpdateDraftQuoteCommand request, CancellationToken cancellationToken)
    {
        var quote = await quoteRepository.GetByIdAsync(request.Id, cancellationToken);
        quoteRules.QuoteShouldExist(quote);
        quoteRules.QuoteShouldBeDraftForEdit(quote);

        var customer = await customerRepository.GetByIdAsync(request.CustomerId!.Value, cancellationToken);
        customerRules.CustomerShouldExist(customer);
        quoteRules.ValidUntilShouldNotBeBeforeToday(request.ValidUntil!.Value, await calendar.TodayAsync(cancellationToken));

        quote.CustomerId = customer.Id;
        quote.Title = request.Title!.Trim();
        quote.Amount = request.Amount!.Value;
        quote.ValidUntil = request.ValidUntil.Value;
        quote.ScopeNote = request.ScopeNote;
        quote.LastChangedAt = timeProvider.GetUtcNow();

        quoteRepository.ExpectVersion(quote, request.Version!.Value);
        await quoteRepository.SaveChangesAsync(cancellationToken);
        return await reader.GetDetailAsync(quote.Id, cancellationToken);
    }
}

public sealed class UpdateDraftQuoteCommandValidator : AbstractValidator<UpdateDraftQuoteCommand>
{
    public UpdateDraftQuoteCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.CustomerId).MustBeAnExistingCustomerReference();
        RuleFor(c => c.Title).MustBeAQuoteTitle();
        RuleFor(c => c.Amount).MustBeAQuoteAmount();
        RuleFor(c => c.ValidUntil).MustHaveAValidity();
        RuleFor(c => c.ScopeNote).MustBeAScopeNote();
        RuleFor(c => c.Version).MustCarryAVersion();
    }
}
