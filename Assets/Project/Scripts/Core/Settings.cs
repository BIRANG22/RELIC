using UnityEngine;

public class Settings : Singleton<Settings>
{
    public float MasterVolume = 1f;
    public float BGMVolume = 0.5f;
    public float SFXVolume = 0.5f;
    public float Brightness = 0.5f;

    public void Load()
    {
        OnboardingToggleDefaults.EnsureInitialized();

        MasterVolume = CloudPreferences.Options.GetFloat("MasterVolume", 1f);
        BGMVolume = CloudPreferences.Options.GetFloat("BGMVolume", 0.5f);
        SFXVolume = CloudPreferences.Options.GetFloat("SFXVolume", 0.5f);
        Brightness = Mathf.Clamp01(CloudPreferences.Options.GetFloat("Brightness", 0.5f));
    }

    public void Save()
    {
        CloudPreferences.Options.SetFloat("MasterVolume", MasterVolume);
        CloudPreferences.Options.SetFloat("BGMVolume", BGMVolume);
        CloudPreferences.Options.SetFloat("SFXVolume", SFXVolume);
        CloudPreferences.Options.SetFloat("Brightness", Mathf.Clamp01(Brightness));
        CloudPreferences.Options.Save();
    }
}

public static class OnboardingToggleDefaults
{
    private const string DefaultsVersionPrefsKey = "Dustium.OnboardingToggleDefaultsVersion";
    private const int CurrentDefaultsVersion = 3;

    /// <summary>
    /// 새 온보딩 설정을 처음 적용할 때 인트로와 전체 튜토리얼을 ON 상태로 맞춥니다.
    /// 이후에는 사용자가 변경하거나 1회 진행으로 소비된 값을 그대로 유지합니다.
    /// </summary>
    public static void EnsureInitialized()
    {
        int appliedVersion = CloudPreferences.Profile.GetInt(DefaultsVersionPrefsKey, 0);
        if (appliedVersion >= CurrentDefaultsVersion)
            return;

        // 기존 TutorialToggle1은 전투 패널 표시 설정이었지만,
        // 버전 3부터는 새 게임에서 전체 튜토리얼을 진행할지 결정하는 설정으로 전환합니다.
        if (appliedVersion < 3)
            TutorialSettings.SetShouldPlayTutorial(true);

        CloudPreferences.Profile.SetInt(DefaultsVersionPrefsKey, CurrentDefaultsVersion);
        CloudPreferences.Profile.Save();
    }
}

public static class TutorialSettings
{
    public const string TutorialSeenPrefsKey = "Dustium.TutorialSeen";
    private const string BattleGuideHandledKey = "Dustium.BattleGuideHandled";
    public static bool BattleGuideHandled => CloudPreferences.Profile.GetInt(BattleGuideHandledKey, 0) == 1;

    public static void MarkBattleGuideHandled()
    {
        if (BattleGuideHandled) return;
        CloudPreferences.Profile.SetInt(BattleGuideHandledKey, 1);
        CloudPreferences.Profile.Save();
    }

    public static void ResetBattleGuide()
    {
        CloudPreferences.Profile.DeleteKey(BattleGuideHandledKey);
        CloudPreferences.Profile.Save();
    }


    // This is independent from the replayable tutorial setting.
    private const string FirstCompletionExperienceClaimedKey = "Dustium.TutorialFirstCompletionExperienceClaimed";
    public static bool HasClaimedFirstCompletionExperience =>
        CloudPreferences.Profile.GetInt(FirstCompletionExperienceClaimedKey, 0) == 1;

    public static void MarkFirstCompletionExperienceClaimed()
    {
        CloudPreferences.Profile.SetInt(FirstCompletionExperienceClaimedKey, 1);
        CloudPreferences.Profile.Save();
    }


    // Reset only when all progress is explicitly cleared by the debug shortcut.
    public static void ResetFirstCompletionExperienceClaimed()
    {
        CloudPreferences.Profile.DeleteKey(FirstCompletionExperienceClaimedKey);
        CloudPreferences.Profile.Save();
    }

    private const int SeenValue = 1;
    private const int NotSeenValue = 0;

    public static bool HasSeenTutorial =>
        CloudPreferences.Profile.GetInt(TutorialSeenPrefsKey, NotSeenValue) == SeenValue;

    /// <summary>
    /// ON이면 다음 게임 시작에서 전체 튜토리얼을 진행합니다.
    /// 튜토리얼이 실제 시작되면 자동으로 OFF가 됩니다.
    /// </summary>
    public static bool ShouldPlayTutorial => !HasSeenTutorial;

    public static void SetShouldPlayTutorial(bool shouldPlayTutorial)
    {
        CloudPreferences.Profile.SetInt(
            TutorialSeenPrefsKey,
            shouldPlayTutorial ? NotSeenValue : SeenValue);
        CloudPreferences.Profile.Save();
    }

    public static void MarkTutorialSeen()
    {
        CloudPreferences.Profile.SetInt(TutorialSeenPrefsKey, SeenValue);
        CloudPreferences.Profile.Save();
    }

    public static void ResetTutorialSeenState()
    {
        CloudPreferences.Profile.SetInt(TutorialSeenPrefsKey, NotSeenValue);
        CloudPreferences.Profile.Save();
    }

    // 기존 호출부 호환용입니다. 이제 의미는 "전체 튜토리얼을 다음 시작에 진행할지"입니다.
    public static bool ShouldShowTutorial => ShouldPlayTutorial;
    public static void SetShouldShowTutorial(bool shouldShowTutorial) => SetShouldPlayTutorial(shouldShowTutorial);
    public static void MarkTutorialShown() => MarkTutorialSeen();
}
