using System.Collections.Generic;
using Relic.Gameplay.Data;
using TMPro;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class BattleLogPanelUI : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private Image buttonIcon;
    [SerializeField] private Sprite openIcon;
    [SerializeField] private Sprite closedIcon;
    [SerializeField] private GameObject panel;
    [SerializeField] private ScrollRect scroll;
    [SerializeField] private GameObject turnPrefab;
    [SerializeField] private GameObject logPrefab;
    [SerializeField, SoundId(SoundCategory.Sfx)] private string openSfxId = AudioIds.Sfx.BattleLogOpen;
    [SerializeField, SoundId(SoundCategory.Sfx)] private string closeSfxId = AudioIds.Sfx.BattleLogClose;

    private readonly List<BattleLogRowSaveData> history = new();
    private readonly List<System.Action> refreshRows = new();
    private readonly Dictionary<string, Dictionary<string, string>> translations = new();
    private string displayLocale;
    private static string CurrentLocale => LocalizationSettings.SelectedLocale?.Identifier.Code ?? "ko";

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged += RefreshLanguage;
        if (displayLocale != CurrentLocale) RefreshLanguage(LocalizationSettings.SelectedLocale);
    }

    private CanvasGroup scrollInput;
    private bool restoreRaycasts;

    internal bool CanScroll
    {
        get
        {
            if (!IsLogOpen) return false;
            foreach (var scope in GamepadNavigationScope.Active)
                if (scope != null && scope.BlocksBattleLogScroll && scope.isActiveAndEnabled)
                    return false;
            return true;
        }
    }

    private void Update()
    {
        if (!IsLogOpen || CanScroll)
        {
            RestoreScrollInput();
            return;
        }
        if (scrollInput == null)
        {
            if (!scroll.TryGetComponent(out scrollInput))
                scrollInput = scroll.gameObject.AddComponent<CanvasGroup>();
            restoreRaycasts = scrollInput.blocksRaycasts;
            scrollInput.blocksRaycasts = false;
            scroll.StopMovement();
        }
    }

    private void RestoreScrollInput()
    {
        if (scrollInput == null) return;
        scrollInput.blocksRaycasts = restoreRaycasts;
        scrollInput = null;
    }

    private void OnDisable()
    {
        RestoreScrollInput();
        LocalizationSettings.SelectedLocaleChanged -= RefreshLanguage;
    }

    private void RefreshLanguage(Locale locale)
    {
        displayLocale = locale?.Identifier.Code;
        translations.Clear();
        foreach (var refresh in refreshRows) refresh();
    }

    // Records can outlive the actors and the locale in which they were produced.
    // Match complete labels only, leaving TMP markup, amounts and hit counts intact.
    private static readonly Regex LogWords = new(@"<[^>]+>|[\p{L}\p{M}]+(?:[ '\-’]+[\p{L}\p{M}]+)*");
    private string Translate(string value, string source)
    {
        if (string.IsNullOrEmpty(value)) return "";
        var target = LocalizationSettings.SelectedLocale;
        if (target == null) return value;
        if (source == target.Identifier.Code)
        {
            if (source.StartsWith("ko") || !Regex.IsMatch(value, "[가-힣]")) return value;
            source = "ko";
        }
        if (!translations.TryGetValue(source, out var words))
        {
            words = new Dictionary<string, string>();
            var from = LocalizationSettings.AvailableLocales.GetLocale(new LocaleIdentifier(source));
            var db = LocalizationSettings.StringDatabase;
            var original = from == null ? null : db.GetTable(GameLocalization.TableName, from);
            var current = db.GetTable(GameLocalization.TableName, target);
            if (original == null || current == null) return value;
            foreach (var entry in original.Values)
            {
                string key = entry.Key;
                if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(entry.Value)) continue;
                if (!(key.StartsWith("data.") && key.EndsWith(".name")) &&
                    !key.StartsWith("battle.") && key != "common.move") continue;
                string translated = current.GetEntry(entry.KeyId)?.Value;
                if (!string.IsNullOrWhiteSpace(translated)) words[entry.Value] = translated;
            }
            translations[source] = words;
        }
        if (words.TryGetValue(value, out var full)) return full;
        return LogWords.Replace(value, m => m.Value[0] != '<' && words.TryGetValue(m.Value, out var word) ? word : m.Value);
    }

    internal void CaptureRewardLog(ResumeData resume)
    {
        if (resume == null || !HasCompletedBattle) return;
        resume.BattleLog = new List<BattleLogRowSaveData>(history);
        resume.BattleLogOpen = panel.activeSelf;
    }

    internal void RestoreRewardLog(ResumeData resume)
    {
        if (resume?.BattleLog == null || resume.BattleLog.Count == 0) return;
        ResetBattle();
        var sprites = new Dictionary<string, Sprite>();
        foreach (var sprite in Resources.FindObjectsOfTypeAll<Sprite>())
            if (sprite != null) sprites[sprite.name] = sprite;
        foreach (var row in resume.BattleLog)
        {
            if (row == null) continue;
            sprites.TryGetValue(row.Icon ?? "", out var icon);
            Append(row.Turn, row.Label, icon, row.IconColor, row.HasLineColor ? row.LineColor : null, null, row);
        }
        SetOpen(resume.BattleLogOpen);
        FinishBattle();
    }

    private bool initialized;
    private bool recording;
    internal bool HasCompletedBattle => initialized && !recording && endRow != null;
    private GameObject endRow;

    internal void FinishBattle()
    {
        if (!recording) return;
        endRow = Instantiate(turnPrefab, scroll.content, false);
        var text = endRow.transform.Find("Text")?.GetComponent<TMP_Text>();
        if (text != null)
        {
            LocalizedTMPText.ProtectDynamicOwnership(text);
            LocaleTMPFontGuard.SetText(text, "End");
        }
        endRow.SetActive(true);
        recording = false;
        scrollToLatest = panel.activeSelf;
    }
    private bool scrollToLatest;
    private readonly HashSet<List<TMP_Text>> pendingAlignment = new();

    private void Awake() => Initialize();

    private void Initialize()
    {
        if (initialized) return;
        initialized = true;
        SetOpen(false);
        // Designer preview rows must never appear in the history.
        foreach (Transform child in scroll.content)
            child.gameObject.SetActive(false);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left)
            ToggleLog();
    }

    internal bool IsLogOpen => panel != null && panel.activeInHierarchy;

    internal void ScrollWithStick(float axis, float deadzone)
    {
        float speed = Mathf.InverseLerp(deadzone, 1f, Mathf.Abs(axis));
        if (speed <= 0f || !IsLogOpen) return;

        float range = scroll.content.rect.height - scroll.viewport.rect.height;
        if (range <= 0f) return;

        scrollToLatest = false;
        scroll.StopMovement();
        const float unitsPerSecond = 480f;
        float delta = Mathf.Sign(axis) * speed * unitsPerSecond * Time.unscaledDeltaTime;
        scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + delta / range);
    }

    internal void ToggleLog()
    {
        Initialize();
        SetOpen(!panel.activeSelf);
        AudioManager.Instance?.PlaySfx(panel.activeSelf ? openSfxId : closeSfxId);
    }

    private void SetOpen(bool open)
    {
        panel.SetActive(open);
        buttonIcon.sprite = open ? openIcon : closedIcon;
        scrollToLatest = open;
    }

    public void ResetBattle()
    {
        Initialize();
        scrollToLatest = panel.activeSelf;
        history.Clear();
        refreshRows.Clear();
        recording = true;
        endRow = null;
        pendingAlignment.Clear();
        scroll.StopMovement();
        scroll.content.anchoredPosition = Vector2.zero;
        foreach (Transform row in scroll.content)
        {
            row.gameObject.SetActive(false);
            Destroy(row.gameObject);
        }
    }

    internal void Append(int turnNumber, string label, Sprite icon, Color iconColor, Color? lineColor, BattleLogDetail detail, BattleLogRowSaveData saved = null)
    {
        if (!recording) return;
        if (panel.activeInHierarchy && (scroll.content.rect.height <= scroll.viewport.rect.height ||
            scroll.verticalNormalizedPosition <= 0.001f))
            scrollToLatest = true;

        var record = saved ?? new BattleLogRowSaveData
        {
            Turn = turnNumber, Label = label, Locale = CurrentLocale,
            Icon = icon != null ? icon.name : "", IconColor = iconColor,
            HasLineColor = lineColor.HasValue, LineColor = lineColor.GetValueOrDefault()
        };
        history.Add(record);
        bool heading = turnNumber > 0;
        GameObject row = Instantiate(heading ? turnPrefab : logPrefab, scroll.content, false);
        TMP_Text text = heading ? row.GetComponentInChildren<TMP_Text>(true)
            : row.transform.Find("Name")?.GetComponent<TMP_Text>();
        if (text != null)
        {
            LocalizedTMPText.ProtectDynamicOwnership(text);
            if (!heading)
            {
                text.textWrappingMode = TextWrappingModes.NoWrap;
                text.overflowMode = TextOverflowModes.Ellipsis;
                text.enableAutoSizing = true;
                text.fontSizeMax = 20;
                text.fontSizeMin = 10;
            }
            void SetLabel() => LocaleTMPFontGuard.SetText(text, heading ? turnNumber.ToString("00") :
                Translate(label, record.Locale ?? "ko"));
            SetLabel();
            if (!heading) refreshRows.Add(SetLabel);
        }
        if (!heading)
        {
            var body = row.transform.Find("Detail")?.GetComponent<TMP_Text>();
            if (body != null)
            {
                PrepareDetail(body);
                var views = new List<TMP_Text> { body };
                void Render(string[] values)
                {
                    if (!body) return;
                    if (panel.activeInHierarchy && (scroll.content.rect.height <= scroll.viewport.rect.height ||
                        scroll.verticalNormalizedPosition <= 0.001f))
                        scrollToLatest = true;

                    // Late hits stay beside their own action, even if other actions have appeared.
                    while (views.Count < values.Length)
                    {
                        var next = Instantiate(logPrefab, scroll.content, false);
                        next.transform.SetSiblingIndex(row.transform.GetSiblingIndex() + views.Count);
                        next.transform.Find("Line")?.gameObject.SetActive(false);
                        next.transform.Find("Icon")?.gameObject.SetActive(false);
                        next.transform.Find("Name")?.gameObject.SetActive(false);
                        var nextBody = next.transform.Find("Detail").GetComponent<TMP_Text>();
                        PrepareDetail(nextBody);
                        views.Add(nextBody);
                        next.SetActive(true);
                    }
                    // Identical party-wide results can collapse into a single row.
                    while (views.Count > values.Length)
                    {
                        var last = views[views.Count - 1].transform.parent.gameObject;
                        views.RemoveAt(views.Count - 1);
                        last.SetActive(false);
                        Destroy(last);
                    }
                    for (int i = 0; i < values.Length; i++)
                    {
                        string localized = Translate(values[i], record.Locale ?? "ko");
                        if (views[i].text != localized) LocaleTMPFontGuard.SetText(views[i], localized);
                    }
                    if (views.Count > 1) pendingAlignment.Add(views);
                }
                void RefreshDetail()
                {
                    if (record.Details is { Length: > 0 }) Render(record.Details);
                    else body.text = string.Empty;
                }
                refreshRows.Add(RefreshDetail);
                if (detail != null) detail.Bind(values => { record.Details = values; RefreshDetail(); });
                else RefreshDetail();
            }
            Image image = row.transform.Find("Icon")?.GetComponent<Image>();
            if (image != null)
            {
                image.sprite = icon;
                image.enabled = icon != null;
                image.color = iconColor;
            }
            if (lineColor.HasValue && row.transform.Find("Line")?.GetComponent<Image>() is Image line)
                line.color = lineColor.Value;
        }
        row.SetActive(true);
    }

    private static void PrepareDetail(TMP_Text body)
    {
        LocalizedTMPText.ProtectDynamicOwnership(body);
        body.textWrappingMode = TextWrappingModes.NoWrap;
        body.overflowMode = TextOverflowModes.Ellipsis;
        body.enableAutoSizing = true;
        body.fontSizeMax = 15;
        body.fontSizeMin = 9;
    }

    private static void AlignTargets(List<TMP_Text> views)
    {
        if (views.Count < 2 || !views[0]) return;
        TMP_Text first = views[0];
        first.ForceMeshUpdate();
        var info = first.textInfo;
        float indent = 0f;
        for (int i = 0; i < info.characterCount; i++)
        {
            if (info.characterInfo[i].character != '→') continue;
            int start = i + 1;
            while (start < info.characterCount && char.IsWhiteSpace(info.characterInfo[start].character)) start++;
            if (start < info.characterCount)
                indent = info.characterInfo[start].origin - info.characterInfo[0].origin;
            break;
        }
        for (int i = 1; i < views.Count; i++)
        {
            var margin = views[i].margin;
            margin.x = first.margin.x + indent;
            views[i].margin = margin;
        }
    }

    private void LateUpdate()
    {
        if (!panel.activeInHierarchy) return;
        foreach (var views in pendingAlignment) AlignTargets(views);
        pendingAlignment.Clear();
        if (!scrollToLatest) return;
        scrollToLatest = false;
        LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
        scroll.StopMovement();
        scroll.verticalNormalizedPosition = 0f;
    }
}

