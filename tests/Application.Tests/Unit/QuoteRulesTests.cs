using CompanyScorecard.Application.Features.Quotes.Constants;
using CompanyScorecard.Application.Features.Quotes.Rules;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Domain.Rules;
using NArchitecture.Core.CrossCuttingConcerns.Exception.Types;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

[Trait("Category", "Unit")]
public class QuoteRulesTests
{
    private readonly QuoteBusinessRules _rules = new();

    public static TheoryData<QuoteStatus, QuoteStatus, bool> TransitionMatrix()
    {
        // BR-2: DRAFT → SENT → (REVISED_SENT) → WON | LOST | ABANDONED; a draft may be abandoned.
        var allowed = new HashSet<(QuoteStatus, QuoteStatus)>
        {
            (QuoteStatus.Draft, QuoteStatus.Sent),
            (QuoteStatus.Draft, QuoteStatus.Abandoned),
            (QuoteStatus.Sent, QuoteStatus.RevisedSent),
            (QuoteStatus.Sent, QuoteStatus.Won),
            (QuoteStatus.Sent, QuoteStatus.Lost),
            (QuoteStatus.Sent, QuoteStatus.Abandoned),
            (QuoteStatus.RevisedSent, QuoteStatus.RevisedSent),
            (QuoteStatus.RevisedSent, QuoteStatus.Won),
            (QuoteStatus.RevisedSent, QuoteStatus.Lost),
            (QuoteStatus.RevisedSent, QuoteStatus.Abandoned),
        };

        var data = new TheoryData<QuoteStatus, QuoteStatus, bool>();
        foreach (var from in Enum.GetValues<QuoteStatus>())
        {
            foreach (var to in Enum.GetValues<QuoteStatus>())
            {
                data.Add(from, to, allowed.Contains((from, to)));
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(TransitionMatrix))]
    public void AC6_StatusTransitions_FollowBR2(QuoteStatus from, QuoteStatus to, bool allowed) =>
        QuoteStatusTransitions.CanTransition(from, to).ShouldBe(allowed);

    [Theory]
    [InlineData(QuoteStatus.Draft, true)]
    [InlineData(QuoteStatus.Sent, true)]
    [InlineData(QuoteStatus.RevisedSent, true)]
    [InlineData(QuoteStatus.Won, false)]
    [InlineData(QuoteStatus.Lost, false)]
    [InlineData(QuoteStatus.Abandoned, false)]
    public void Open_StatusesAreTheDefaultPipeline(QuoteStatus status, bool open) =>
        QuoteStatusTransitions.IsOpen(status).ShouldBe(open);

    [Theory]
    [InlineData(QuoteStatus.Won)]
    [InlineData(QuoteStatus.Lost)]
    [InlineData(QuoteStatus.Abandoned)]
    public void AC6_ClosedQuote_RefusesEveryChange(QuoteStatus closed)
    {
        var quote = new Quote { Status = closed };

        Should.Throw<BusinessException>(() => _rules.QuoteShouldBeDraftForEdit(quote)).Message.ShouldBe(QuotesMessages.ClosedQuoteIsImmutable);
        Should.Throw<BusinessException>(() => _rules.QuoteShouldBeDraftForSend(quote)).Message.ShouldBe(QuotesMessages.ClosedQuoteIsImmutable);
        Should.Throw<BusinessException>(() => _rules.QuoteShouldBeSentForRevision(quote)).Message.ShouldBe(QuotesMessages.ClosedQuoteIsImmutable);
        foreach (var outcome in Enum.GetValues<CloseOutcome>())
        {
            Should.Throw<BusinessException>(() => _rules.OutcomeShouldBeAllowed(quote, outcome)).Message.ShouldBe(QuotesMessages.ClosedQuoteIsImmutable);
        }
    }

    [Theory]
    [InlineData(CloseOutcome.Won)]
    [InlineData(CloseOutcome.Lost)]
    public void AC6_DraftCannotBeWonOrLost(CloseOutcome outcome) =>
        Should.Throw<BusinessException>(() => _rules.OutcomeShouldBeAllowed(new Quote { Status = QuoteStatus.Draft }, outcome))
            .Message.ShouldBe(QuotesMessages.OnlySentCanBeWonOrLost);

    [Theory]
    [InlineData(QuoteStatus.Draft, CloseOutcome.Abandoned)]
    [InlineData(QuoteStatus.Sent, CloseOutcome.Won)]
    [InlineData(QuoteStatus.Sent, CloseOutcome.Lost)]
    [InlineData(QuoteStatus.Sent, CloseOutcome.Abandoned)]
    [InlineData(QuoteStatus.RevisedSent, CloseOutcome.Won)]
    [InlineData(QuoteStatus.RevisedSent, CloseOutcome.Lost)]
    [InlineData(QuoteStatus.RevisedSent, CloseOutcome.Abandoned)]
    public void AC6_AllowedOutcomes_DoNotThrow(QuoteStatus status, CloseOutcome outcome) =>
        Should.NotThrow(() => _rules.OutcomeShouldBeAllowed(new Quote { Status = status }, outcome));

    [Fact]
    public void AC5_SentQuote_IsNotEditedInPlaceAndDraftIsNotRevised()
    {
        Should.Throw<BusinessException>(() => _rules.QuoteShouldBeDraftForEdit(new Quote { Status = QuoteStatus.Sent }))
            .Message.ShouldBe(QuotesMessages.OnlyDraftCanBeEdited);
        Should.Throw<BusinessException>(() => _rules.QuoteShouldBeSentForRevision(new Quote { Status = QuoteStatus.Draft }))
            .Message.ShouldBe(QuotesMessages.OnlySentCanBeRevised);
        Should.Throw<BusinessException>(() => _rules.QuoteShouldBeDraftForSend(new Quote { Status = QuoteStatus.Sent }))
            .Message.ShouldBe(QuotesMessages.OnlyDraftCanBeSent);
    }

    [Fact]
    public void AC2_ValidUntilBeforeToday_IsAFieldError()
    {
        var today = new DateOnly(2026, 12, 6);

        Should.NotThrow(() => _rules.ValidUntilShouldNotBeBeforeToday(today, today));
        var exception = Should.Throw<ValidationException>(() => _rules.ValidUntilShouldNotBeBeforeToday(today.AddDays(-1), today));

        var error = exception.Errors.ShouldHaveSingleItem();
        error.Property.ShouldBe("ValidUntil");
        error.Errors.ShouldBe([QuotesMessages.ValidUntilInPast]);
    }

    [Fact]
    public void QuoteShouldExist_ThrowsNotFoundForNull() =>
        Should.Throw<NotFoundException>(() => _rules.QuoteShouldExist<Quote>(null)).Message.ShouldBe(QuotesMessages.QuoteNotFound);
}
