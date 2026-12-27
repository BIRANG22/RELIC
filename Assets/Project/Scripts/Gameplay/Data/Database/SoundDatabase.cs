using System;
using System.Collections.Generic;
using UnityEngine;

public enum SoundCategory
{
    Bgm,
    Sfx,
    Ambience
}

public enum BgmState
{
    TitleMain = 0,
    LobbyMain = 2,
    Lobby1 = 3,
    Lobby2 = 4,
    Lobby3 = 5,
    Stage1Common = 6,
    Stage1Elite = 7,
    Stage1TutorialBattle = 8,
    Stage1Boss = 9,
    Stage1Start = 10,
    Stage1Special = 11,
    Stage1Shop = 12,
    Stage1Rest = 13,
    Stage1LowHealth = 14,
    Stage1BossIntro = 15,
    Stage1Defeat = 16,
    Stage1TutorialEvent = 17,
    ArabellaPhase2 = 18,
    Stage1BossVictory = 19,
    LycanPhase1 = 20,
    LycanPhase2 = 21
}

[AttributeUsage(AttributeTargets.Field)]
public sealed class SoundIdAttribute : PropertyAttribute
{
    public const string DefaultDatabasePath = "Assets/DB/SoundDatabase.asset";

    public SoundCategory Category { get; }
    public string DatabasePath { get; }

    public SoundIdAttribute(SoundCategory category)
        : this(category, DefaultDatabasePath)
    {
    }

    public SoundIdAttribute(SoundCategory category, string databasePath)
    {
        Category = category;
        DatabasePath = string.IsNullOrWhiteSpace(databasePath)
            ? DefaultDatabasePath
            : databasePath;
    }
}

[CreateAssetMenu(menuName = "Relic/Data/Sound Database")]
public class SoundDatabase : ScriptableObject
{
    [SerializeField] private List<BgmData> bgmList = new();
    [SerializeField] private List<SoundData> ambienceList = new();
    [SerializeField] private List<SoundData> sfxList = new();
    [SerializeField] private List<SoundData> eventSfxList = new();
    [SerializeField] private List<VfxSoundData> playerSkillVfxSfxList = new();
    [SerializeField] private List<VfxSoundData> gridEffectVfxSfxList = new();
    [SerializeField] private List<VfxSoundData> monsterSkillVfxSfxList = new();

    // Optional additive cues keyed by Character:<SkillId> or Monster:<SkillId>.
    [SerializeField] private List<SkillSoundData> skillSfxList = new();
    public bool TryGetSkillSfx(string key, out SkillSoundData data)
    {
        data = null;
        if (string.IsNullOrWhiteSpace(key) || skillSfxList == null) return false;
        foreach (var entry in skillSfxList)
            if (entry != null && string.Equals(entry.key?.Trim(), key.Trim(), StringComparison.Ordinal))
            { data = entry; return true; }
        return false;
    }
    private Dictionary<string, SoundData> sfxById;
    private Dictionary<BgmState, BgmData> bgmByState;
    private Dictionary<GameObject, VfxSoundData> skillVfxSfxByPrefab;

    public IReadOnlyList<BgmData> BgmEntries => bgmList;
    public IReadOnlyList<SoundData> AmbienceEntries => ambienceList;
    public IReadOnlyList<SoundData> SfxEntries => sfxList;
    public IReadOnlyList<SoundData> EventSfxEntries => eventSfxList;
    public IReadOnlyList<VfxSoundData> PlayerSkillVfxSfxEntries => playerSkillVfxSfxList;
    public IReadOnlyList<VfxSoundData> GridEffectVfxSfxEntries => gridEffectVfxSfxList;
    public IReadOnlyList<VfxSoundData> MonsterSkillVfxSfxEntries => monsterSkillVfxSfxList;