// Results can arrive before or after the notification queue creates the row.
internal sealed class BattleLogDetail
{
    internal Relic.Gameplay.Data.MonsterRuntimeData ResistanceSource;
    private readonly string actor;
    private readonly string ownerId;
    private sealed class TargetResult
    {
        internal readonly string id;
        internal readonly string target;
        internal readonly List<(string text, bool damage, int hits)> parts = new();
        internal bool HasDamage { get; private set; }
        internal string Value { get; private set; }

        internal TargetResult(string id, string target)
        {
            this.id = id;
            this.target = target;
        }

        internal void Add(string text, bool damage, int hits)
        {
            HasDamage |= damage;
            int index = damage ? parts.FindIndex(p => p.damage && p.text == text) : -1;
            if (index < 0) parts.Add((text, damage, hits));
            else parts[index] = (text, true, parts[index].hits + hits);
            Value = string.Join(", ", parts.ConvertAll(p => p.hits > 1
                ? p.text + $"<color=#FFC978>x{p.hits}</color>" : p.text));
        }
    }

    private readonly List<TargetResult> rows = new();
    private System.Action<string[]> render;
    private bool missed;
    private int groupSize;
    private string groupLabel;

    internal BattleLogDetail(string name = "", string id = null)
    {
        actor = name ?? "";
        ownerId = id;
    }

