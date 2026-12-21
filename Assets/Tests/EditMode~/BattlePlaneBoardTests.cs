using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class BattlePlaneBoardTests
{
    private GameObject owner;
    private GameObject boardRoot;
    private GameObject cameraObject;
    private BattleBoardPresentation board;

    [SetUp]
    public void SetUp()
    {
        owner = new GameObject("Board settings");
        boardRoot = new GameObject("Board surface");
        cameraObject = new GameObject("Camera pose");
        board = owner.AddComponent<BattleBoardPresentation>();
        Set("boardRoot", boardRoot.transform);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(owner);
        Object.DestroyImmediate(boardRoot);
        Object.DestroyImmediate(cameraObject);
    }

    [Test]
    public void AllCellsKeepColumnMajorIndicesAndUniformSpacing()
    {
        Vector2 size = new Vector2(1.8f, 0.9f);
        for (int index = 0; index < 35; index++)
        {
            Vector3 point = BattleBoardPresentation.GetLocalPosition(index, 7, 5, size);
            Assert.That(point.y, Is.Zero);
            if (index % 5 < 4)
                AssertVector(BattleBoardPresentation.GetLocalPosition(index + 1, 7, 5, size) - point,
                    new Vector3(0f, 0f, -0.9f));
            if (index < 30)
                AssertVector(BattleBoardPresentation.GetLocalPosition(index + 5, 7, 5, size) - point,
                    new Vector3(1.8f, 0f, 0f));
        }
        AssertVector(BattleBoardPresentation.GetLocalPosition(17, 7, 5, size), Vector3.zero);
    }

    [Test]
    public void WorldPositionsFollowAuthoredBoardTransform()
    {
        boardRoot.transform.SetPositionAndRotation(new Vector3(3f, 1f, -2f), Quaternion.Euler(0f, 30f, 0f));
        Vector3 local = BattleBoardPresentation.GetLocalPosition(12, 7, 5, new Vector2(1.8f, 0.9f));
        AssertVector(board.GetWorldPosition(12, 7, 5), boardRoot.transform.TransformPoint(local));
    }

    [Test]
    public void CameraScreenUpAndZoomKeepTiltedAxesOutsideBattle()
    {
        Vector3 original = new Vector3(2f, 1f, -20f);
        cameraObject.transform.position = original;
        BattleCameraFrame frame = new BattleCameraFrame(cameraObject.transform, board);
        AssertVector(frame.position, original);
        AssertVector(cameraObject.transform.position, board.ViewRotation * original);
        frame.position += Vector3.up + Vector3.forward * 3f;
        Vector3 expected = original + Vector3.up + Vector3.forward * 3f;
        AssertVector(cameraObject.transform.position, board.ViewRotation * expected);
        frame.rotation = Quaternion.identity;
        Assert.That(Quaternion.Angle(cameraObject.transform.rotation, board.ViewRotation), Is.LessThan(0.001f));
        owner.SetActive(false);
        AssertVector(frame.position, expected);
        AssertVector(cameraObject.transform.position, board.ViewRotation * expected);
        Assert.That(Quaternion.Angle(cameraObject.transform.rotation, board.ViewRotation), Is.LessThan(0.001f));
    }

    [Test]
    public void DirectVfxSortsByRowAndPreservesPrefabOrderAcrossHeightChanges()
    {
        var effect = new GameObject("Direct effect");
        effect.transform.SetParent(owner.transform);
        SpriteRenderer sprite = effect.AddComponent<SpriteRenderer>();
        sprite.sortingOrder = 4;
        var handle = effect.AddComponent<BattleWorldVfxHandle>();
        var entry = new BattleVfxEntry { proxySortingOrderOffset = 2 };
        Assert.That(entry.renderMode, Is.EqualTo(BattleVfxRenderMode.DirectWorldRenderer));
        handle.InitializeDirectSorting(effect, entry);
        handle.SetBoardPresentation(board);
        Vector3 back = board.GetWorldPosition(0, 7, 5);
        handle.SetWorldPosition(back);
        int order = sprite.sortingOrder;
        Assert.That(order, Is.EqualTo(BattleWorldVfxSortUtility.CalculateSortingOrder(
            board.GetSortingCoordinate(back), entry.proxyYMultiplier, 6)));
        handle.SetWorldPosition(back + Vector3.up * 3f);
        Assert.That(sprite.sortingOrder, Is.EqualTo(order));
        handle.SetWorldPosition(board.GetWorldPosition(4, 7, 5));
        Assert.That(sprite.sortingOrder, Is.GreaterThan(order));
    }

    [Test]
    public void SortingFollowsRowDepthAndIgnoresJumpHeight()
    {
        Vector3 back = board.GetWorldPosition(0, 7, 5);
        Vector3 front = board.GetWorldPosition(4, 7, 5);
        Assert.That(board.GetSortingCoordinate(back), Is.GreaterThan(board.GetSortingCoordinate(front)));
        Assert.That(board.GetSortingCoordinate(back + Vector3.up * 3f),
            Is.EqualTo(board.GetSortingCoordinate(back)).Within(0.0001f));
    }

    [Test]
    public void DisabledModeReturnsOriginalCellsAndKeepsConnectedCameraFrame()
    {
        Set("usePlaneBoard", false);
        GridCell[] legacy = new GridCell[35];
        Assert.That(board.Initialize(legacy, 7, 5), Is.SameAs(legacy));
        Assert.That(boardRoot.activeSelf, Is.False);
        Vector3 original = new Vector3(0f, 1f, -20f);
        cameraObject.transform.position = original;
        BattleCameraFrame frame = new BattleCameraFrame(cameraObject.transform, board);
        AssertVector(frame.position, original);
        AssertVector(cameraObject.transform.position, board.ViewRotation * original);
    }

    [Test]
    public void MissingPlaneReferencesFallBackToLegacyWithoutDisablingIt()
    {
        GridCell[] legacy = new GridCell[35];
        LogAssert.Expect(LogType.Error, "[BattleBoardPresentation] Missing plane board references. Using legacy board.");
        Assert.That(board.Initialize(legacy, 7, 5), Is.SameAs(legacy));
        Assert.That(board.UsePlaneBoard, Is.False);
    }

    [Test]
    public void ConnectedCameraKeepsTiltAcrossEventRoomExit()
    {
        GameObject eventRoom = new GameObject("Event room");
        try
        {
            Set("eventRoom", eventRoom);
            owner.SetActive(false);
            Assert.That(board.IsBattleActive, Is.False);
            Assert.That(board.IsPresentationActive, Is.True);
            Vector3 original = new Vector3(0f, 1f, -20f);
            cameraObject.transform.position = original;
            BattleCameraFrame frame = new BattleCameraFrame(cameraObject.transform, board);
            AssertVector(frame.position, original);
            AssertVector(cameraObject.transform.position, board.ViewRotation * original);
            eventRoom.SetActive(false);
            AssertVector(frame.position, original);
            AssertVector(cameraObject.transform.position, board.ViewRotation * original);
        }
        finally { Object.DestroyImmediate(eventRoom); }
    }

    [Test]
    public void EventFeetLieOnFloorAndPreserveAuthoredScreenSpacing()
    {
        Vector3 legacy = new Vector3(-3f, -0.5f, 0f);
        Vector3 ground = board.EventGroundPoint(legacy);
        Assert.That(ground.y, Is.Zero);
        Vector3 view = board.ToViewPoint(ground);
        Assert.That(view.x, Is.EqualTo(legacy.x).Within(0.0001f));
        Assert.That(view.y, Is.EqualTo(legacy.y).Within(0.0001f));
    }

    [Test]
    public void AuthoredCameraPoseIsNotTiltedTwiceWhenGridIsDisabled()
    {
        Vector3 original = new Vector3(0f, 0f, -20f);
        cameraObject.transform.SetPositionAndRotation(board.ViewRotation * original, board.ViewRotation);
        BattleCameraFrame frame = new BattleCameraFrame(cameraObject.transform, board, board.ViewRotation, board.ViewRotation);
        AssertVector(frame.position, original);
        AssertVector(cameraObject.transform.position, board.ViewRotation * original);
        Set("usePlaneBoard", false);
        AssertVector(frame.position, original);
        AssertVector(cameraObject.transform.position, board.ViewRotation * original);
        Assert.That(Quaternion.Angle(cameraObject.transform.rotation, board.ViewRotation), Is.LessThan(0.001f));
    }

    private void Set(string field, object value) => typeof(BattleBoardPresentation)
        .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(board, value);

    private static void AssertVector(Vector3 actual, Vector3 expected) =>
        Assert.That(Vector3.Distance(actual, expected), Is.LessThan(0.0001f));
}
