using UnityEngine;

/// <summary>
/// 전투 행동의 연출 재생 속도만 관리합니다.
/// 예약 턴, 전투 판정, 전역 Time.timeScale에는 관여하지 않습니다.
/// </summary>
public static class BattlePresentationSpeedSettings
{
    public const string PreferenceKey = "Relic.BattlePresentationSpeedIndex";

    // 표시 배속과 실제 연출 속도는 별도로 관리합니다.
    // 기본 1초 연출이 각각 0.90 / 0.70 / 약 0.33초에 실행되도록 설정합니다.
    // 2배속은 화면에 2.0X로 표시하지만 실제로는 3배로 재생합니다.
    private static readonly float[] DisplayMultipliers = { 1f, 1.5f, 2f };
    private static readonly float[] Multipliers = { 1f / 0.90f, 1f / 0.70f, 3f };

    private static int SavedIndex => SanitizeIndex(CloudPreferences.Options.GetInt(PreferenceKey, 0));
    internal static int? PreviewIndex { get; private set; }
    public static int CurrentIndex => PreviewIndex ?? SavedIndex;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    internal static void CancelPreview() => PreviewIndex = null;

    internal static void Preview(int index)
    {
        index = SanitizeIndex(index);
        PreviewIndex = index == SavedIndex ? null : index;
    }

    public static float CurrentMultiplier => Multipliers[CurrentIndex];
    public static float CurrentDisplayMultiplier => DisplayMultipliers[CurrentIndex];

    public static int OptionCount => Multipliers.Length;

    public static float GetMultiplier(int index)
    {
        return Multipliers[SanitizeIndex(index)];
    }

    public static void SetSelectedIndex(int index)
    {
        CloudPreferences.Options.SetInt(PreferenceKey, SanitizeIndex(index));
        CancelPreview();
        CloudPreferences.Options.Save();
    }

    public static float ScaleDuration(float duration)
    {
        return Mathf.Max(0f, duration) / CurrentMultiplier;
    }

    private static int SanitizeIndex(int index)
    {
        return Mathf.Clamp(index, 0, Multipliers.Length - 1);
    }
}