    internal static string Character(string id)
    {
        if (string.IsNullOrEmpty(id)) return "";
        var db = DataManager.Instance?.CharacterDatabase;
        return db != null && db.TryGet(id, out var master) && master != null
            ? GameDataLocalization.CharacterName(master) : id;
    }

    internal static string Unit(string id, bool enemy)
    {
        if (!enemy) return Character(id);
        foreach (var unit in Object.FindObjectsByType<Relic.Gameplay.Monster.MonsterUnit>(FindObjectsSortMode.None))
            if (unit.RuntimeData?.RuntimeId == id) return unit.RuntimeData.GetDisplayName();
        return id;
    }

    internal static string Effect(string id, int amount)
    {
        var db = DataManager.Instance?.EffectDatabase;
        if (id == BattleEquipmentEffectService.StartHalfKarma)
        {
            float shown = amount / (float)KarmaFixedPoint.UnitsPerDisplayValue;
            return GameLocalization.Get("battle.log.karma", "카르마") + $" <color=#FFC978>{shown:0.##}</color>";
        }
        string name = id;
        if (id == "피해") name = GameLocalization.Get("battle.log.damage", "피해");
        else if (id == "회복") name = GameLocalization.Get("battle.log.heal", "회복");
        else if (db != null && db.TryGet(id, out var data) && data != null)
            name = SkillDescriptionFormatter.ColorEffectName(GameDataLocalization.EffectName(data), data.EffectType);
        else if (id == "ManaRecovery") name = GameLocalization.Get("battle.effect_info.mana_recovery", "마나 회복");
        else if (id == "DamageBonus") name = GameLocalization.Get("battle.log.bonus_damage", "추가 피해");
        else if (id.StartsWith("E_")) name = "";
        return (name + " <color=#FFC978>" + amount + "</color>").TrimStart();
    }