    public void Initialize()
    {
        sfxById = new Dictionary<string, SoundData>(StringComparer.Ordinal);
        bgmByState = new Dictionary<BgmState, BgmData>();
        skillVfxSfxByPrefab = new Dictionary<GameObject, VfxSoundData>();

        RegisterBgmList();
        NormalizeAmbienceList();
        RegisterSfxList(sfxList, "SFX");
        RegisterSfxList(eventSfxList, "Event SFX");
        RegisterVfxSoundList(playerSkillVfxSfxList, "Player Skill VFX SFX");
        RegisterVfxSoundList(gridEffectVfxSfxList, "Grid Effect VFX SFX");
        RegisterVfxSoundList(monsterSkillVfxSfxList, "Monster Skill VFX SFX");
    }

    public bool TryGetBgm(BgmState state, out BgmData bgm)
    {
        if (bgmByState == null)
            Initialize();

        bgm = null;
        return bgmByState.TryGetValue(state, out bgm) && bgm != null;
    }

    public bool TryGetSfx(string id, out SoundData sfx)
    {
        if (sfxById == null)
            Initialize();

        id = NormalizeId(id);
        sfx = null;
        return !string.IsNullOrEmpty(id) && sfxById.TryGetValue(id, out sfx) && sfx != null;
    }

    public bool TryGetAmbience(string id, out SoundData ambience)
    {
        if (sfxById == null)
            Initialize();

        id = NormalizeId(id);
        ambience = null;

        if (string.IsNullOrEmpty(id) || ambienceList == null)
            return false;

        foreach (SoundData data in ambienceList)
        {
            if (data == null || data.clip == null)
                continue;

            if (string.Equals(NormalizeId(data.id), id, StringComparison.Ordinal))
            {
                ambience = data;
                return true;
            }
        }

        return false;
    }

    public bool TryGetSkillVfxSfx(GameObject vfxPrefab, out VfxSoundData data)
    {
        if (skillVfxSfxByPrefab == null)
            Initialize();

        data = null;

        return vfxPrefab != null &&
            skillVfxSfxByPrefab.TryGetValue(vfxPrefab, out data) &&
            data != null;
    }

    private void RegisterBgmList()
    {
        if (bgmList == null)
            return;

        foreach (BgmData data in bgmList)
        {
            if (data == null || data.mainClip == null || data.mainClip.clip == null)
                continue;

            data.Normalize();

            if (bgmByState.ContainsKey(data.state))
            {
                Debug.LogWarning($"[SoundDatabase] Duplicate BGM state: {data.state}");
                continue;
            }

            bgmByState.Add(data.state, data);
        }
    }

    private void NormalizeAmbienceList()
    {
        ambienceList ??= new List<SoundData>();

        foreach (SoundData data in ambienceList)
        {
            if (data == null)
                continue;

            data.volume = Mathf.Clamp01(data.volume);
        }
    }

    private void RegisterSfxList(
        IReadOnlyList<SoundData> entries,
        string label)
    {
        if (entries == null)
            return;

        foreach (SoundData data in entries)
        {
            if (data == null || data.clip == null)
                continue;

            data.volume = Mathf.Clamp01(data.volume);

            RegisterIds(sfxById, data, label);
        }
    }

    private void RegisterVfxSoundList(
        IReadOnlyList<VfxSoundData> entries,
        string label)
    {
        if (entries == null)
            return;

        foreach (VfxSoundData data in entries)
        {
            if (data == null || data.vfxPrefab == null)
                continue;

            data.Normalize();

            if (!skillVfxSfxByPrefab.ContainsKey(data.vfxPrefab))
                skillVfxSfxByPrefab.Add(data.vfxPrefab, data);
            else
                Debug.LogWarning($"[SoundDatabase] Duplicate {label} Prefab: {data.vfxPrefab.name}");
        }
    }

