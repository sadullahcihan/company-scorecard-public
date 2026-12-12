using CompanyScorecard.Application.Common.Security;
using CompanyScorecard.Application.Features.Quotes.Dtos;
using CompanyScorecard.Application.Features.Quotes.Rules;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Domain.Enums;
using FluentValidation;
using NArchitecture.Core.Application.Pipelines.Authorization;
using NArchitecture.Core.Application.Pipelines.Transaction;
using NArchitecture.Core.Mediator;

namespace CompanyScorecard.Application.Features.Quotes.Commands.Send;

/// <summary>"Mark as sent": DRAFT → SENT, records the sending date, writes R0 (the system sends no e-mail).</summary>
public sealed record SendQuoteCommand(Guid Id, uint? Version)
    : IRequest<QuoteDetailResponse>, ISecuredRequest, ITransactionalRequest
{
    public string[] Roles => RoleSets.QuoteWriters;
}

public sealed class SendQuoteCommandHandler(
    IQuoteRepository quoteRepository,
    TimeProvider timeProvider,
    QuoteBusinessRules quoteRules,
    QuoteEventWriter eventWriter,
    QuoteReader reader) : IRequestHandler<SendQuoteCommand, QuoteDetailResponse>
{
    public async Task<QuoteDetailResponse> Handle(SendQuoteCommand request, CancellationToken cancellationToken)
    {
        var quote = await quoteRepository.GetByIdAsync(request.Id, cancellationToken);
        quoteRules.QuoteShouldExist(quote);
        quoteRules.QuoteShouldBeDraftForSend(quote);

        var now = timeProvider.GetUtcNow();
        await quoteRepository.AddRevisionAsync(DraftRevision.From(quote), cancellationToken);
        quote.Status = QuoteStatus.Sent;
        quote.SentAt = now;
        quote.LastChangedAt = now;

        await eventWriter.WriteAsync(quote, QuoteEventType.Sent, QuoteEventDetails.Sent(quote.Number), cancellationToken);
        quoteRepository.ExpectVersion(quote, request.Version!.Value);
        await quoteRepository.SaveChangesAsync(cancellationToken);
        return await reader.GetDetailAsync(quote.Id, cancellationToken);
    }
}

public sealed class SendQuoteCommandValidator : AbstractValidator<SendQuoteCommand>
{
    public SendQuoteCommandValidator()
    {
        RuleFor(c => c.Id).NotEmpty();
        RuleFor(c => c.Version).MustCarryAVersion();
    }
}

/// <summary>R0 as it stands when the quote first leaves DRAFT (send or abandon): the draft's terms on the quote row.</summary>
internal static class DraftRevision
{
    public static QuoteRevision From(Quote draft) => new()
    {
        QuoteId = draft.Id,
        Number = 0,
        Amount = draft.Amount,
        ValidUntil = draft.ValidUntil,
        ScopeNote = draft.ScopeNote,
        ChangeNote = null,
        CreatedByUserId = draft.ResponsibleUserId,
        CreatedAt = draft.CreatedAt,
    };
}
