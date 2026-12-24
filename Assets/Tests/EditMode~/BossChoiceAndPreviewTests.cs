using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public sealed class BossChoiceAndPreviewTests
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

    [Test]
    public void ExtractionIcon_RestoresOriginalSizeWhenDialogIsReused()
    {
        var root = new GameObject("Dialog");
        root.SetActive(false);
        try
        {
            var dialog = root.AddComponent<BootstrapConfirmDialogUI>();
            var icon = new GameObject("DustiumIcon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            icon.transform.SetParent(root.transform, false);
            icon.rectTransform.sizeDelta = Vector2.one * 25f;
            typeof(BootstrapConfirmDialogUI).GetField("dustiumIcon", PrivateInstance).SetValue(dialog, icon);
            var set = typeof(BootstrapConfirmDialogUI).GetMethod("SetDustiumAmount", PrivateInstance);
            foreach (bool cost in new[] { false, true, false })
            {
                set.Invoke(dialog, new object[] { 10, cost });
                Assert.That(icon.rectTransform.sizeDelta, Is.EqualTo(Vector2.one * (cost ? 25f : 40f)));
            }
            set.Invoke(dialog, new object[] { null, false });
            Assert.That(icon.gameObject.activeSelf, Is.False);
            Assert.That(icon.rectTransform.sizeDelta, Is.EqualTo(Vector2.one * 25f));
        }
        finally { Object.DestroyImmediate(root); }
    }

    [Test]
    public void BossReward_OffersBothChoicesOnCompletionAndResume()
    {
        string source = File.ReadAllText("Assets/Project/Scripts/Gameplay/Scene/Battle/BattleRoom/Reward/BattleResultChecker.cs");
        Assert.That(source, Does.Contain("OpenRewardPanel(ShowBossClearChoiceButtons)"));
        Assert.That(source, Does.Match(@"if \(IsCurrentNodeBoss\(\)\)\s*\{\s*ShowBossClearChoiceButtons\(\);"));
        Assert.That(source, Does.Contain("nextStageButton.interactable = nextAreaAvailable;"));
        Assert.That(source, Does.Contain("OpenRewardPanel(CompleteTutorialBattle, requireContinueButton: true)"));
    }

    [Test]
    public void NocturnPreview_AlignsLocalBillboardToBoard()
    {
        var boardObject = new GameObject("Board");
        boardObject.SetActive(false);
        var preview = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Project/Art/VFX/Grid_object/Vfx_Gr_Mon_E_01_move.prefab"));
        try
        {
            var board = boardObject.AddComponent<BattleBoardPresentation>();
            typeof(BattleBoardPresentation).GetField("boardRoot", PrivateInstance).SetValue(board, boardObject.transform);
            boardObject.transform.rotation = Quaternion.Euler(13f, 25f, 0f);
            BattleBoardSurface.ConfigureGridView(preview, board);
            var normal = board.SurfaceRotation * Vector3.forward;
            var layer = preview.transform.Find("AlphaFuzzball_NoDark");
            Assert.That(Mathf.Abs(Vector3.Dot(layer.forward, normal)), Is.GreaterThan(0.999f));
        }
        finally
        {
            Object.DestroyImmediate(preview);
            Object.DestroyImmediate(boardObject);
        }
    }
}
