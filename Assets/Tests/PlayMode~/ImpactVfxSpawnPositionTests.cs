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
    public IEnumerator DirectImpact_IsCreatedAtTargetBeforeOnEnable_AndDoesNotFollowCaster()
    {
        GameObject caster = new("ImpactPositionTestCaster");
        GameObject template = new("ImpactPositionTestTemplate");
        GameObject spawnedRoot = null;
        try
        {
            caster.transform.position = new Vector3(-9, 2, 0);
            var animator = caster.AddComponent<BattleUnitAnimator>();
            template.AddComponent<ImpactVfxSpawnPositionProbe>();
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
