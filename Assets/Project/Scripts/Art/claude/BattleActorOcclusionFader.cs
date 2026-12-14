using System.Collections.Generic;
using Relic.Gameplay.Monster;
using UnityEngine;

/// <summary>
/// 전투 행동 중, 행동하는 유닛보다 앞에 그려지는 유닛(캐릭터/몬스터)을 반투명하게 만듭니다.
/// 행동의 대상 유닛은 제외합니다. 필요할 때 자동으로 생성됩니다.
/// BattleCameraController.ZoomForActionTargets에서 Begin, 카메라 복귀 시 End가 호출됩니다.
/// </summary>
public sealed class BattleActorOcclusionFader : MonoBehaviour
{
    // 반투명 알파 배율(0~1). 0.5 = 50%
    public const float FadedAlpha = 0.5f;
    // 반투명으로 바뀌거나 돌아오는 시간(초)
    public const float FadeDuration = 0.15f;

    private const string SpriteRootName = "SpriteRoot";
    private const string IdleBackName = "Idle_Back";

    private sealed class UnitState
    {
        public SpriteRenderer[] renderers;
        public float[] originalAlphas;
        public float[] appliedAlphas;
        public float fade = 1f;
        public bool wantFaded;
    }

    private static BattleActorOcclusionFader instance;

    private Transform actor;
    private bool active;
    private readonly HashSet<Transform> excluded = new();
    private readonly List<Transform> units = new();
    private readonly Dictionary<Transform, UnitState> states = new();
    private readonly List<Transform> removeBuffer = new();
    private static readonly HashSet<int> actionRangeCells = new();

    public static void Begin(Transform caster, IEnumerable<Transform> targets)
    {
        Transform actorRoot = ResolveUnitRoot(caster);
        if (actorRoot == null)
            return;

        EnsureInstance();
        instance.BeginInternal(actorRoot, targets);
    }

    /// <summary>
    /// 현재 행동의 실행 범위 칸을 설정합니다. 이 칸을 차지한 유닛은 반투명에서 제외됩니다.
    /// BattleActionRunner.ShowExecutionRange에서 호출됩니다.
    /// </summary>
    public static void SetActionRange(IEnumerable<int> rangeGridIndices)
    {
        actionRangeCells.Clear();
        if (rangeGridIndices == null)
            return;

        foreach (int index in rangeGridIndices)
            actionRangeCells.Add(index);
    }

    /// <summary>반투명을 서서히 원래대로 되돌립니다.</summary>
    public static void End()
    {
        if (instance != null)
            instance.active = false;
        actionRangeCells.Clear();
    }

    /// <summary>반투명을 즉시 원래대로 되돌립니다.</summary>
    public static void EndImmediate()
    {
        if (instance != null)
            instance.RestoreAll();
        actionRangeCells.Clear();
    }

    private static void EnsureInstance()
    {
        if (instance != null)
            return;

        GameObject go = new GameObject(nameof(BattleActorOcclusionFader));
        instance = go.AddComponent<BattleActorOcclusionFader>();
    }

    private void BeginInternal(Transform actorRoot, IEnumerable<Transform> targets)
    {
        actor = actorRoot;
        excluded.Clear();
        excluded.Add(actorRoot);

        if (targets != null)
        {
            foreach (Transform target in targets)
            {
                Transform targetRoot = ResolveUnitRoot(target);
                if (targetRoot != null)
                    excluded.Add(targetRoot);
            }
        }

        units.Clear();
        foreach (BattleCharacter character in FindObjectsByType<BattleCharacter>(FindObjectsSortMode.None))
            units.Add(character.transform);
        foreach (MonsterUnit monster in FindObjectsByType<MonsterUnit>(FindObjectsSortMode.None))
            units.Add(monster.transform);

        active = true;
    }

    private void LateUpdate()
    {
        foreach (UnitState state in states.Values)
            state.wantFaded = false;

        if (active && actor != null && actor.gameObject.activeInHierarchy)
            MarkUnitsInFrontOfActor();

        float step = (1f - FadedAlpha) * Time.unscaledDeltaTime / Mathf.Max(0.01f, FadeDuration);
        removeBuffer.Clear();

        foreach (KeyValuePair<Transform, UnitState> pair in states)
        {
            UnitState state = pair.Value;
            if (pair.Key == null)
            {
                removeBuffer.Add(pair.Key);
                continue;
            }

            float target = state.wantFaded ? FadedAlpha : 1f;
            state.fade = Mathf.MoveTowards(state.fade, target, step);
            Apply(state);

            if (!state.wantFaded && state.fade >= 1f)
            {
                Restore(state);
                removeBuffer.Add(pair.Key);
            }
        }

        for (int i = 0; i < removeBuffer.Count; i++)
            states.Remove(removeBuffer[i]);
    }

