using System;
using UnityEngine;

// 상태 효과 VFX는 Buff / Debuff 공용 프리팹 두 개로 통일합니다.
// 아래 ID 목록은 어떤 효과가 Buff인지 Debuff인지 분류하는 용도입니다.
[CreateAssetMenu(
    fileName = "StatusVfxDatabase",
    menuName = "Relic/Battle/Status VFX Database")]
public class StatusVfxDatabase : ScriptableObject
{
    [Header("Shared VFX")]
    [Tooltip("Buff 목록에 있는 상태 효과가 걸릴 때 재생할 공용 VFX입니다.")]
    [SerializeField] private BattleVfxEntry buffVfx = new();

    [Tooltip("Debuff 목록에 있는 상태 효과가 걸릴 때 재생할 공용 VFX입니다.")]
    [SerializeField] private BattleVfxEntry debuffVfx = new();

    [Header("Buff")]
    [Tooltip("Buff VFX를 재생할 상태 효과 ID 목록입니다. 예: E_Boost")]
    [SerializeField] private string[] buffEffectIds = Array.Empty<string>();

    [Header("Debuff")]
    [Tooltip("Debuff VFX를 재생할 상태 효과 ID 목록입니다. 예: E_Poison")]
    [SerializeField] private string[] debuffEffectIds = Array.Empty<string>();

    public bool TryGetVfx(string effectId, out BattleVfxEntry vfx) =>
        TryGetVfx(effectId, out vfx, out _);

    public bool TryGetVfx(string effectId, out BattleVfxEntry vfx, out bool isBuff)
    {
        vfx = null;
        isBuff = false;
        if (string.IsNullOrWhiteSpace(effectId))
            return false;

        string targetId = effectId.Trim();

        if (ContainsId(buffEffectIds, targetId))
        {
            isBuff = true;
            vfx = buffVfx;
        }
        else if (ContainsId(debuffEffectIds, targetId))
        {
            vfx = debuffVfx;
        }

        return vfx != null && vfx.prefab != null;
    }

    public BattleVfxEntry GetVfx(string effectId)
    {
        return TryGetVfx(effectId, out BattleVfxEntry vfx) ? vfx : null;
    }

    private static bool ContainsId(string[] ids, string effectId)
    {
        if (ids == null)
            return false;

        for (int i = 0; i < ids.Length; i++)
        {
            if (!string.IsNullOrWhiteSpace(ids[i]) &&
                string.Equals(ids[i].Trim(), effectId, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
