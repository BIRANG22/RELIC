using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class ImpactVfxSpawnPositionProbe : MonoBehaviour
{
    public Vector3 EnabledPosition { get; private set; }
    private void OnEnable() => EnabledPosition = transform.position;
}

public class ImpactVfxSpawnPositionTests
{
    [UnityTest]
    public IEnumerator LegacyMode_UsesDirectRenderersAndPreservesRelativeOrderWhenMoving()
    {
        var template = new GameObject("MovingVfx");
        template.AddComponent<SpriteRenderer>().sortingOrder = 3;
        var child = new GameObject("Child");
        child.transform.SetParent(template.transform, false);
        child.AddComponent<SpriteRenderer>().sortingOrder = -2;
        var entry = new BattleVfxEntry
        {
            prefab = template,
            renderMode = BattleVfxRenderMode.IndividualWorldRenderTexture,
            proxySortingOrderOffset = 7,
            proxyYMultiplier = 100
        };
        BattleWorldVfxHandle handle = null;
        try
        {
            Assert.IsTrue(BattleWorldVfxHandle.TrySpawnDirect(entry, Vector3.up, 0, 10f, null, out handle));
            var renderers = handle.GetComponentsInChildren<SpriteRenderer>();
            Assert.That(renderers.Length, Is.EqualTo(2));
            Assert.That(renderers[0].sortingOrder, Is.EqualTo(-90));
            Assert.That(renderers[1].sortingOrder, Is.EqualTo(-95));
            handle.transform.position = Vector3.down;
            yield return null;
            Assert.That(renderers[0].sortingOrder, Is.EqualTo(110));
            Assert.That(renderers[1].sortingOrder, Is.EqualTo(105));
            Assert.That(handle.GetComponentInChildren<Camera>(true), Is.Null);
            Assert.That(handle.GetComponentInChildren<MeshRenderer>(true), Is.Null);
        }
        finally
        {
            if (handle != null) Object.Destroy(handle.gameObject);
            Object.Destroy(template);
        }
    }

    [UnityTest]
    public IEnumerator DirectImpact_IsCreatedAtTargetBeforeOnEnable_AndDoesNotFollowCaster()
    {
        GameObject caster = new("ImpactPositionTestCaster") { layer = 8 };
        GameObject template = new("ImpactPositionTestTemplate");
        GameObject spawnedRoot = null;
        try
        {
            caster.transform.position = new Vector3(-9, 2, 0);
            var animator = caster.AddComponent<BattleUnitAnimator>();
            template.AddComponent<ImpactVfxSpawnPositionProbe>();
            template.layer = 9;
            template.AddComponent<SpriteRenderer>().sortingOrder = 3;
            var child = new GameObject("Nested") { layer = 9 };
            child.transform.SetParent(template.transform, false);
            child.AddComponent<SpriteRenderer>().sortingOrder = -2;
            var routing = new BattleProjectileVfxRenderRoutingOverride
            {
                projectilePrefab = template,
                renderRouting = new BattleVfxEntry { renderMode = BattleVfxRenderMode.DirectWorldRenderer }
            };
            typeof(BattleUnitAnimator).GetField("projectileVfxRenderRoutingOverrides", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(animator, new[] { routing });
            Vector3 target = new(7, 3, 0);
            typeof(BattleUnitAnimator).GetMethod("SpawnImpactVfx", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(animator, new object[] { new BattleProjectileVfxEntry { impactPrefab = template, impactLifeTime = 10 }, target });
            var probes = Object.FindObjectsByType<ImpactVfxSpawnPositionProbe>(FindObjectsSortMode.None);
            ImpactVfxSpawnPositionProbe spawned = null;
            foreach (var probe in probes)
                if (probe.gameObject != template) spawned = probe;
            Assert.That(spawned, Is.Not.Null);
            spawnedRoot = spawned.transform.root.gameObject;
            Assert.That(spawned.gameObject.layer, Is.EqualTo(caster.layer));
            Assert.That(spawned.transform.GetChild(0).gameObject.layer, Is.EqualTo(caster.layer));
            Assert.That(spawnedRoot.GetComponentInChildren<Camera>(true), Is.Null);
            Assert.That(spawnedRoot.GetComponentInChildren<BattleVfxPlaybackPauseController>(), Is.Not.Null);
            Assert.That(spawned.EnabledPosition, Is.EqualTo(target), "OnEnable must never see the caster position");
            caster.transform.position += Vector3.right * 10;
            yield return null;
            Assert.That(spawned.transform.position, Is.EqualTo(target));
        }
        finally
        {
            if (spawnedRoot != null) Object.Destroy(spawnedRoot);
            Object.Destroy(caster);
            Object.Destroy(template);
        }
    }
}
