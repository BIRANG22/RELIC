using NUnit.Framework;

public sealed class BattleTooltipAndGuideTests
{
    [TestCase(150, 1)]
    [TestCase(200, 20)]
    [TestCase(2000, 1)]
    public void BattleTooltipsClearEndTurnAndLeaveRoomForEffects(int parent, int offset)
    {
        int order = BattleTooltipSorting.ResolveOrder(parent, offset);
        Assert.Greater(order, BattleActionSlide.NormalOrder + 1);
        Assert.Less(order + 20, UIBlurBackgroundManager.SharedBlurSortingOrder);
    }

    [TestCase(9500, 9501)]
    [TestCase(32767, 32767)]
    public void HigherParentOrderIsRespected(int parent, int expected)
    {
        Assert.AreEqual(expected, BattleTooltipSorting.ResolveOrder(parent, 1));
    }

    [TestCase(0, 3, -1, 2)]
    [TestCase(2, 3, 1, 0)]
    [TestCase(1, 3, -1, 0)]
    [TestCase(1, 3, 1, 2)]
    [TestCase(0, 1, 1, 0)]
    public void GuidePagesWrapInsideCurrentTab(int index, int count, int direction, int expected)
    {
        Assert.AreEqual(expected, GuidePanelUI.StepPage(index, count, direction));
    }
}
