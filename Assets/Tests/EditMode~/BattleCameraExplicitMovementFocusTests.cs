using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class BattleCameraExplicitMovementFocusTests
{
    private GameObject cameraObject;
    private GameObject attackerObject;
    private GameObject targetObject;

    [SetUp]
    public void SetUp()
    {
        cameraObject = new GameObject("BattleCameraExplicitMovementFocusTests.Camera");
        Camera camera = cameraObject.AddComponent<Camera>();
        BattleCameraController controller = cameraObject.AddComponent<BattleCameraController>();

        SetPrivateField(controller, "targetCamera", camera);
        SetPrivateField(controller, "turnExecutionEventActive", true);

        attackerObject = new GameObject("Attacker");
        targetObject = new GameObject("KnockbackTarget");
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(targetObject);
        Object.DestroyImmediate(attackerObject);
        Object.DestroyImmediate(cameraObject);
    }

    [Test]
    public void TransferDirectGridMovementFocus_ReplacesAttackerWithKnockbackTargetExactlyOnce()
    {
        BattleCameraController controller = cameraObject.GetComponent<BattleCameraController>();

        controller.BeginZoomFollowTarget(attackerObject.transform);
        bool transferred = controller.TransferDirectGridMovementFocus(
            attackerObject.transform,
            targetObject.transform);
        controller.EndDirectGridMovement(attackerObject.transform);

        Assert.That(transferred, Is.True);
        Assert.That(GetFocusedUnit(controller), Is.SameAs(targetObject.transform));

        controller.EndDirectGridMovement(targetObject.transform);
        Assert.That(GetFocusedUnit(controller), Is.Null);
    }

    [Test]
    public void TransferDirectGridMovementFocus_RejectsStaleOwner()
    {
        BattleCameraController controller = cameraObject.GetComponent<BattleCameraController>();
        GameObject staleOwner = new GameObject("StaleOwner");

        try
        {
            controller.BeginDirectGridMovement(attackerObject.transform);

            bool transferred = controller.TransferDirectGridMovementFocus(
                staleOwner.transform,
                targetObject.transform);

            Assert.That(transferred, Is.False);
            Assert.That(GetFocusedUnit(controller), Is.SameAs(attackerObject.transform));
        }
        finally
        {
            Object.DestroyImmediate(staleOwner);
        }
    }

    [TestCase(0, 3.5f)]
    [TestCase(6, 3f)]
    [TestCase(17, 2.5f)]
    [TestCase(23, 2f)]
    [TestCase(34, 1.5f)]
    [TestCase(-1, 3.5f)]
    public void MeleeRowZoom_UsesTheAttackersGridRow(int gridIndex, float expected)
    {
        Assert.That(BattleCameraPositionPolicy.ResolveMeleeRowZoomOffset(
            gridIndex, 5, 3.5f, 0.5f), Is.EqualTo(expected));
    }

    [Test]
    public void DashAttackFollow_TracksTheAttackerAndKeepsTheCurrentZoom()
    {
        BattleCameraController controller = cameraObject.GetComponent<BattleCameraController>();
        Camera camera = cameraObject.GetComponent<Camera>();
        cameraObject.transform.SetPositionAndRotation(new Vector3(0f, 0f, -10f), Quaternion.identity);
        camera.orthographicSize = 4f;
        controller.BeginDashAttackFollow(attackerObject.transform);
        attackerObject.transform.position = new Vector3(12f, 2f, 0f);

        controller.EndDashAttackFollow(targetObject.transform);
        typeof(BattleCameraController).GetMethod("HandleDashAttackFollow", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.Invoke(controller, null);

        Assert.That(camera.WorldToViewportPoint(attackerObject.transform.position).x, Is.EqualTo(0.5f).Within(0.001f));
        Assert.That(camera.transform.position.z, Is.EqualTo(-10f).Within(0.001f));
        Assert.That(camera.orthographicSize, Is.EqualTo(4f));

        attackerObject.transform.position += Vector3.right;
        controller.EndDashAttackFollow(attackerObject.transform);
        Assert.That(camera.WorldToViewportPoint(attackerObject.transform.position).x, Is.EqualTo(0.5f).Within(0.001f));
        Assert.That(typeof(BattleCameraController)
            .GetField("dashAttackFollowTarget", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.GetValue(controller), Is.Null);
    }

    private static Transform GetFocusedUnit(BattleCameraController controller)
    {
        return (Transform)typeof(BattleCameraController)
            .GetField("gridMovementFocusedUnit", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.GetValue(controller);
    }

    private static void SetPrivateField<T>(BattleCameraController controller, string fieldName, T value)
    {
        typeof(BattleCameraController)
            .GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)
            ?.SetValue(controller, value);
    }
}