    private void MarkUnitsInFrontOfActor()
    {
        SpriteRenderer actorRenderer = FindSortRenderer(actor);
        if (actorRenderer == null)
            return;

        int actorLayer = SortingLayer.GetLayerValueFromID(actorRenderer.sortingLayerID);
        int actorOrder = actorRenderer.sortingOrder;

        for (int i = 0; i < units.Count; i++)
        {
            Transform unit = units[i];
            if (unit == null || excluded.Contains(unit) || IsInActionRange(unit) || !unit.gameObject.activeInHierarchy)
                continue;

            SpriteRenderer unitRenderer = FindSortRenderer(unit);
            if (unitRenderer == null)
                continue;

            int layer = SortingLayer.GetLayerValueFromID(unitRenderer.sortingLayerID);
            bool inFront = layer > actorLayer || (layer == actorLayer && unitRenderer.sortingOrder > actorOrder);
            if (!inFront)
                continue;

            if (!states.TryGetValue(unit, out UnitState state))
            {
                state = CreateState(unit);
                states.Add(unit, state);
            }

            state.wantFaded = true;
        }
    }

    private static UnitState CreateState(Transform unit)
    {
        Transform spriteRoot = unit.Find(SpriteRootName);
        Transform source = spriteRoot != null ? spriteRoot : unit;
        SpriteRenderer[] all = source.GetComponentsInChildren<SpriteRenderer>(true);
        List<SpriteRenderer> body = new();

        for (int i = 0; i < all.Length; i++)
        {
            // 캐릭터 하이라이트(Idle_Back)는 BattleCharacter가 알파를 직접 관리하므로 제외합니다.
            if (all[i] != null && !IsUnderIdleBack(all[i].transform, source))
                body.Add(all[i]);
        }

        UnitState state = new UnitState
        {
            renderers = body.ToArray(),
            originalAlphas = new float[body.Count],
            appliedAlphas = new float[body.Count]
        };

        for (int i = 0; i < body.Count; i++)
        {
            state.originalAlphas[i] = body[i].color.a;
            state.appliedAlphas[i] = body[i].color.a;
        }

        return state;
    }

    private static void Apply(UnitState state)
    {
        for (int i = 0; i < state.renderers.Length; i++)
        {
            SpriteRenderer renderer = state.renderers[i];
            if (renderer == null)
                continue;

            Color color = renderer.color;

            // 다른 기능이 알파를 바꿨다면 그 값을 새 기준으로 삼습니다.
            if (Mathf.Abs(color.a - state.appliedAlphas[i]) > 0.001f)
                state.originalAlphas[i] = color.a;

            float alpha = state.originalAlphas[i] * state.fade;
            if (Mathf.Abs(color.a - alpha) > 0.0001f)
            {
                color.a = alpha;
                renderer.color = color;
            }

            state.appliedAlphas[i] = alpha;
        }
    }

    private static void Restore(UnitState state)
    {
        for (int i = 0; i < state.renderers.Length; i++)
        {
            SpriteRenderer renderer = state.renderers[i];
            if (renderer == null)
                continue;

            // 그 사이 다른 기능(예: 사망 페이드)이 알파를 바꿨다면 덮어쓰지 않습니다.
            Color color = renderer.color;
            if (Mathf.Abs(color.a - state.appliedAlphas[i]) > 0.001f)
                continue;

            color.a = state.originalAlphas[i];
            renderer.color = color;
        }
    }

    private void RestoreAll()
    {
        active = false;
        foreach (UnitState state in states.Values)
            Restore(state);
        states.Clear();
    }

    private void OnDisable()
    {
        RestoreAll();
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    // 행동 범위(실행 범위 칸) 안에 있는 유닛은 피격·버프·디버프 대상이므로 반투명에서 제외합니다.
    private static bool IsInActionRange(Transform unit)
    {
        if (actionRangeCells.Count == 0)
            return false;

        BattleCharacter character = unit.GetComponent<BattleCharacter>();
        if (character != null)
            return actionRangeCells.Contains(character.CurrentGridIndex);

        MonsterUnit monster = unit.GetComponent<MonsterUnit>();
        if (monster == null)
            return false;

        IReadOnlyList<int> cells = monster.OccupiedGridIndices;
        if (cells != null)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                if (actionRangeCells.Contains(cells[i]))
                    return true;
            }
        }

        return actionRangeCells.Contains(monster.MainGridIndex);
    }

    private static Transform ResolveUnitRoot(Transform source)
    {
        if (source == null)
            return null;

        BattleCharacter character = source.GetComponentInParent<BattleCharacter>();
        if (character != null)
            return character.transform;

        MonsterUnit monster = source.GetComponentInParent<MonsterUnit>();
        return monster != null ? monster.transform : null;
    }

    private static SpriteRenderer FindSortRenderer(Transform unit)
    {
        Transform spriteRoot = unit.Find(SpriteRootName);
        if (spriteRoot != null)
        {
            SpriteRenderer own = spriteRoot.GetComponent<SpriteRenderer>();
            if (own != null)
                return own;
            return spriteRoot.GetComponentInChildren<SpriteRenderer>(true);
        }

        return unit.GetComponentInChildren<SpriteRenderer>(true);
    }

    private static bool IsUnderIdleBack(Transform target, Transform stopAt)
    {
        Transform current = target;
        while (current != null && current != stopAt)
        {
            if (string.Equals(current.name, IdleBackName, System.StringComparison.OrdinalIgnoreCase))
                return true;
            current = current.parent;
        }

        return false;
    }
}
