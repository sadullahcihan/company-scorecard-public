using System.Diagnostics.CodeAnalysis;
using CompanyScorecard.Application.Features.Quotes.Constants;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Domain.Rules;
using NArchitecture.Core.Application.Rules;
using NArchitecture.Core.CrossCuttingConcerns.Exception.Types;

namespace CompanyScorecard.Application.Features.Quotes.Rules;

public class QuoteBusinessRules : BaseBusinessRules
{
    /// <summary>
    /// The repository only sees the current organization, so another organization's quote arrives
    /// here as null and gets the same 404 as an id or number that does not exist.
    /// </summary>
    public void QuoteShouldExist<T>([NotNull] T? quote)
        where T : class
    {
        if (quote is null)
        {
            throw new NotFoundException(QuotesMessages.QuoteNotFound);
        }
    }

    /// <summary>Only a draft is edited in place (overwriting R0); a closed quote never changes (BR-2).</summary>
    public void QuoteShouldBeDraftForEdit(Quote quote)
    {
        ClosedQuoteShouldNotChange(quote);
        if (quote.Status != QuoteStatus.Draft)
        {
            throw new BusinessException(QuotesMessages.OnlyDraftCanBeEdited);
        }
    }

    public void QuoteShouldBeDraftForSend(Quote quote)
    {
        ClosedQuoteShouldNotChange(quote);
        if (!QuoteStatusTransitions.CanTransition(quote.Status, QuoteStatus.Sent))
        {
            throw new BusinessException(QuotesMessages.OnlyDraftCanBeSent);
        }
    }

    public void QuoteShouldBeSentForRevision(Quote quote)
    {
        ClosedQuoteShouldNotChange(quote);
        if (!QuoteStatusTransitions.CanTransition(quote.Status, QuoteStatus.RevisedSent))
        {
            throw new BusinessException(QuotesMessages.OnlySentCanBeRevised);
        }
    }

    /// <summary>BR-2: only a sent quote is won or lost; a draft or sent quote may be abandoned.</summary>
    public void OutcomeShouldBeAllowed(Quote quote, CloseOutcome outcome)
    {
        ClosedQuoteShouldNotChange(quote);
        if (!QuoteStatusTransitions.CanTransition(quote.Status, QuoteStatusTransitions.StatusFor(outcome)))
        {
            throw new BusinessException(QuotesMessages.OnlySentCanBeWonOrLost);
        }
    }

    /// <summary>
    /// The validity date is not before today in the organization's time zone (also on a revision). It needs
    /// the clock and the zone, so it cannot sit in the synchronous validator; it answers as a field error all the same.
    /// </summary>
    public void ValidUntilShouldNotBeBeforeToday(DateOnly validUntil, DateOnly today)
    {
        if (validUntil < today)
        {
            throw new ValidationException(
            [
                new ValidationExceptionModel { Property = "ValidUntil", Errors = [QuotesMessages.ValidUntilInPast] },
            ]);
        }
    }

    private static void ClosedQuoteShouldNotChange(Quote quote)
    {
        if (QuoteStatusTransitions.IsClosed(quote.Status))
        {
            throw new BusinessException(QuotesMessages.ClosedQuoteIsImmutable);
        }
    }
}
