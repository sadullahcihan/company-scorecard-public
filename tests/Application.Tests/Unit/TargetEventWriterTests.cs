using CompanyScorecard.Application.Features.Targets;
using Shouldly;

namespace CompanyScorecard.Application.Tests.Unit;

/// <summary>The Payload and Detail of a target event (spec 0016, AC-4, AC-6; plan R1): whole liras as numbers, null for "no target".</summary>
[Trait("Category", "Unit")]
public class TargetEventWriterTests
{
    [Fact]
    public void Payload_Changed_IsOldNewNumbers_WithoutKurus() =>
        TargetEventWriter.BuildPayload(280000.00m, 260000m).ShouldBe("{\"old\":280000,\"new\":260000}");

    [Fact]
    public void Payload_Set_HasNullOld_Cleared_HasNullNew()
    {
        TargetEventWriter.BuildPayload(null, 0m).ShouldBe("{\"old\":null,\"new\":0}");
        TargetEventWriter.BuildPayload(150000m, null).ShouldBe("{\"old\":150000,\"new\":null}");
    }

    [Fact]
    public void Detail_IsTheMonth() => TargetEventWriter.DetailOf(2026, 11).ShouldBe("month=2026-11");
}
