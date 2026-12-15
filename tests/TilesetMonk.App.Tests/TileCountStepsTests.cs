namespace TilesetMonk.App.Tests;

public sealed class TileCountStepsTests
{
    [Fact]
    public void Next_AllUsed_GoesToTheFirstStep() => Assert.Equal(8, TileCountSteps.Next(24, 24));

    [Fact]
    public void Next_Step_GoesToTheNextStepBelowTheCount() => Assert.Equal(16, TileCountSteps.Next(8, 24));

    [Fact]
    public void Next_LastStepBelowTheCount_GoesToAll() => Assert.Null(TileCountSteps.Next(16, 24));

    [Fact]
    public void Next_TilesetOf16_LeavesOutTheSteps16And24() => Assert.Null(TileCountSteps.Next(8, 16));

    [Fact]
    public void Next_TilesetNoLargerThanTheFirstStep_StaysAtAll() => Assert.Null(TileCountSteps.Next(8, 8));

    [Fact]
    public void Next_CountBetweenSteps_GoesToTheNextStepAbove() => Assert.Equal(16, TileCountSteps.Next(12, 24));
}
