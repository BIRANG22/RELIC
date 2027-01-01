using NUnit.Framework;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using TMPro;
using UnityEngine.Localization.Components;

public sealed class PlaceholderInteractionSfxTests
{
    [Test]
    public void SettingWarningMessage_RemainsRuntimeOwnedAfterLocalizedWarning()
    {
        GameObject root = new GameObject("SettingWarning");
        GameObject labelObject = new GameObject("Message");
        try
        {
            root.SetActive(false);
            labelObject.transform.SetParent(root.transform);
            TMP_Text label = labelObject.AddComponent<TextMeshProUGUI>();
            LocalizedTMPText staticLocalizer = labelObject.AddComponent<LocalizedTMPText>();
            DynamicLocalizedTMPText dynamicLocalizer = labelObject.AddComponent<DynamicLocalizedTMPText>();
            LocalizeStringEvent stringEvent = labelObject.AddComponent<LocalizeStringEvent>();
            SettingWarningUI warning = root.AddComponent<SettingWarningUI>();
            typeof(SettingWarningUI)
                .GetField("messageText", BindingFlags.Instance | BindingFlags.NonPublic)
                ?.SetValue(warning, label);

            warning.Show("다른 경고 문구");

            Assert.That(root.GetComponent<LocalizationAutoBindingIgnore>(), Is.Not.Null);
            Assert.That(staticLocalizer.enabled, Is.False);
            Assert.That(dynamicLocalizer.enabled, Is.False);
            Assert.That(stringEvent.enabled, Is.False);
            Assert.That(label.text, Is.EqualTo("다른 경고 문구"));
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void SkillChangeSound_PlaysOnlyWhenSkillIdActuallyChanges()
    {
        Assert.That(SkillSettingPanel.ShouldPlaySkillChange("skill.a", "skill.b"), Is.True);
        Assert.That(SkillSettingPanel.ShouldPlaySkillChange("skill.a", "SKILL.A"), Is.False);
        Assert.That(SkillSettingPanel.ShouldPlaySkillChange("", "skill.a"), Is.True);
    }

    [Test]
    public void CharacterSelectionChangeSound_PlaysOnlyForUserInitiatedChanges()
    {
        Assert.That(CharPick.ShouldPlayCharacterChangeSound(true, "Char_01", "Char_02"), Is.True);
        Assert.That(CharPick.ShouldPlayCharacterChangeSound(false, "Char_01", "Char_02"), Is.False);
        Assert.That(CharPick.ShouldPlayCharacterChangeSound(true, "Char_01", "Char_01"), Is.False);
    }

    [Test]
    public void RuneEquipSound_PlaysOnlyAfterEquipmentActuallyChanges()
    {
        Assert.That(RuneSettingPanel.ShouldPlayRuneEquipSound(null, "Rune_01"), Is.True);
        Assert.That(RuneSettingPanel.ShouldPlayRuneEquipSound("Rune_01", "Rune_02"), Is.True);
        Assert.That(RuneSettingPanel.ShouldPlayRuneEquipSound("Rune_01", "RUNE_01"), Is.False);
        Assert.That(RuneSettingPanel.ShouldPlayRuneEquipSound("Rune_01", null), Is.False);
    }

    [Test]
    public void BattleCharacterChangeSound_RequiresTwoDifferentCharacterIds()
    {
        Assert.That(
            BattleTimelineController.ShouldPlayCharacterChangeSound("Char_01", "Char_02"),
            Is.True);
        Assert.That(
            BattleTimelineController.ShouldPlayCharacterChangeSound("Char_01", "CHAR_01"),
            Is.False);
        Assert.That(
            BattleTimelineController.ShouldPlayCharacterChangeSound(null, "Char_01"),
            Is.False);
        Assert.That(
            BattleTimelineController.ShouldPlayCharacterChangeSound("Char_01", null),
            Is.False);
    }

    [Test]
    public void EquipmentAreaClick_IsConsumedEvenWhenSlotActionDoesNothing()
    {
        Assert.That(CharBtn.ShouldConsumeInfoEquipmentAreaClick(true, true), Is.True);
        Assert.That(CharBtn.ShouldConsumeInfoEquipmentAreaClick(true, false), Is.False);
        Assert.That(CharBtn.ShouldConsumeInfoEquipmentAreaClick(false, true), Is.False);
    }

    [Test]
    public void EquipmentAreaPointer_IsExcludedFromCharacterButtonPointerSounds()
    {
        GameObject infoPanel = new GameObject("Info_Panel");
        GameObject characterSelect = new GameObject("CharacterSelect");
        GameObject root = new GameObject("CharBtn");
        GameObject relic = new GameObject("Relic");
        GameObject icon = new GameObject("Icon");
        GameObject unrelated = new GameObject("Background");
        try
        {
            characterSelect.transform.SetParent(infoPanel.transform);
            root.transform.SetParent(characterSelect.transform);
            CharBtn button = root.AddComponent<CharBtn>();
            relic.transform.SetParent(root.transform);
            icon.transform.SetParent(relic.transform);
            unrelated.transform.SetParent(root.transform);

            Assert.That(button.IsInfoEquipmentAreaTransform(icon.transform), Is.True);
            Assert.That(button.IsInfoEquipmentAreaTransform(unrelated.transform), Is.False);
        }
        finally
        {
            Object.DestroyImmediate(infoPanel);
        }
    }

    [Test]
    public void ClickSoundSuppression_DisablesOnlyClickSoundOnSupportedComponents()
    {
        GameObject root = new GameObject("SoundSuppressionTest");
        try
        {
            DBAudioSource dbAudio = root.AddComponent<DBAudioSource>();
            UISoundTrigger uiSound = root.AddComponent<UISoundTrigger>();
            ButtonAnimationCoroutine animation = root.AddComponent<ButtonAnimationCoroutine>();

            dbAudio.SetClickSoundEnabled(false);
            uiSound.SetClickSoundEnabled(false);
            animation.SetClickSoundEnabled(false);

            Assert.That(new SerializedObject(dbAudio).FindProperty("playOnClick").boolValue, Is.False);
            Assert.That(new SerializedObject(uiSound).FindProperty("playClickSound").boolValue, Is.False);
            Assert.That(new SerializedObject(animation).FindProperty("playClickSound").boolValue, Is.False);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [Test]
    public void AudioIds_ExposeEveryPlaceholderInteractionSound()
    {
        Assert.That(AudioIds.Sfx.TutorialTextAdvance, Is.EqualTo("ui.tutorial.text.advance"));
        Assert.That(AudioIds.Sfx.BattleMoveFlipClick, Is.EqualTo("battle.move-flip.click"));
        Assert.That(AudioIds.Sfx.BattleSkillResetCancel, Is.EqualTo("battle.skill.reset-cancel"));
        Assert.That(AudioIds.Sfx.LobbyCharacterSelectionChange, Is.EqualTo("lobby.character.selection.change"));
        Assert.That(AudioIds.Sfx.BattleTimelineMarkerClick, Is.EqualTo("battle.timeline.marker.click"));
        Assert.That(AudioIds.Sfx.LobbyRuneEquip, Is.EqualTo("lobby.rune.equip"));
        Assert.That(AudioIds.Sfx.LobbySkillChange, Is.EqualTo("lobby.skill.change"));
        Assert.That(AudioIds.Sfx.LobbySkillMaterialCombine, Is.EqualTo("lobby.skill-material.combine"));
        Assert.That(AudioIds.Sfx.LobbySkillMaterialRemove, Is.EqualTo("lobby.skill-material.remove"));
        Assert.That(AudioIds.Sfx.LobbyCharacterRemove, Is.EqualTo("lobby.character.remove"));
        Assert.That(AudioIds.Sfx.BattleGridSelectionDrop, Is.EqualTo("battle.grid-selection.drop"));
        Assert.That(AudioIds.Sfx.LobbyEquipmentEquip, Is.EqualTo("lobby.equipment.equip"));
        Assert.That(AudioIds.Sfx.ExplorationReportCountUp, Is.EqualTo("ui.exploration-report.count-up"));
    }

    [TestCase(0, 0)]
    [TestCase(1, 1)]
    [TestCase(4, 4)]
    [TestCase(100, 5)]
    [TestCase(101, 8)]
    [TestCase(500, 8)]
    public void ReportOrbCountFollowsAcquiredDustium(int amount, int expected)
    {
        Assert.That(ExplorationResultPanelUI.CalculateDustiumOrbCount(amount), Is.EqualTo(expected));
    }

    [TestCase(0, 1, 0.12f, 1.2f)]
    [TestCase(0, 5, 0.12f, 1.2f)]
    [TestCase(2, 5, 0.12f, 1.26f)]
    [TestCase(4, 5, 0.12f, 1.32f)]
    [TestCase(7, 8, 0.12f, 1.32f)]
    [TestCase(7, 8, 0f, 1.2f)]
    public void DustiumPitchRiseOnlyAffectsReportPlayback(int index, int count, float rise, float expected)
    {
        var db = AssetDatabase.LoadAssetAtPath<SoundDatabase>("Assets/DB/SoundDatabase.asset");
        Assert.That(db.TryGetSfx(AudioIds.Sfx.DustiumOrb, out var orb), Is.True);
        float offset = ExplorationResultPanelUI.CalculateDustiumPitchOffset(index, count, rise);
        var settings = AudioSourcePlaybackSettings.From(orb, Vector3.zero, Quaternion.identity, null, offset);
        Assert.That(settings.Pitch, Is.EqualTo(expected).Within(0.0001f));
        Assert.That(orb.pitch, Is.EqualTo(1.2f));
    }

    [Test]
    public void ExplorationReportMatchesLobbyDustiumConversionWithoutLooping()
    {
        var database = AssetDatabase.LoadAssetAtPath<SoundDatabase>("Assets/DB/SoundDatabase.asset");
        Assert.That(database.TryGetSfx("dustium.change", out var lobby), Is.True);
        Assert.That(lobby.clip, Is.Not.Null);
        Assert.That(database.TryGetSfx(AudioIds.Sfx.ExplorationReportCountUp, out var sound), Is.True);
        Assert.That(sound.clip, Is.SameAs(lobby.clip));
        Assert.That(sound.pitch, Is.EqualTo(lobby.pitch));
        Assert.That(sound.useRandomPitch, Is.False);
        Assert.That(sound.loop, Is.False);
        Assert.That(database.TryGetSfx(AudioIds.Sfx.DustiumOrb, out var orb), Is.True);
        Assert.That(orb.clip, Is.Not.Null);
        Assert.That(orb.clip.name, Is.EqualTo("orbeffect"));
        Assert.That(orb.loop, Is.False);
        Assert.That(orb.pitch, Is.EqualTo(1.2f));
    }

    [Test]
    public void SoundDatabase_MapsEveryPlaceholderIdToSharedTemporaryClip()
    {
        SoundDatabase database = AssetDatabase.LoadAssetAtPath<SoundDatabase>("Assets/DB/SoundDatabase.asset");
        AudioClip expectedClip = AssetDatabase.LoadAssetAtPath<AudioClip>(
            "Assets/Project/Art/Sound/SFX_TEMP_WRONG_SOUND.mp3");
        Assert.That(database, Is.Not.Null);
        Assert.That(expectedClip, Is.Not.Null);

        var expectedIds = new HashSet<string>
        {
            AudioIds.Sfx.TutorialTextAdvance,
            AudioIds.Sfx.BattleMoveFlipClick,
            AudioIds.Sfx.BattleSkillResetCancel,
            AudioIds.Sfx.LobbyCharacterSelectionChange,
            AudioIds.Sfx.BattleTimelineMarkerClick,
            AudioIds.Sfx.LobbyRuneEquip,
            AudioIds.Sfx.LobbySkillChange,
            AudioIds.Sfx.LobbySkillMaterialCombine,
            AudioIds.Sfx.LobbySkillMaterialRemove,
            AudioIds.Sfx.LobbyCharacterRemove,
            AudioIds.Sfx.BattleGridSelectionDrop,
            AudioIds.Sfx.LobbyEquipmentEquip,
        };

        SerializedProperty entries = new SerializedObject(database).FindProperty("sfxList");
        Assert.That(entries, Is.Not.Null);
        for (int i = 0; i < entries.arraySize; i++)
        {
            SerializedProperty entry = entries.GetArrayElementAtIndex(i);
            string id = entry.FindPropertyRelative("id").stringValue;
            if (!expectedIds.Remove(id))
                continue;

            Assert.That(
                entry.FindPropertyRelative("clip").objectReferenceValue,
                Is.SameAs(expectedClip),
                id);
        }

        Assert.That(expectedIds, Is.Empty);
    }
}
