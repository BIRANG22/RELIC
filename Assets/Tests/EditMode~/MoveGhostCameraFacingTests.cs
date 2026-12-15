using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public sealed class MoveGhostCameraFacingTests
{
    private GameObject owner;
    private GameObject cameraObject;
    private GameObject prefabObject;
    private MoveGhostPreview preview;
    private Texture2D texture;
    private Sprite sprite;

    [SetUp]
    public void SetUp()
    {
        owner = new GameObject("Ghost preview test");
        GridManager grid = owner.AddComponent<GridManager>();
        preview = owner.AddComponent<MoveGhostPreview>();
        cameraObject = new GameObject("Preview camera", typeof(Camera));
        cameraObject.transform.rotation = Quaternion.Euler(35f, 0f, 0f);
        prefabObject = new GameObject("Ghost template", typeof(SpriteRenderer));
        prefabObject.transform.localScale = Vector3.one * 0.35f;
        Set("gridManager", grid);
        Set("ghostPrefab", prefabObject.GetComponent<SpriteRenderer>());
        Set("viewCamera", cameraObject.GetComponent<Camera>());
        texture = new Texture2D(2, 2);
        sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.zero);
    }

    [TearDown]
    public void TearDown()
    {
        preview.ClearAll();
        Object.DestroyImmediate(owner);
        Object.DestroyImmediate(cameraObject);
        Object.DestroyImmediate(prefabObject);
        Object.DestroyImmediate(sprite);
        Object.DestroyImmediate(texture);
    }

    [Test]
    public void ShowFacesCameraImmediatelyAndRetainsPresentationValues()
    {
        preview.Show("Char_01", sprite, 0, BattleDirection.Left);
        SpriteRenderer ghost = Ghosts["Char_01"];
        AssertFacing(ghost);
        Assert.That(ghost.sprite, Is.SameAs(sprite));
        Assert.That(ghost.flipX, Is.True);
        Assert.That(ghost.color.a, Is.EqualTo(0.4f));
        Assert.That(ghost.transform.localScale, Is.EqualTo(Vector3.one * 0.35f));
        Assert.That(prefabObject.transform.rotation, Is.EqualTo(Quaternion.identity));
    }

    [Test]
    public void ExistingGhostTracksCameraWithoutChangingPositionOrDirection()
    {
        preview.Show("Char_01", sprite, 0, BattleDirection.Left);
        SpriteRenderer ghost = Ghosts["Char_01"];
        Vector3 position = ghost.transform.position;
        cameraObject.transform.rotation = Quaternion.Euler(45f, 12f, -3f);
        typeof(MoveGhostPreview).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(preview, null);
        AssertFacing(ghost);
        Assert.That(ghost.transform.position, Is.EqualTo(position));
        Assert.That(ghost.flipX, Is.True);
        Assert.That(ghost.color.a, Is.EqualTo(0.4f));
        preview.Show("Char_01", sprite, 0, BattleDirection.Right);
        Assert.That(Ghosts["Char_01"], Is.SameAs(ghost));
        Assert.That(ghost.flipX, Is.False);
        AssertFacing(ghost);
        preview.ClearAll();
        Assert.That(Ghosts, Is.Empty);
    }

    private Dictionary<string, SpriteRenderer> Ghosts => (Dictionary<string, SpriteRenderer>)
        typeof(MoveGhostPreview).GetField("ghostsByCharacterId", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(preview);

    private void Set(string name, object value) => typeof(MoveGhostPreview)
        .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(preview, value);

    private void AssertFacing(SpriteRenderer ghost) => Assert.That(
        Quaternion.Angle(ghost.transform.rotation, cameraObject.transform.rotation), Is.LessThan(0.01f));
}
