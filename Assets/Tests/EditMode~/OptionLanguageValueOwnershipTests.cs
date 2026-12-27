using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Components;

public sealed class OptionLanguageValueOwnershipTests
{
    [TestCase("English")]
    [TestCase("日本語")]
    [TestCase("简体中文")]
    [TestCase("繁體中文")]
    [TestCase("Español")]
    public void Reopen_PreventsRememberedKoreanSourceFromOverwritingSelectedLanguage(string selectedName)
    {
        GameObject root = new GameObject("OptionLanguageOwnership");
        root.SetActive(false);
        try
        {
            OptionPanelUI panel = root.AddComponent<OptionPanelUI>();
            GameObject valueObject = new GameObject("ValueText", typeof(RectTransform));
            valueObject.transform.SetParent(root.transform, false);
            TMP_Text text = valueObject.AddComponent<TextMeshProUGUI>();
            valueObject.AddComponent<LocalizationIgnore>();
            LocalizedTMPText staticWriter = valueObject.AddComponent<LocalizedTMPText>();
            DynamicLocalizedTMPText dynamicWriter = valueObject.AddComponent<DynamicLocalizedTMPText>();
            LocalizeStringEvent legacyWriter = valueObject.AddComponent<LocalizeStringEvent>();

            // The auto-localizer previously captured this source while Korean was selected.
            var source = new DynamicLocalizationSourceState(new LocalizationBindingResolver(new[]
            {
                new LocalizationBindingEntry("ui.option.label.f8b78ea7", "한국어")
            }));
            Assert.That(source.UpdateSource("한국어"), Is.True);
            SetField(dynamicWriter, "sourceState", source);
            SetField(dynamicWriter, "target", text);
            SetField(panel, "languageValueText", text);

            MethodInfo bind = typeof(OptionPanelUI).GetMethod("BindArrowSelectors", BindingFlags.Instance | BindingFlags.NonPublic);
            for (int reopen = 0; reopen < 2; reopen++)
            {
                bind.Invoke(panel, null);
                text.text = selectedName;

                Assert.That(valueObject.GetComponent<LocalizationAutoBindingIgnore>(), Is.Not.Null,
                    "Prevent RuntimeTMPTextAutoLocalizer from attaching another remembered-source writer");
                Assert.That(staticWriter.enabled, Is.False);
                Assert.That(dynamicWriter.enabled, Is.False);
                Assert.That(legacyWriter.enabled, Is.False);

                // The global coordinator directly refreshes disabled writers too.
                dynamicWriter.RefreshForLocale(null);
                staticWriter.RefreshForLocale(null);
                Assert.That(text.text, Is.EqualTo(selectedName));
            }
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [TestCase("ja", "日本語")]
    [TestCase("zh-Hans", "简体中文")]
    [TestCase("zh-Hant", "繁體中文")]
    public void PendingLanguage_KeepsOwnFontDuringKoreanRefresh(string code, string name)
    {
        var root = new GameObject("Option", typeof(RectTransform));
        root.SetActive(false);
        var pending = Locale.CreateLocale(new LocaleIdentifier(code));
        var korean = Locale.CreateLocale(new LocaleIdentifier("ko"));
        try
        {
            var panel = root.AddComponent<OptionPanelUI>();
            var text = root.AddComponent<TextMeshProUGUI>();
            var database = LocaleFontDatabaseProvider.LoadDefault();
            Assert.IsTrue(database.TryResolve(code, LocaleFontDatabase.BodyRoleId, out var expected));
            Assert.IsTrue(database.TryResolve("ko", LocaleFontDatabase.BodyRoleId, out var initial));
            text.font = initial;
            SetField(panel, "languageValueText", text);
            SetField(panel, "languageReady", true);
            SetField(panel, "pendingLanguage", pending);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(OptionPanelUI).GetMethod("ProtectLanguageValueOwnership", flags).Invoke(panel, null);
            typeof(OptionPanelUI).GetMethod("RefreshLanguageLabel", flags).Invoke(panel, null);
            Assert.AreEqual(name, text.text);
            Assert.AreSame(expected, text.font);
            Assert.IsFalse(GlobalLocalizedTMPFontApplicator.ApplyToText(text, database, korean));
            Assert.AreSame(expected, text.font);
        }
        finally
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(pending);
            Object.DestroyImmediate(korean);
        }
    }

    private static void SetField(object instance, string name, object value)
    {
        instance.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(instance, value);
    }
}
