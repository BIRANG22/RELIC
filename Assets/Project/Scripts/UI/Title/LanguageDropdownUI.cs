using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

public class LanguageDropdownUI : MonoBehaviour
{
    [Header("Dropdown")]
    [SerializeField] private TMP_Dropdown languageDropdown;

    [Header("Locale-specific dropdown item fonts")]
    [SerializeField] private LocaleFontDatabase localeFontDatabase;

    private DirectTemplateDropdown directDropdown;

    [Header("Language Preview Objects")]
    [SerializeField] private GameObject krObject;
    [SerializeField] private GameObject enObject;
    [SerializeField] private GameObject scObject;
    [SerializeField] private GameObject tcObject;
    [SerializeField] private GameObject jpObject;
    [SerializeField] private GameObject spObject;

    [Header("Template Sorting")]
    [SerializeField] private int dropdownSortingOrderOffset = 50;

    private readonly List<string> localeCodes = new()
    {
        "ko",
        "en",
        "zh-Hans",
        "zh-Hant",
        "ja",
        "es"
    };

    private bool isInitialized;

    private void Awake()
    {
        directDropdown = DirectTemplateDropdown.Attach(languageDropdown);
        directDropdown?.Configure(dropdownSortingOrderOffset);
        directDropdown?.ConfigureOptionFonts(localeFontDatabase, localeCodes);
    }

    private async void Start()
    {
        await LocalizationSettings.InitializationOperation.Task;

        if (!this || languageDropdown == null)
            return;

        SetupDropdownOptions();
        RefreshSelectionFromCurrentLocale();
        languageDropdown.onValueChanged.AddListener(OnLanguageChanged);

        isInitialized = true;
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged += OnSelectedLocaleChanged;
        if (isInitialized)
            RefreshSelectionFromCurrentLocale();
    }

    private void OnDisable() => LocalizationSettings.SelectedLocaleChanged -= OnSelectedLocaleChanged;

    private void OnSelectedLocaleChanged(Locale _)
    {
        if (isInitialized)
            RefreshSelectionFromCurrentLocale();
    }

    private void OnDestroy()
    {
        if (languageDropdown != null)
        {
            languageDropdown.onValueChanged.RemoveListener(OnLanguageChanged);
        }
    }

    private void SetupDropdownOptions()
    {
        if (languageDropdown == null)
        {
            Debug.LogError("[LanguageDropdownUI] languageDropdown is null.");
            return;
        }

        languageDropdown.ClearOptions();

        var options = new List<TMP_Dropdown.OptionData>
        {
            new("한국어"),
            new("English"),
            new("简体中文"),
            new("繁體中文"),
            new("日本語"),
            new("Español")
        };

        languageDropdown.AddOptions(options);
    }

    private void RefreshSelectionFromCurrentLocale()
    {
        string currentCode = LocalizationSettings.SelectedLocale != null
            ? LocalizationSettings.SelectedLocale.Identifier.Code
            : "ko";
        int index = localeCodes.IndexOf(currentCode);

        if (index < 0)
        {
            index = 0;
        }

        languageDropdown.SetValueWithoutNotify(index);
        languageDropdown.RefreshShownValue();
        directDropdown?.ApplyCaptionFont();
        RefreshLanguagePreview(index);
    }

    private void OnLanguageChanged(int index)
    {
        if (!isInitialized)
            return;

        if (index < 0 || index >= localeCodes.Count)
        {
            Debug.LogWarning($"[LanguageDropdownUI] Invalid dropdown index: {index}");
            return;
        }

        string localeCode = localeCodes[index];
        ApplyLanguage(localeCode);
        RefreshLanguagePreview(index);
        directDropdown?.ApplyCaptionFont();
    }

    private async void ApplyLanguage(string localeCode)
    {
        await LocalizationSettings.InitializationOperation.Task;

        foreach (var locale in LocalizationSettings.AvailableLocales.Locales)
        {
            if (locale.Identifier.Code == localeCode)
            {
                LocalizationSettings.SelectedLocale = locale;
                CloudPreferences.Options.SetString(GameLocalization.SelectedLanguagePreferenceKey, localeCode);
                CloudPreferences.Options.Save();

                Debug.Log($"[LanguageDropdownUI] Language changed: {localeCode}");
                return;
            }
        }

        Debug.LogWarning($"[LanguageDropdownUI] Locale not found: {localeCode}. Add it to Localization Settings > Available Locales.");
        RefreshSelectionFromCurrentLocale();
    }

    private void RefreshLanguagePreview(int index)
    {
        if (krObject != null) krObject.SetActive(index == 0);
        if (enObject != null) enObject.SetActive(index == 1);
        if (scObject != null) scObject.SetActive(index == 2);
        if (tcObject != null) tcObject.SetActive(index == 3);
        if (jpObject != null) jpObject.SetActive(index == 4);
        if (spObject != null) spObject.SetActive(index == 5);
    }

}
