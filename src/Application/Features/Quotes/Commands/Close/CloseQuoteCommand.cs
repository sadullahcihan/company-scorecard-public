using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Jobs;
using CompanyScorecard.Application.Features.Quotes.Commands.Send;
using CompanyScorecard.Application.Features.Quotes.Constants;
using CompanyScorecard.Application.Features.Quotes.Dtos;
using CompanyScorecard.Application.Features.Quotes.Rules;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using CompanyScorecard.Domain.Rules;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Quotes.Commands.Close;

/// <summary>
/// Won, lost (with a reason) or abandoned; a closed quote never changes again (BR-2, BR-4, BR-5).
/// <c>Outcome</c> and <c>LostReason</c> are the API names (WON, LOST, ABANDONED; PRICE, COMPETITOR, TIMING, OTHER),
/// parsed by <see cref="QuoteWireNames"/>.
/// </summary>
public sealed record CloseQuoteCommand(Guid Id, string? Outcome, string? LostReason, string? LostNote, uint? Version)
    : IRequest<QuoteDetailResponse>, ISecuredRequest, ITransactionalRequest
{
    public string[] Roles => RoleSets.QuoteWriters;
}

public sealed class CloseQuoteCommandHandler(
    IQuoteRepository quoteRepository,
    ICurrentUser currentUser,
    TimeProvider timeProvider,
    QuoteBusinessRules quoteRules,
    QuoteEventWriter eventWriter,
    IJobRepository jobRepository,
    IJobNumberAllocator jobNumberAllocator,
    JobEventWriter jobEventWriter,
    QuoteReader reader) : IRequestHandler<CloseQuoteCommand, QuoteDetailResponse>
{
    public async Task<QuoteDetailResponse> Handle(CloseQuoteCommand request, CancellationToken cancellationToken)
    {
        var quote = await quoteRepository.GetByIdAsync(request.Id, cancellationToken);
        quoteRules.QuoteShouldExist(quote);

        // The validator guarantees both names parse.
        QuoteWireNames.TryParseOutcome(request.Outcome, out var outcome);
        quoteRules.OutcomeShouldBeAllowed(quote, outcome);

        var now = timeProvider.GetUtcNow();
        if (quote.Status == QuoteStatus.Draft)
        {
            // An abandoned draft leaves DRAFT here: R0 is written once, as the draft stood.
            await quoteRepository.AddRevisionAsync(DraftRevision.From(quote), cancellationToken);
        }

        quote.Status = QuoteStatusTransitions.StatusFor(outcome);
        quote.ClosedAt = now;
        quote.ClosedByUserId = currentUser.UserId;
        quote.LastChangedAt = now;

        switch (outcome)
        {
            case CloseOutcome.Won:
                quote.ContractAmount = quote.Amount;
                await eventWriter.WriteAsync(quote, QuoteEventType.Won, QuoteEventDetails.Won(quote.Number), cancellationToken);

                // The job is created in this same transaction (spec 0009 requirement 1): if it cannot be, the quote stays open.
                var job = Job.FromWonQuote(quote, Job.FormatNumber(await jobNumberAllocator.NextAsync(cancellationToken)), now);
                await jobRepository.AddAsync(job, cancellationToken);
                await jobEventWriter.WriteAsync(
                    job.Id,
                    JobEventType.JobCreated,
                    JobEventDetails.Created(job.Number, quote.Number, job.ContractAmount),
                    cancellationToken);
                break;
            case CloseOutcome.Lost:
                QuoteWireNames.TryParseLostReason(request.LostReason, out var lostReason);
                quote.LostReason = lostReason;
                quote.LostNote = string.IsNullOrWhiteSpace(request.LostNote) ? null : request.LostNote.Trim();
                await eventWriter.WriteAsync(
                    quote,
                    QuoteEventType.Lost,
                    QuoteEventDetails.Lost(quote.Number, lostReason),
                    cancellationToken);
                break;
            default:
                await eventWriter.WriteAsync(quote, QuoteEventType.Abandoned, QuoteEventDetails.Abandoned(quote.Number), cancellationToken);
                break;
        }

        quoteRepository.ExpectVersion(quote, request.Version!.Value);
        await quoteRepository.SaveChangesAsync(cancellationToken);
        return await reader.GetDetailAsync(quote.Id, cancellationToken);
    }
}

public sealed class CloseQuoteCommandValidator : AbstractValidator<CloseQuoteCommand>
{
    public CloseQuoteCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.Outcome).Must(outcome => QuoteWireNames.TryParseOutcome(outcome, out _)).WithMessage(QuotesMessages.OutcomeInvalid);
        RuleFor(c => c.LostReason).Cascade(CascadeMode.Stop)
            .Must(reason => !string.IsNullOrEmpty(reason)).When(c => QuoteWireNames.TryParseOutcome(c.Outcome, out var outcome) && outcome == CloseOutcome.Lost)
            .WithMessage(QuotesMessages.LostReasonRequired)
            .Must(reason => string.IsNullOrEmpty(reason) || QuoteWireNames.TryParseLostReason(reason, out _)).WithMessage(QuotesMessages.LostReasonInvalid);
        RuleFor(c => c.LostNote).MaximumLength(500).WithMessage(QuotesMessages.LostNoteTooLong);
        RuleFor(c => c.Version).MustCarryAVersion();
    }
}
