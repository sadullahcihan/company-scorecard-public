namespace CompanyScorecard.Application.Features.Quotes.Dtos;

/// <summary>An Owner or Sales user of the organization, for the "Responsible" filter.</summary>
public sealed record ResponsibleResponse(Guid Id, string FullName);
