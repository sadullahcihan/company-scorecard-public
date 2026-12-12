using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Quotes.Constants;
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

namespace CompanyScorecard.Application.Features.Quotes.Commands.AddRevision;

/// <summary>A change of amount, validity or scope of a sent quote: revision R(n+1) with a required change note.</summary>
public sealed record AddQuoteRevisionCommand(
    Guid Id,
    decimal? Amount,
    DateOnly? ValidUntil,
    string? ScopeNote,
    string? ChangeNote,
    uint? Version) : IRequest<QuoteDetailResponse>, ISecuredRequest, ITransactionalRequest
{
    public string[] Roles => RoleSets.QuoteWriters;
}

public sealed class AddQuoteRevisionCommandHandler(
    IQuoteRepository quoteRepository,
    IOrganizationCalendar calendar,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    QuoteBusinessRules quoteRules,
    QuoteEventWriter eventWriter,
    QuoteReader reader) : IRequestHandler<AddQuoteRevisionCommand, QuoteDetailResponse>
{
    public async Task<QuoteDetailResponse> Handle(AddQuoteRevisionCommand request, CancellationToken cancellationToken)
    {
        var quote = await quoteRepository.GetByIdAsync(request.Id, cancellationToken);
        quoteRules.QuoteShouldExist(quote);
        quoteRules.QuoteShouldBeSentForRevision(quote);
        quoteRules.ValidUntilShouldNotBeBeforeToday(request.ValidUntil!.Value, await calendar.TodayAsync(cancellationToken));

        var number = quote.CurrentRevision + 1;
        await quoteRepository.AddRevisionAsync(
            new QuoteRevision
            {
                QuoteId = quote.Id,
                Number = number,
                Amount = request.Amount!.Value,
                ValidUntil = request.ValidUntil.Value,
                ScopeNote = request.ScopeNote,
                ChangeNote = request.ChangeNote!.Trim(),
                CreatedByUserId = currentUser.UserId!.Value,
            },
            cancellationToken);

        quote.CurrentRevision = number;
        quote.Amount = request.Amount.Value;
        quote.ValidUntil = request.ValidUntil.Value;
        quote.ScopeNote = request.ScopeNote;
        quote.Status = QuoteStatus.RevisedSent;
        quote.LastChangedAt = timeProvider.GetUtcNow();

        await eventWriter.WriteAsync(quote, QuoteEventType.Revised, QuoteEventDetails.Revised(quote.Number, number), cancellationToken);
        quoteRepository.ExpectVersion(quote, request.Version!.Value);
        await quoteRepository.SaveChangesAsync(cancellationToken);
        return await reader.GetDetailAsync(quote.Id, cancellationToken);
    }
}

public sealed class AddQuoteRevisionCommandValidator : AbstractValidator<AddQuoteRevisionCommand>
{
    public AddQuoteRevisionCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.Amount).MustBeAQuoteAmount();
        RuleFor(c => c.ValidUntil).MustHaveAValidity();
        RuleFor(c => c.ScopeNote).MustBeAScopeNote();
        RuleFor(c => c.ChangeNote).Cascade(CascadeMode.Stop)
            .Must(note => !string.IsNullOrWhiteSpace(note)).WithMessage(QuotesMessages.ChangeNoteRequired)
            .MaximumLength(1000).WithMessage(QuotesMessages.ChangeNoteTooLong);
        RuleFor(c => c.Version).MustCarryAVersion();
    }
}