    private static void RegisterIds(
        Dictionary<string, SoundData> map,
        SoundData data,
        string label)
    {
        RegisterId(map, data, data.id, label);

        if (data.aliases == null)
            return;

        foreach (string alias in data.aliases)
            RegisterId(map, data, alias, label);
    }

    private static void RegisterId(
        Dictionary<string, SoundData> map,
        SoundData data,
        string id,
        string label)
    {
        id = NormalizeId(id);
        if (string.IsNullOrEmpty(id))
            return;

        if (!map.ContainsKey(id))
            map.Add(id, data);
        else
            Debug.LogWarning($"[SoundDatabase] Duplicate {label} ID: {id}");
    }

    private static string NormalizeId(string id)
    {
        return string.IsNullOrWhiteSpace(id) ? string.Empty : id.Trim();
    }
}

[Serializable]
public class BgmData
{
    public BgmState state;
    public BgmClipData mainClip;
    public List<BgmClipData> ambienceClips = new();

    public void Normalize()
    {
        mainClip?.Normalize();
        ambienceClips ??= new List<BgmClipData>();

        foreach (BgmClipData ambienceClip in ambienceClips)
            ambienceClip?.Normalize();
    }
}

[Serializable]
public class BgmClipData
{
    public AudioClip clip;

    [Range(0f, 1f)]
    public float volume = 1f;

    [Range(SoundData.MinPitch, SoundData.MaxPitch)]
    public float pitch = 1f;

    public bool loop = true;
    [Tooltip("전체 클립 대신 지정 구간을 반복합니다.")]
    public bool useLoopRegion;
    [Min(0f)] public float loopStartSeconds;
    [Min(0f), Tooltip("0 이하면 클립 끝을 사용합니다.")]
    public float loopEndSeconds;
    public bool useRandomPitch;

    [Range(SoundData.MinPitch, SoundData.MaxPitch)]
    public float randomPitchMin = 1f;

    [Range(SoundData.MinPitch, SoundData.MaxPitch)]
    public float randomPitchMax = 1f;

    public float GetPlaybackPitch()
    {
        if (!useRandomPitch)
            return SoundData.ClampPlaybackPitch(pitch);

        float min = SoundData.ClampPlaybackPitch(randomPitchMin);
        float max = SoundData.ClampPlaybackPitch(randomPitchMax);
        if (min > max)
            (min, max) = (max, min);

        return Mathf.Approximately(min, max)
            ? min
            : UnityEngine.Random.Range(min, max);
    }

    public void Normalize()
    {
        volume = Mathf.Clamp01(volume);
        pitch = SoundData.ClampPlaybackPitch(pitch);
        randomPitchMin = SoundData.ClampPlaybackPitch(randomPitchMin);
        randomPitchMax = SoundData.ClampPlaybackPitch(randomPitchMax);
        loopStartSeconds = Mathf.Max(0f, loopStartSeconds);
        loopEndSeconds = Mathf.Max(0f, loopEndSeconds);
    }

    public bool TryGetLoopSamples(out int startSample, out int endSample)
    {
        startSample = 0;
        endSample = 0;
        if (!loop || !useLoopRegion || clip == null || clip.frequency <= 0 || clip.samples <= 0)
            return false;

        startSample = Mathf.RoundToInt(loopStartSeconds * clip.frequency);
        endSample = loopEndSeconds > 0f
            ? Mathf.RoundToInt(loopEndSeconds * clip.frequency)
            : clip.samples;
        endSample = Mathf.Min(endSample, clip.samples);
        return startSample >= 0 && startSample < endSample;
    }

    public static int WrapLoopSample(int currentSample, int startSample, int endSample)
    {
        int length = endSample - startSample;
        return length > 0 ? startSample + Mathf.Max(0, currentSample - endSample) % length : currentSample;
    }
}