    internal void Bind(System.Action<string[]> update)
    {
        render = update;
        Refresh();
    }

    internal void Merge(BattleLogDetail other)
    {
        groupSize = other.groupSize;
        groupLabel = other.groupLabel;
        foreach (var row in other.rows)
            foreach (var part in row.parts)
                Add(row.id, row.target, part.text, part.damage, part.hits);
    }

    internal void Group(int count, bool enemy)
    {
        groupSize = count;
        groupLabel = enemy ? GameLocalization.Get("battle.log.all_enemies", "모든 적") : GameLocalization.Get("battle.log.all_allies", "모든 아군");
    }

    internal void Add(string id, string target, string value, bool damage = false, int hits = 1)
    {
        var row = rows.Find(r => r.id == id);
        if (row == null)
        {
            row = new TargetResult(id, target);
            rows.Add(row);
        }
        row.Add(value, damage, hits);
        Refresh();
    }

    internal void FinishAttack()
    {
        if (rows.Count != 0) return;
        missed = true;
        Refresh();
    }

    private void Refresh()
    {
        if (render == null) return;
        bool group = groupSize > 0 && rows.Count == groupSize &&
            rows.TrueForAll(r => !r.HasDamage && r.Value == rows[0].Value);
        int count = group ? 1 : rows.Count;
        var values = new string[System.Math.Max(1, count)];
        if (count == 0)
            values[0] = missed ? actor + " · " + GameLocalization.Get("battle.log.no_target", "대상 없음") : actor;
        for (int i = 0; i < count; i++)
        {
            var row = rows[i];
            string subject = i == 0 ? actor : "";
            string target = group ? groupLabel : row.id == ownerId ? "" : row.target;
            if (!string.IsNullOrEmpty(target))
                subject = subject.Length == 0 ? target : subject + " <color=#777777>→</color> " + target;
            values[i] = subject.Length == 0 ? row.Value : subject + " · " + row.Value;
        }
        try { render(values); }
        catch (System.Exception ex) { Debug.LogException(ex); }
    }
}

