using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Customers.Rules;
using CompanyScorecard.Application.Features.Quotes.Dtos;
using CompanyScorecard.Application.Features.Quotes.Rules;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Quotes.Commands.Create;

/// <summary>
/// No organization or responsible here: both come from the token. <c>Amount</c> is null when the body's
/// amount was not a JSON number (the validator then answers per field); <c>ValidUntil</c> null when missing.
/// </summary>
public sealed record CreateQuoteCommand(Guid? CustomerId, string? Title, decimal? Amount, DateOnly? ValidUntil, string? ScopeNote)
    : IRequest<QuoteDetailResponse>, ISecuredRequest, ITransactionalRequest
{
    public string[] Roles => RoleSets.QuoteWriters;
}

public sealed class CreateQuoteCommandHandler(
    IQuoteRepository quoteRepository,
    ICustomerRepository customerRepository,
    IQuoteNumberAllocator numberAllocator,
    IOrganizationCalendar calendar,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    QuoteBusinessRules quoteRules,
    CustomerBusinessRules customerRules,
    QuoteEventWriter eventWriter,
    QuoteReader reader) : IRequestHandler<CreateQuoteCommand, QuoteDetailResponse>
{
    public async Task<QuoteDetailResponse> Handle(CreateQuoteCommand request, CancellationToken cancellationToken)
    {
        // The validator guarantees these; the customer of another organization is simply not found (404).
        var customer = await customerRepository.GetByIdAsync(request.CustomerId!.Value, cancellationToken);
        customerRules.CustomerShouldExist(customer);

        var today = await calendar.TodayAsync(cancellationToken);
        quoteRules.ValidUntilShouldNotBeBeforeToday(request.ValidUntil!.Value, today);

        // The numbering year is the creation date's year in the organization's time zone (BR-1).
        var number = await numberAllocator.NextAsync(today.Year, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var quote = new Quote
        {
            Id = Guid.CreateVersion7(now),
            Number = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"TKF-{today.Year}-{number:000}"),
            Year = today.Year,
            CustomerId = customer.Id,
            ResponsibleUserId = currentUser.UserId!.Value,
            Title = request.Title!.Trim(),
            Status = QuoteStatus.Draft,
            Amount = request.Amount!.Value,
            ValidUntil = request.ValidUntil.Value,
            ScopeNote = request.ScopeNote,
            CurrentRevision = 0,
            LastChangedAt = now,
        };

        await quoteRepository.AddAsync(quote, cancellationToken);
        await eventWriter.WriteAsync(quote, QuoteEventType.Created, QuoteEventDetails.Created(quote.Number), cancellationToken);
        await quoteRepository.SaveChangesAsync(cancellationToken);
        return await reader.GetDetailAsync(quote.Id, cancellationToken);
    }
}

public sealed class CreateQuoteCommandValidator : AbstractValidator<CreateQuoteCommand>
{
    public CreateQuoteCommandValidator()
    {
        RuleFor(c => c.CustomerId).MustBeAnExistingCustomerReference();
        RuleFor(c => c.Title).MustBeAQuoteTitle();
        RuleFor(c => c.Amount).MustBeAQuoteAmount();
        RuleFor(c => c.ValidUntil).MustHaveAValidity();
        RuleFor(c => c.ScopeNote).MustBeAScopeNote();
    }
}
