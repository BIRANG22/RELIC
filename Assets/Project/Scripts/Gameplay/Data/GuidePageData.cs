using System;
using System.Collections.Generic;
using UnityEngine;

namespace Relic.Gameplay.Data
{
    public sealed class GuidePageData
    {
        public string GuideId;
        public string Tab;
        public int Page;
        public string Title;
        public string Detail1;
        public string Detail2;
        public string Detail3;

        // Keep existing translations and image slots tied to the tab and page number.
        public static string Key(string tab, int page, string field) =>
            $"ui.guide.{tab.Trim().ToLowerInvariant()}.{page:00}.{field}";

        public static IReadOnlyList<GuidePageData> Load(Dictionary<string, List<Dictionary<string, string>>> workbook)
        {
            var pages = new List<GuidePageData>();
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var slots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var page in DataRowMapper.MapList<GuidePageData>(ExcelSheetSelector.GetSheet(workbook, "Guide")))
            {
                if (string.IsNullOrWhiteSpace(page.GuideId) || string.IsNullOrWhiteSpace(page.Tab) ||
                    page.Page < 1 || page.Page > 4 || string.IsNullOrWhiteSpace(page.Title) ||
                    !ids.Add(page.GuideId) || !slots.Add(Key(page.Tab, page.Page, "title")))
                {
                    Debug.LogWarning($"[Guide] Invalid or duplicate page {page.GuideId} ({page.Tab}, {page.Page})");
                    continue;
                }
                pages.Add(page);
            }
            pages.Sort((a, b) => a.Page.CompareTo(b.Page));
            return pages;
        }
    }
}
