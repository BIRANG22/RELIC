using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace Relic.Gameplay.Data
{
    [CreateAssetMenu(menuName = "Relic/Data/Character Icon Database")]
    public class CharacterIconDatabase : ScriptableObject
    {
        [SerializeField] private List<CharacterIconEntry> entries = new();

        private Dictionary<string, CharacterIconEntry> map;

        public void Initialize()
        {
            map = new Dictionary<string, CharacterIconEntry>();

            foreach (var entry in entries)
            {
                if (entry == null)
                    continue;

                if (string.IsNullOrWhiteSpace(entry.CharacterId))
                    continue;

                map[entry.CharacterId] = entry;
            }
        }

        public bool TryGetIcon(string characterId, out Sprite icon)
        {
            icon = null;

            if (map == null)
                Initialize();

            if (!map.TryGetValue(characterId, out var entry))
                return false;

            icon = entry.Icon;
            return icon != null;
        }

        public bool TryGetTimelineIcon(string characterId, out Sprite icon)
        {
            icon = null;

            if (map == null)
                Initialize();

            if (!map.TryGetValue(characterId, out var entry))
                return false;

            icon = entry.TimelineIcon;

            if (icon == null)
                icon = entry.Icon;

            return icon != null;
        }

        public bool TryGetProfilePrefab(string characterId, out GameObject profilePrefab)
        {
            profilePrefab = null;

            if (map == null)
                Initialize();

            if (string.IsNullOrWhiteSpace(characterId) || !map.TryGetValue(characterId.Trim(), out var entry))
                return false;

            profilePrefab = entry.ProfilePrefab;
            return profilePrefab != null;
        }

        public bool TryGetPortrait(string characterId, out Sprite portrait)
        {
            portrait = null;

            if (map == null)
                Initialize();

            if (!map.TryGetValue(characterId, out var entry))
                return false;

            portrait = entry.Portrait;

            if (portrait == null)
                portrait = entry.Icon;

            return portrait != null;
        }

        public bool TryGetReadyClips(string characterId, out AnimationClip idle, out AnimationClip idleEvent)
        {
            idle = null;
            idleEvent = null;

            if (map == null)
                Initialize();

            if (string.IsNullOrWhiteSpace(characterId) || !map.TryGetValue(characterId.Trim(), out var entry))
                return false;

            idle = entry.UnselectedNormalIdleClip;
            idleEvent = entry.SelectedBattleIdleClip;
            return idle != null;
        }

        /// <summary>Ready 패널 캐릭터 카드의 대기 그림과 선택 그림. 선택 그림은 Portrait를 사용합니다.</summary>
        public bool TryGetReadyCardImages(string characterId, out Sprite idle, out Sprite selected)
        {
            idle = null;
            selected = null;

            if (map == null)
                Initialize();

            if (string.IsNullOrWhiteSpace(characterId) || !map.TryGetValue(characterId.Trim(), out var entry))
                return false;

            idle = entry.ReadyCardIdleImage;
            selected = entry.Portrait != null ? entry.Portrait : idle;
            return idle != null;
        }

        public bool TryGetCardImage(string characterId, out Sprite cardImage)
        {
            cardImage = null;
            if (map == null)
                Initialize();
            if (string.IsNullOrWhiteSpace(characterId) || !map.TryGetValue(characterId.Trim(), out var entry))
                return false;
            cardImage = entry.CardImage;
            return cardImage != null;
        }

        public bool TryGetSideImage(string characterId, out Sprite sideImage)
        {
            sideImage = null;

            if (map == null)
                Initialize();

            if (!map.TryGetValue(characterId, out var entry))
                return false;

            sideImage = entry.SideImage;
            return sideImage != null;
        }

        public bool TryGetSkillCutsceneImage(string characterId, out Sprite skillCutsceneImage)
        {
            skillCutsceneImage = null;

            if (map == null)
                Initialize();

            if (string.IsNullOrWhiteSpace(characterId) || !map.TryGetValue(characterId.Trim(), out var entry))
                return false;

            skillCutsceneImage = entry.SkillCutsceneImage;
            return skillCutsceneImage != null;
        }

        public bool TryGetHUDPortraitImage(string characterId, out Sprite portrait)
        {
            portrait = null;

            if (map == null)
                Initialize();

            if (!map.TryGetValue(characterId, out var entry))
                return false;

            portrait = entry.HUDPortraitImage;

            if (portrait == null)
                portrait = entry.SideImage;

            return portrait != null;
        }

        public bool TryGetHUDSelectedPortraitImage(string characterId, out Sprite portrait)
        {
            portrait = null;

            if (map == null)
                Initialize();

            if (!map.TryGetValue(characterId, out var entry))
                return false;

            portrait = entry.HUDSelectedPortraitImage;

            if (portrait == null)
                portrait = entry.HUDPortraitImage;

            if (portrait == null)
                portrait = entry.SideImage;

            return portrait != null;
        }

        [Obsolete("Use TryGetSideImage instead.")]
        public bool TryGetCharBackImage(string characterId, out Sprite charBackImage)
        {
            return TryGetSideImage(characterId, out charBackImage);
        }

        public bool TryGetMark(string characterId, out Sprite mark)
        {
            mark = null;

            if (map == null)
                Initialize();

            if (!map.TryGetValue(characterId, out var entry))
                return false;

            mark = entry.Mark;
            return mark != null;
        }

        public bool TryGetMark2(string characterId, out Sprite mark2)
        {
            mark2 = null;

            if (map == null)
                Initialize();

            if (!map.TryGetValue(characterId, out var entry))
                return false;

            mark2 = entry.Mark2;
            return mark2 != null;
        }
    }

    [Serializable]
    public class CharacterIconEntry
    {
        public string CharacterId;
        public Sprite Icon;
        public Sprite Portrait;
        public Sprite TimelineIcon;
        [FormerlySerializedAs("CharBackImage")]
        public Sprite SideImage;

        [Header("Reward Card Image")]
        public Sprite CardImage;

        [Header("Battle Skill Cutscene")]
        public Sprite SkillCutsceneImage;

        [Header("Battle HUD Portraits")]
        public Sprite HUDPortraitImage;
        public Sprite HUDSelectedPortraitImage;

        [Header("Ready Panel Animation Clips")]
        [FormerlySerializedAs("ReadyIdleClip")]
        public AnimationClip UnselectedNormalIdleClip;
        [FormerlySerializedAs("ReadyEventIdleClip")]
        public AnimationClip SelectedBattleIdleClip;

        [Header("Ready Panel Card")]
        [Tooltip("Ready 패널 캐릭터 카드의 대기 그림입니다. 선택 중에는 Portrait로 바뀝니다.")]
        public Sprite ReadyCardIdleImage;

        [Header("Character Profile")]
        public GameObject ProfilePrefab;

        public Sprite Mark;
        public Sprite Mark2;
    }
}
