using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class TimelineExecutionOwnerVisibilityTests
{
    [Test]
    public void Execution_HidesAllFourIconsAndPreventsReactivation()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Project/PrefabsR/TimelineSlot.prefab");
        var slot = Object.Instantiate(prefab);
        try
        {
            var group = slot.GetComponent<BattleTimelineGroupUI>();
            void Call(string name, params object[] args) =>
                typeof(BattleTimelineGroupUI).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)
                    .Invoke(group, args);
            Call("Awake");
            var container = slot.transform.Find("Icon").gameObject;
            var order = slot.transform.Find("Order01").gameObject;
            bool orderVisible = order.activeSelf;
            for (int i = 1; i <= 4; i++)
                container.transform.Find($"OwnerIcon{i:00}").gameObject.SetActive(true);
            var first = container.transform.Find("OwnerIcon01");
            Vector3 scale = first.localScale;
            Call("BeginOwnerFadeOut");
            Call("AdvanceOwnerFade", 0.1f);
            Assert.That(first.GetComponent<CanvasGroup>().alpha, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(first.localScale.x, Is.EqualTo(scale.x * 0.9f).Within(0.001f));
            Call("AdvanceOwnerFade", 0.1f);
            Assert.That(container.activeSelf, Is.False);
            foreach (Transform icon in container.transform)
                Assert.That(icon.gameObject.activeSelf, Is.False);
            container.SetActive(true);
            first.gameObject.SetActive(true);
            Call("AdvanceOwnerFade", 0.016f);
            Assert.That(first.gameObject.activeSelf, Is.False);
            Assert.That(container.activeSelf, Is.False);
            Assert.That(order.activeSelf, Is.EqualTo(orderVisible));
            Call("BeginOwnerFadeIn");
            Assert.That(container.activeSelf, Is.True);
        }
        finally { Object.DestroyImmediate(slot); }
    }
}
