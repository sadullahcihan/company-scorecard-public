using CompanyScorecard.Application.Features.Customers.Constants;
using FluentValidation;

namespace CompanyScorecard.Application.Features.Customers.Rules;

/// <summary>Tags of a customer card: at most 10, each at most 40 characters; blanks dropped, repeats (ignoring case) kept once.</summary>
public static class CustomerTags
{
    public const int MaxCount = 10;
    public const int MaxLength = 40;

    public static List<string> Normalize(IEnumerable<string>? tags)
    {
        var result = new List<string>();
        foreach (var tag in tags ?? [])
        {
            var trimmed = tag?.Trim();
            if (!string.IsNullOrEmpty(trimmed) && !result.Contains(trimmed, StringComparer.OrdinalIgnoreCase))
            {
                result.Add(trimmed);
            }
        }

        return result;
    }

    public static IRuleBuilderOptions<T, string[]?> MustBeValidTags<T>(this IRuleBuilder<T, string[]?> rule) =>
        rule.Must(tags => tags is null || (tags.Length <= MaxCount && tags.All(tag => tag is not null && tag.Trim().Length <= MaxLength)))
            .WithMessage(CustomersMessages.TagsInvalid);
}