[Serializable]
public class SkillSoundData
{
    public string key;
    [Min(0.01f)] public float loopDuration = 2f;
    public List<VfxSoundCue> cues = new();
}
[Serializable]
public class VfxSoundData
{
    [InspectorName("Name")]
    [Tooltip("플레이어/몬스터 스킬 SFX 항목을 구분하기 위해 직접 지정하는 이름입니다.")]
    public string displayName;

    public GameObject vfxPrefab;
    public List<VfxSoundCue> cues = new();

    public IReadOnlyList<VfxSoundCue> Cues => cues ??= new List<VfxSoundCue>();

    public bool HasPlayableCue
    {
        get
        {
            if (cues == null)
                return false;

            for (int i = 0; i < cues.Count; i++)
            {
                if (cues[i] != null && cues[i].clip != null)
                    return true;
            }

            return false;
        }
    }

    public void Normalize()
    {
        cues ??= new List<VfxSoundCue>();

        for (int i = 0; i < cues.Count; i++)
            cues[i]?.Normalize();
    }
}

[Serializable]
public class VfxSoundCue
{
    public AudioClip clip;

    [Min(0f)]
    public float delay;

    [Range(0f, 1f)]
    public float volume = 1f;

    [Range(SoundData.MinPitch, SoundData.MaxPitch)]
    public float pitch = 1f;

    public bool loop;

    [Tooltip("같은 행동의 다단 공격에서 이 Cue를 첫 번째 타격에만 재생합니다.")]
    public bool playOncePerAction;

    public bool useRandomPitch;

    [Tooltip("활성화하면 공용 SFX AudioSource 대신 이 Cue의 2D/3D 공간 혼합값을 사용합니다.")]
    public bool overrideSpatialBlend;

    [Range(0f, 1f)]
    public float spatialBlend;

    [Range(SoundData.MinPitch, SoundData.MaxPitch)]
    public float randomPitchMin = 1f;

    [Range(SoundData.MinPitch, SoundData.MaxPitch)]
    public float randomPitchMax = 1f;

    public float GetPlaybackPitch()
    {
        if (!useRandomPitch)
            return SoundData.ClampPlaybackPitch(pitch);

        float min = SoundData.ClampPlaybackPitch(randomPitchMin);
        float max = SoundData.ClampPlaybackPitch(randomPitchMax);

        if (min > max)
            (min, max) = (max, min);

        return Mathf.Approximately(min, max)
            ? min
            : UnityEngine.Random.Range(min, max);
    }

    public void Normalize()
    {
        delay = Mathf.Max(0f, delay);
        volume = Mathf.Clamp01(volume);
        pitch = SoundData.ClampPlaybackPitch(pitch);
        randomPitchMin = SoundData.ClampPlaybackPitch(randomPitchMin);
        randomPitchMax = SoundData.ClampPlaybackPitch(randomPitchMax);
        spatialBlend = Mathf.Clamp01(spatialBlend);
    }
}

[Serializable]
public class SoundData
{
    public const float MinPitch = 0f;
    public const float MaxPitch = 3f;

    public string id;
    public List<string> aliases = new();
    public AudioClip clip;

    [Range(0f, 1f)]
    public float volume = 1f;

    [Range(MinPitch, MaxPitch)]
    public float pitch = 1f;

    public bool loop;

    public bool useRandomPitch;

    [Range(MinPitch, MaxPitch)]
    public float randomPitchMin = 1f;

    [Range(MinPitch, MaxPitch)]
    public float randomPitchMax = 1f;

    public float GetPlaybackPitch()
    {
        if (!useRandomPitch)
            return ClampPlaybackPitch(pitch);

        float min = ClampPlaybackPitch(randomPitchMin);
        float max = ClampPlaybackPitch(randomPitchMax);

        if (min > max)
            (min, max) = (max, min);

        return Mathf.Approximately(min, max)
            ? min
            : UnityEngine.Random.Range(min, max);
    }

    public static float ClampPlaybackPitch(float value)
    {
        return Mathf.Clamp(value, MinPitch, MaxPitch);
    }
}
