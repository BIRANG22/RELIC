using NUnit.Framework;

public sealed class OpeningCursorTests
{
    [TestCase(false, true)]
    [TestCase(true, false)]
    public void VisibilityFollowsInputOnly(bool gamepad, bool expected)
    {
        Assert.AreEqual(expected, GamepadNavigationRouter.ShouldShowCursor(gamepad));
    }
}
