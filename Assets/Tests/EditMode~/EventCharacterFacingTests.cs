using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class EventCharacterFacingTests
{
    private GameObject owner;
    private GameObject cameraObject;
    private MapRoomController controller;
    private Transform point;
    private Transform character;
    private Quaternion originalRotation;

    [SetUp]
    public void SetUp()
    {
        owner = new GameObject("Event facing test");
        owner.SetActive(false); // Avoid scene/data discovery in OnEnable.
        controller = owner.AddComponent<MapRoomController>();
        owner.transform.localScale = Vector3.one * 1.7f;
        point = new GameObject("Spawn point").transform;
        point.SetParent(owner.transform, false);
        point.localScale = new Vector3(0.25f, 0.25f, 1f);
        point.position = new Vector3(2f, 0f, 3f);
        originalRotation = Quaternion.Euler(0f, 12f, 0f);
        point.localRotation = originalRotation;
        character = new GameObject("Character instance").transform;
        character.SetParent(point, false);
        cameraObject = new GameObject("Event camera", typeof(Camera));
        cameraObject.transform.rotation = Quaternion.Euler(35f, 0f, 0f);
        Set("eventCharacterCamera", cameraObject.GetComponent<Camera>());
        Set("allySpawnPoints", new[] { point });
        Set("useEventGround", true);
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(owner);
        Object.DestroyImmediate(cameraObject);
    }

    [Test]
    public void CameraFacingPreservesSpriteDimensionsUnderNonUniformSpawnScale()
    {
        Vector3 position = point.position;
        Invoke("ApplyEventCharacterFacing");
        Vector3 right = character.TransformVector(Vector3.right);
        Vector3 up = character.TransformVector(Vector3.up);
        Assert.That(right.magnitude, Is.EqualTo(0.425f).Within(0.0001f));
        Assert.That(up.magnitude, Is.EqualTo(0.425f).Within(0.0001f));
        Assert.That(Vector3.Dot(up.normalized, cameraObject.transform.up), Is.EqualTo(1f).Within(0.0001f));
        Assert.That(Vector3.Distance(point.position, position), Is.LessThan(0.0001f));
        Assert.That(point.localScale, Is.EqualTo(new Vector3(0.25f, 0.25f, 1f)));
        Assert.That(character.localRotation, Is.EqualTo(Quaternion.identity));
    }

    [Test]
    public void CameraChangesAreFollowedAndOtherRoomRestoresOriginalRotation()
    {
        Invoke("ApplyEventCharacterFacing");
        cameraObject.transform.rotation = Quaternion.Euler(45f, 10f, 0f);
        Invoke("LateUpdate");
        AssertRotation(point.rotation, cameraObject.transform.rotation);
        Set("useEventGround", false);
        Invoke("LateUpdate");
        AssertRotation(point.localRotation, originalRotation);
        Invoke("LateUpdate");
        AssertRotation(point.localRotation, originalRotation);
    }

    [Test]
    public void DisableAndOptOutRestoreRotation()
    {
        Invoke("ApplyEventCharacterFacing");
        Invoke("OnDisable");
        AssertRotation(point.localRotation, originalRotation);
        Invoke("ApplyEventCharacterFacing");
        Set("faceEventCharactersToCamera", false);
        Invoke("LateUpdate");
        AssertRotation(point.localRotation, originalRotation);
    }

    [Test]
    public void OtherRoomDoesNotChangeSpawnRotation()
    {
        Set("useEventGround", false);
        Invoke("ApplyEventCharacterFacing");
        AssertRotation(point.localRotation, originalRotation);
    }

    [Test]
    public void EventToMapSelectionKeepsFacingWithoutMovingGroundPoint()
    {
        Invoke("ApplyEventCharacterFacing");
        Vector3 position = point.position;
        Set("useEventGround", false);
        Set("isMapSelectionPresentation", true);
        cameraObject.transform.rotation = Quaternion.Euler(35f, 8f, 2f);
        Invoke("LateUpdate");
        AssertRotation(point.rotation, cameraObject.transform.rotation);
        Assert.That(point.position, Is.EqualTo(position));
        Assert.That(character.TransformVector(Vector3.up).magnitude, Is.EqualTo(0.425f).Within(0.0001f));
        Set("isMapSelectionPresentation", false);
        Invoke("LateUpdate");
        AssertRotation(point.localRotation, originalRotation);
    }

    [Test]
    public void MapOptionIsIndependentFromEventOptionAndRestoresWhenDisabled()
    {
        Set("useEventGround", false);
        Set("isMapSelectionPresentation", true);
        Set("faceEventCharactersToCamera", false);
        Invoke("LateUpdate");
        AssertRotation(point.rotation, cameraObject.transform.rotation);
        Set("faceMapCharactersToCamera", false);
        Invoke("LateUpdate");
        AssertRotation(point.localRotation, originalRotation);
    }

    private void Set(string name, object value) => typeof(MapRoomController)
        .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(controller, value);

    private void Invoke(string name) => typeof(MapRoomController)
        .GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(controller, null);

    private static void AssertRotation(Quaternion actual, Quaternion expected) =>
        Assert.That(Quaternion.Angle(actual, expected), Is.LessThan(0.01f));
}
