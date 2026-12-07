using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace Relic.Gameplay.Data
{
    [CreateAssetMenu(menuName = "Relic/Data/Erosion Icon Database")]
    public class ErosionIconDatabase : ScriptableObject
    {
        [SerializeField] private Sprite unavailableIcon;
        [SerializeField] private List<ErosionIconEntry> entries = new();
        [SerializeField, HideInInspector] private Sprite[] importedIcons = Array.Empty<Sprite>();

        private Dictionary<string, Sprite> map;

        public Sprite UnavailableIcon => unavailableIcon;
        public int EntryCount => entries != null ? entries.Count : 0;

        private void OnEnable()
        {
            Initialize();
        }

        private void OnValidate()
        {
            map = null;
        }

        public void Initialize()
        {
            var icons = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
            if (importedIcons != null)
            {
                foreach (Sprite sprite in importedIcons)
                {
                    if (sprite != null)
                        icons.TryAdd(sprite.name, sprite);
                }
            }

            if (entries != null)
            {
                foreach (ErosionIconEntry entry in entries)
                {
                    if (entry != null && !string.IsNullOrWhiteSpace(entry.IconKey) && entry.Icon != null)
                        icons[entry.IconKey.Trim()] = entry.Icon;
                }
            }

            map = icons;
        }

        public bool TryGetIcon(string iconKey, out Sprite icon)
        {
            icon = null;
            if (string.IsNullOrWhiteSpace(iconKey))
                return false;

            if (map == null)
                Initialize();

            return map.TryGetValue(iconKey.Trim(), out icon) && icon != null;
        }

        public bool ContainsKey(string key)
        {
            return TryGetIcon(key, out _);
        }

        public bool TryGetIcon(ErosionData data, out Sprite icon)
        {
            icon = null;
            if (data == null)
                return false;

            return TryGetIcon(data.IconKey, out icon) ||
                   TryGetIcon(data.DifficultyId, out icon) ||
                   TryGetIcon(data.GroupId, out icon) ||
                   TryGetIcon(data.CatalogId, out icon);
        }
    }

    [Serializable]
    public class ErosionIconEntry
    {
        [FormerlySerializedAs("GroupId")]
        [Tooltip("Matches an Erosion sheet IconKey, DifficultyId, GroupId, or CatalogId.")]
        public string IconKey;
        public Sprite Icon;
    }
}
