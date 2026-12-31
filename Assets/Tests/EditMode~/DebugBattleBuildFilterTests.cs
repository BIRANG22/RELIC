using NUnit.Framework;
using UnityEditor;

public sealed class DebugBattleBuildFilterTests
{
    private const string DebugScene = "Assets/Project/Scenes/YDM/DebugBattle.unity";

    [TestCase(BuildOptions.None)]
    [TestCase(BuildOptions.AutoRunPlayer)]
    [TestCase(BuildOptions.StrictMode | BuildOptions.CompressWithLz4)]
    public void Release_ExcludesOnlyDebugBattleWithoutEditingSource(BuildOptions flags)
    {
        string[] scenes = { "Title", DebugScene, "Battle", "Assets/Other/DebugBattle.unity" };
        var source = new BuildPlayerOptions { scenes = scenes, options = flags, locationPathName = "Game.exe" };
        var result = DebugBattleBuildFilter.Filter(source);
        CollectionAssert.AreEqual(new[] { "Title", "Battle", "Assets/Other/DebugBattle.unity" }, result.scenes);
        CollectionAssert.AreEqual(new[] { "Title", DebugScene, "Battle", "Assets/Other/DebugBattle.unity" }, source.scenes);
        Assert.AreEqual(flags, result.options);
        Assert.AreEqual(source.locationPathName, result.locationPathName);
    }

    [TestCase(BuildOptions.Development)]
    [TestCase(BuildOptions.Development | BuildOptions.AutoRunPlayer)]
    public void Development_KeepsProfileSelection(BuildOptions flags)
    {
        foreach (var scenes in new[] { new[] { "Battle", DebugScene }, new[] { "Battle" } })
            CollectionAssert.AreEqual(scenes, DebugBattleBuildFilter.Filter(
                new BuildPlayerOptions { scenes = scenes, options = flags }).scenes);
    }
}
