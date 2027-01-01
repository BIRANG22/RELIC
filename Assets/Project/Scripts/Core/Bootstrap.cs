using UnityEngine;
using System.Collections;
using UnityEngine.Localization.Settings;
using Relic.Gameplay.Data;

public class Bootstrap : MonoBehaviour
{
    private const string LegacyOptionLanguagePreferenceKey = "OptionPanelUI.LanguageCode";

    [SerializeField] private GameStateType firstState = GameStateType.DemoTitle;
    [SerializeField] private string defaultLanguageCode = "ko";

    [SerializeField] private Sprite startupLogo;
    [SerializeField] private LoadingIndicatorSettings loadingIndicator = new();
    private System.IDisposable startupIndicator;

    private void OnDisable()
    {
        // A single-scene load destroys Bootstrap before ChangeFirstState can resume.
        startupIndicator?.Dispose();
        startupIndicator = null;
    }

    private IEnumerator Start()
    {
        startupIndicator = SceneLoadingIndicator.Show(loadingIndicator, startupLogo);
        try
        {
            yield return null;
            RelicTrace.Log("[Bootstrap] Startup: begin");
            RunStep("Bootstrap.Resolution", ResolutionManager.EnsureInitialized);
            RunStep("Bootstrap.Blur", () => UIBlurBackgroundManager.Instance.name = "SharedBlurRoot");
            RunStep("Bootstrap.Settings", () => { Settings.Instance.Load(); GameBrightnessManager.ApplySavedBrightness(); });
            RunStep("Bootstrap.Save", SaveSystem.Instance.Initialize);
            yield return null;
            RunStep("Bootstrap.Data", () => { DataManager.Instance.Initialize(); SaveSystem.Instance.TryLoadProgress(); InitialDefaultPartySetup.TryInitialize(DataManager.Instance); });
            yield return null;
            RunStep("Bootstrap.Audio", AudioManager.Instance.Initialize);
            RunStep("Bootstrap.Input", InputManager.Instance.Initialize);
            RunStep("Bootstrap.UI", () => { var unused = UIManager.Instance; });
            RunStep("Bootstrap.GameManager", GameManager.Instance.Initialize);
            StartupDiagnostics.Begin("Bootstrap.Localization");
            yield return InitializeLanguage();
            var selectedLocale = LocalizationSettings.SelectedLocale;
            if (selectedLocale != null)
                yield return LocalizationSettings.StringDatabase.GetTableAsync(GameLocalization.TableName, selectedLocale);
            StartupDiagnostics.Success("Bootstrap.Localization");
            yield return null;
            yield return ChangeFirstState();
        }
        finally
        {
            startupIndicator?.Dispose();
            startupIndicator = null;
        }
    }

    private IEnumerator ChangeFirstState()
    {
        var task = GameManager.Instance.StateMachine.ChangeState(firstState);
        while (!task.IsCompleted)
        {
            yield return null;
        }

        if (task.IsFaulted)
        {
            StartupDiagnostics.Fail("Bootstrap.FirstState", task.Exception);
            Debug.LogException(task.Exception);
            yield break;
        }

        RelicTrace.Log($"[Bootstrap] Startup: first state entered ({firstState})");
        StartupDiagnostics.Complete($"state={firstState} scene={UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}");
    }

    private static void RunStep(string step, System.Action action)
    {
        StartupDiagnostics.Begin(step);
        try { action(); StartupDiagnostics.Success(step); }
        catch (System.Exception exception) { StartupDiagnostics.Fail(step, exception); throw; }
    }
    // 저장된 언어가 없을 때 쓸 PC 언어입니다. 지원하지 않는 언어는 기본 언어로 시작합니다.
    private string GetSystemLanguageCode() => Application.systemLanguage switch
    {
        SystemLanguage.Korean => "ko",
        SystemLanguage.English => "en",
        SystemLanguage.Japanese => "ja",
        SystemLanguage.ChineseTraditional => "zh-Hant",
        SystemLanguage.Chinese or SystemLanguage.ChineseSimplified => "zh-Hans",
        SystemLanguage.Spanish => "es",
        _ => defaultLanguageCode
    };

    private IEnumerator InitializeLanguage()
    {
        yield return LocalizationSettings.InitializationOperation;

        string savedLanguageCode = CloudPreferences.Options.GetString(
            GameLocalization.SelectedLanguagePreferenceKey,
            CloudPreferences.Options.GetString(LegacyOptionLanguagePreferenceKey, GetSystemLanguageCode()));

        var locales = LocalizationSettings.AvailableLocales.Locales;
        foreach (var locale in locales)
        {
            if (locale.Identifier.Code == savedLanguageCode)
            {
                LocalizationSettings.SelectedLocale = locale;
                yield break;
            }
        }

        Debug.LogWarning($"Saved locale not found: {savedLanguageCode}");

        foreach (var locale in locales)
        {
            if (locale.Identifier.Code == defaultLanguageCode)
            {
                LocalizationSettings.SelectedLocale = locale;
                yield break;
            }
        }
    }
}
