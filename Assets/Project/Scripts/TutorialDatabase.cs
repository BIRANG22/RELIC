using System;
using System.Collections.Generic;
using System.Linq;

namespace Relic.Gameplay.Data
{
    public static class TutorialPresentationRefreshPolicy
    {
        public static bool ShouldRefreshButtons(int lastStage, int currentStage)
        {
            return lastStage != currentStage;
        }

        public static bool ShouldRefreshTooltip(
            bool contentDirty,
            int lastScreenWidth,
            int lastScreenHeight,
            int currentScreenWidth,
            int currentScreenHeight)
        {
            return contentDirty ||
                   lastScreenWidth != currentScreenWidth ||
                   lastScreenHeight != currentScreenHeight;
        }
    }

    public sealed class TutorialData
    {
        public string TutorialId;
        public int Order;
        public string MapId;
        public string StartParty;
        public int InitialErosion;
        public string InitialHpPercent;
        public string Phase;
        public string SpeakerId;
        public string TextOutput;
        public string TextKey;
        public string TextKO;
        public string Advance;
        public string HighlightTarget;
        // Above / Below: location of the guide tooltip relative to the highlighted UI.
        public string TooltipPosition;
        // Fixed positioning anchor for the tooltip, independent of highlight.
        public string TooltipAnchor;
        public string CompleteTextKey;
        public string CompleteTextKO;
    }

    public sealed class TutorialDatabase
    {
        private readonly List<TutorialData> steps = new();
        public void Initialize(IEnumerable<TutorialData> source)
        {
            steps.Clear();
            if (source != null) steps.AddRange(source.Where(x => x != null && !string.IsNullOrWhiteSpace(x.TutorialId)));
            steps.Sort((a, b) => a.Order.CompareTo(b.Order));
        }
        public IReadOnlyList<TutorialData> GetForMap(string mapId)
        {
            if (string.IsNullOrWhiteSpace(mapId)) return Array.Empty<TutorialData>();
            return steps.Where(step => SameId(step.MapId, mapId)).ToArray();
        }

        public bool HasForMap(string mapId)
        {
            if (string.IsNullOrWhiteSpace(mapId)) return false;

            for (int i = 0; i < steps.Count; i++)
            {
                if (SameId(steps[i].MapId, mapId))
                    return true;
            }

            return false;
        }

        public string GetMapId(string tutorialId)
        {
            if (string.IsNullOrWhiteSpace(tutorialId))
                return string.Empty;

            return steps.FirstOrDefault(step => SameId(step.TutorialId, tutorialId) &&
                                                !string.IsNullOrWhiteSpace(step.MapId))?.MapId ?? string.Empty;
        }

        public string GetTutorialId(string mapId)
        {
            if (string.IsNullOrWhiteSpace(mapId))
                return string.Empty;

            return steps.FirstOrDefault(step => SameId(step.MapId, mapId))?.TutorialId ?? string.Empty;
        }

        private static bool SameId(string left, string right) =>
            string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

        public TutorialData GetFirstEntry()
        {
            return steps.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x.MapId) && !string.IsNullOrWhiteSpace(x.StartParty));
        }
    }
}
