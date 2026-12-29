using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 이벤트 선택지의 비주얼 액션(MapVisualActor)이 끝날 때까지 걸리는 시간(초)을 설정값으로 계산합니다.
/// VFX의 완료 신호를 기다리지 않으므로, VFX가 없거나 반복되거나 중간에 꺼져도 진행이 멈추지 않습니다.
/// </summary>
public static class EventVisualDuration
{
    /// <summary>해당 액션이 끝날 때까지의 시간입니다. 액션을 찾지 못하면 0입니다.</summary>
    public static float Estimate(string visualObjectId, string actionId)
    {
        string objectId = MapVisualActor.NormalizeId(visualObjectId);
        if (string.IsNullOrEmpty(objectId) || string.IsNullOrWhiteSpace(actionId))
            return 0f;

        float end = 0f;
        foreach (MapVisualActor actor in Object.FindObjectsByType<MapVisualActor>(FindObjectsSortMode.None))
        {
            if (actor != null && MapVisualActor.NormalizeId(actor.VisualObjectId) == objectId)
                end = Mathf.Max(end, Estimate(actor, actionId));
        }

        return end;
    }

    public static float Estimate(MapVisualActor actor, string actionId)
    {
        IReadOnlyList<MapVisualActionEntry> actions = actor != null ? actor.Actions : null;
        if (actions == null)
            return 0f;

        float end = 0f;
        for (int i = 0; i < actions.Count; i++)
        {
            MapVisualActionEntry action = actions[i];
            if (action != null && action.Matches(actionId))
                end = Mathf.Max(end, EstimateAction(action));
        }

        return end;
    }

    private static float EstimateAction(MapVisualActionEntry action)
    {
        float end = 0f;

        if (action.VfxPrefab != null)
            end = Mathf.Max(end, action.VfxLifetime > 0f ? action.VfxLifetime : ParticleEnd(action.VfxPrefab));

        if (action.ApplyLocalPosition && action.PositionTarget != null)
            end = Mathf.Max(end, Mathf.Max(0f, action.PositionDelay) + Mathf.Max(0f, action.PositionDuration));

        if (action.ApplyShake && action.ShakeTarget != null)
            end = Mathf.Max(end, Mathf.Max(0f, action.ShakeDelay) + Mathf.Max(0f, action.ShakeDuration));

        if (action.DisableTargetsOnPlay != null && action.DisableTargetsOnPlay.Exists(target => target != null))
        {
            float fade = action.FadeOutOnDisable ? Mathf.Max(0f, action.DisableFadeDuration) : 0f;
            end = Mathf.Max(end, Mathf.Max(0f, action.DisableDelayOnPlay) + fade);
        }

        if (action.Activations != null)
        {
            foreach (MapVisualActivationEntry activation in action.Activations)
            {
                if (activation == null || !activation.ApplyActiveState || activation.ActiveTarget == null)
                    continue;

                float length = 0f;
                if (activation.ActiveState)
                {
                    // 자동으로 꺼지는 대상은 꺼지는 시점이 끝입니다. 반복 VFX도 여기서 끝이 정해집니다.
                    length = activation.DisableAfterDelay
                        ? Mathf.Max(0f, activation.DisableDelay) + Mathf.Max(0f, activation.FadeOutDuration)
                        : ParticleEnd(activation.ActiveTarget);
                }

                end = Mathf.Max(end, Mathf.Max(0f, activation.ActivationDelay) + length);
            }
        }

        return end;
    }

    // 실제로 그려지는 파티클 중 마지막 파티클이 사라지는 시점입니다. 끝이 없는 반복 파티클은 세지 않습니다.
    private static float ParticleEnd(GameObject root)
    {
        float end = 0f;
        foreach (ParticleSystem particle in root.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = particle.main;
            ParticleSystem.EmissionModule emission = particle.emission;
            ParticleSystemRenderer particleRenderer = particle.GetComponent<ParticleSystemRenderer>();
            if (main.loop || !emission.enabled || particleRenderer == null || !particleRenderer.enabled ||
                !IsActiveUnder(particle.transform, root.transform))
                continue;

            float lastEmission = 0f;
            if (Max(emission.rateOverTime) > 0f || Max(emission.rateOverDistance) > 0f)
            {
                lastEmission = main.duration * Mathf.Max(
                    LastEmittingTime(emission.rateOverTime), LastEmittingTime(emission.rateOverDistance));
            }
            else
            {
                for (int i = 0; i < emission.burstCount; i++)
                {
                    ParticleSystem.Burst burst = emission.GetBurst(i);
                    // cycleCount가 0이면 재생 시간 내내 반복합니다.
                    float burstEnd = burst.cycleCount <= 0
                        ? main.duration
                        : burst.time + (burst.cycleCount - 1) * burst.repeatInterval;
                    lastEmission = Mathf.Max(lastEmission, Mathf.Min(burstEnd, main.duration));
                }
            }

            float length = Max(main.startDelay) + lastEmission + Max(main.startLifetime);
            end = Mathf.Max(end, length / Mathf.Max(0.01f, main.simulationSpeed));
        }

        return end;
    }

    // 방출량 곡선이 중간에 0이 되면 그 시점(0~1)까지만 나옵니다.
    private static float LastEmittingTime(ParticleSystem.MinMaxCurve rate)
    {
        const int Samples = 40;
        for (int i = Samples; i > 0; i--)
        {
            float time = i / (float)Samples;
            if (Mathf.Max(rate.Evaluate(time, 0f), rate.Evaluate(time, 1f)) > 0.001f)
                return Mathf.Min(1f, (i + 1) / (float)Samples);
        }

        return 0f;
    }

    private static float Max(ParticleSystem.MinMaxCurve curve)
    {
        return curve.mode == ParticleSystemCurveMode.Constant || curve.mode == ParticleSystemCurveMode.TwoConstants
            ? curve.constantMax
            : curve.curveMultiplier;
    }

    // 대상 자신은 액션이 켜므로, 그 아래에서 꺼져 있는 오브젝트만 제외합니다.
    private static bool IsActiveUnder(Transform target, Transform root)
    {
        for (Transform current = target; current != null && current != root; current = current.parent)
        {
            if (!current.gameObject.activeSelf)
                return false;
        }

        return true;
    }
}
