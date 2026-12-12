using CompanyScorecard.Application.Features.Organizations;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>The Payload of an organization profile event (spec 0011, AC-6): <c>{"old":…,"new":…}</c>, names as text, months as numbers.</summary>
[Trait("Category", "Unit")]
public class OrganizationEventWriterTests
{
    [Fact]
    public void AC6_Payload_Name_IsOldNewText_TurkishLettersUnescaped()
    {
        OrganizationEventWriter.BuildPayload("Çağrı Ltd.", "Işık \"A.Ş.\"").ShouldBe("{\"old\":\"Çağrı Ltd.\",\"new\":\"Işık \\\"A.Ş.\\\"\"}");
    }

    [Fact]
    public void AC6_Payload_Month_IsOldNewNumber()
    {
        OrganizationEventWriter.BuildPayload(1, 4).ShouldBe("{\"old\":1,\"new\":4}");
    }
}