// Compare committed values so healing caps, revival and partial party effects use actual gains.
internal sealed class ConsumableLog
{
    private readonly CompoundData item;
    private readonly int erosion;
    private readonly Dictionary<(string id, string effect), int> before = new();
    private readonly int living;

    private ConsumableLog(DataManager data, CompoundData item)
    {
        this.item = item;
        erosion = data.BattleRuntimeStore.Get()?.ErosionValue ?? 0;
        foreach (var member in BattleConsumableService.GetPartyMembers(data.PartyRuntimeStore, data.CharacterRuntimeStore))
        {
            if (!member.IsDead) living++;
            foreach (var effect in item.EffectEntries)
                before[(member.CharacterId, effect.EffectId)] = Read(member, effect.EffectId);
        }
    }

    private static int Read(CharacterRuntimeData member, string id)
    {
        switch (id)
        {
            case "E_Cure":
            case "E_Revive": return member.CurrentHP;
            case "E_Armor": return member.CurrentShield;
            case "E_Mana": return member.CurrentCost;
            case "E_Karma": return UniqueResourceRuntimeUtility.GetDisplayCurrent(member);
            case "E_RemoveFirstDebuff":
                int count = 0;
                if (member.StatusEffects != null)
                    foreach (var status in member.StatusEffects)
                        if (status != null && !status.IsPassive &&
                            DataManager.Instance.EffectDatabase?.Get(status.EffectId)?.EffectType == EffectType.Harmful)
                            count--;
                return count;
            default: return BattleEquipmentEffectService.RelicStatusStack(member.StatusEffects, id);
        }
    }

    internal static ConsumableLog Capture(string id)
    {
        try
        {
            var data = DataManager.Instance;
            if (data?.CompoundDatabase != null && data.CompoundDatabase.TryGet(id, out var item) &&
                item?.EffectEntries != null) return new ConsumableLog(data, item);
        }
        catch (System.Exception ex) { Debug.LogException(ex); }
        return null;
    }

    internal void Commit()
    {
        try
        {
            var data = DataManager.Instance;
            var party = BattleConsumableService.GetPartyMembers(data.PartyRuntimeStore, data.CharacterRuntimeStore);
            var detail = new BattleLogDetail();
            bool changed = false;
            bool group = true;
            foreach (var effect in item.EffectEntries)
            {
                string id = effect.EffectId;
                if (id == "E_ReduceErosion")
                {
                    group = false;
                    int decrease = erosion - data.BattleRuntimeStore.Get().ErosionValue;
                    if (decrease > 0)
                    {
                        detail.Add(null, "", BattleLogDetail.Effect(id, decrease));
                        changed = true;
                    }
                    continue;
                }
                if (id == "E_Revive") group = false;
                foreach (var member in party)
                {
                    if (!before.TryGetValue((member.CharacterId, id), out int old)) continue;
                    int gain = Read(member, id) - old;
                    // Living cure targets still receive a result when already at full HP.
                    if (id == "E_Cure")
                    {
                        if (old <= 0) continue;
                        gain = Mathf.Max(0, gain);
                    }
                    else if (gain <= 0) continue;
                    detail.Add(member.CharacterId, BattleLogDetail.Character(member.CharacterId), BattleLogDetail.Effect(id, gain));
                    changed = true;
                }
            }
            if (changed && group) detail.Group(living, false);
            if (!changed) detail.Add(null, "", GameLocalization.Get("battle.log.used", "사용"));
            BattleEffectInfoFeed.LogConsumable(item, detail);
        }
        catch (System.Exception ex) { Debug.LogException(ex); }
    }

    internal static List<ConsumableLog> CaptureRemote(BattleRuntimeData previous, BattleRuntimeData incoming)
    {
        var old = previous?.ConsumableSlots;
        var next = incoming?.ConsumableSlots;
        if (old == null || next == null) return null;
        List<ConsumableLog> changes = null;
        for (int i = 0; i < old.Count && i < next.Count; i++)
        {
            if (old[i] == null || old[i].IsUsed || next[i]?.IsUsed != true ||
                old[i].ItemId != next[i].ItemId || string.IsNullOrEmpty(next[i].ItemId)) continue;
            var log = Capture(next[i].ItemId);
            if (log != null) (changes ??= new()).Add(log);
        }
        return changes;
    }
}
