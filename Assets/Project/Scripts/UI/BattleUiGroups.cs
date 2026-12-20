using UnityEngine;

// Keep the group roots independent of their order and of the resolution viewport.
[DisallowMultipleComponent]
public sealed class BattleUiGroups : MonoBehaviour
{
    [SerializeField] private Transform[] groups = System.Array.Empty<Transform>();

    public static void Show(GameObject target)
    {
        if (target == null) return;

        Transform parent = target.transform.parent;
        if (parent != null && !parent.gameObject.activeSelf)
        {
            var owner = parent.GetComponentInParent<BattleUiGroups>(true);
            if (owner != null && System.Array.IndexOf(owner.groups, parent) >= 0)
                parent.gameObject.SetActive(true);
        }

        if (!target.activeSelf)
            target.SetActive(true);
    }

    // Also handle direct SetActive calls from scene events and close empty groups.
    private void LateUpdate()
    {
        foreach (Transform group in groups)
        {
            if (group == null) continue;
            bool visible = false;
            for (int i = 0; i < group.childCount; i++)
            {
                if (!group.GetChild(i).gameObject.activeSelf) continue;
                visible = true;
                break;
            }

            if (group.gameObject.activeSelf != visible)
                group.gameObject.SetActive(visible);
        }
    }
}
