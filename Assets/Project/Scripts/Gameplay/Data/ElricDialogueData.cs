using System;
using System.Collections.Generic;
using UnityEngine;

namespace Relic.Gameplay.Data
{
    public sealed class ElricDialogueData
    {
        public string DialogueId;
        public string Phase;
        public int Order;
        public string TextKO;
        public bool GrantFragments;

        public static IReadOnlyList<ElricDialogueData> Load(Dictionary<string, List<Dictionary<string, string>>> workbook)
        {
            var lines = new List<ElricDialogueData>();
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var slots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var row in DataRowMapper.MapList<ElricDialogueData>(ExcelSheetSelector.GetSheet(workbook, "ElricDialogue")))
            {
                if (string.IsNullOrWhiteSpace(row.DialogueId) || string.IsNullOrWhiteSpace(row.TextKO) ||
                    string.IsNullOrWhiteSpace(row.Phase) || row.Order < 1 ||
                    !ids.Add(row.DialogueId) || !slots.Add($"{row.Phase}:{row.Order}"))
                {
                    Debug.LogWarning($"[ElricDialogue] Invalid or duplicate row {row.DialogueId} ({row.Phase}, {row.Order})");
                    continue;
                }
                lines.Add(row);
            }
            lines.Sort((a, b) => a.Order.CompareTo(b.Order));
            return lines;
        }
    }
}
