using System;
using System.Collections;
using System.Collections.Generic;
using Relic.Gameplay.Data;
using UnityEngine;
using UnityEngine.UI;

public class RestRoomShopPanel : MonoBehaviour
{
    public event Action Closed;

    // Counts completed purchases during this shop visit.
    public int PurchasesThisVisit { get; private set; }

    [Header("Purchase Confirmation")]

    [Header("UI")]
    [SerializeField] private GameObject panelRoot;
    [SerializeField] private Transform contentRoot;
    [SerializeField] private GoodsIconItem goodsPrefab;

    // Runtime instances are created under Content when stock is bound.
    private readonly List<GoodsIconItem> goodsSlots = new();
    private readonly List<StatusEffectRuntimeData> gamepadEffects = new();
    private GoodsIconItem focusedGoods;
    private UnitStatusEffectTooltipUI gamepadEffectTooltip;
    private RectTransform shownGamepadEffectAnchor;
    private Matrix4x4 shownGamepadEffectAnchorMatrix;
    private Rect shownGamepadEffectAnchorRect;
    private const float GamepadEffectSpacing = 8f;

    internal bool ShowingGamepadEffects { get; private set; } = true;

    internal void CollectGamepadTargets(List<GameObject> targets)
    {
        foreach (GoodsIconItem item in goodsSlots)
        {
            Button button = item != null ? item.GamepadButton : null;
            if (button != null && GamepadNavigationScope.IsUsable(button.gameObject))
                targets.Add(button.gameObject);
        }
    }

    internal void SetGamepadFocus(GameObject selected)
    {
        GoodsIconItem next = selected != null ? selected.GetComponentInParent<GoodsIconItem>() : null;
        if (next == focusedGoods)
            return;

        if (focusedGoods != null)
            focusedGoods.SetGamepadFocus(false);

        focusedGoods = next;
        if (focusedGoods != null)
            focusedGoods.SetGamepadFocus(true);

        RefreshGamepadEffects();
    }

    internal void ToggleGamepadEffects()
    {
        ShowingGamepadEffects = !ShowingGamepadEffects;
        RefreshGamepadEffects();
    }

    internal void ResetGamepadFocus()
    {
        SetGamepadFocus(null);
    }

    private void RefreshGamepadEffects()
    {
        shownGamepadEffectAnchor = null;
        gamepadEffectTooltip?.HideSkillEffectList(this);
        RectTransform anchor = focusedGoods != null ? focusedGoods.GamepadEffectAnchor : null;
        if (!ShowingGamepadEffects || anchor == null)
            return;

        gamepadEffects.Clear();
        focusedGoods.CollectGamepadEffects(gamepadEffects);
        if (gamepadEffects.Count == 0)
            return;

        gamepadEffectTooltip ??= UnitStatusEffectTooltipUI.GetOrCreate();
        if (gamepadEffectTooltip == null)
            return;

        gamepadEffectTooltip.ShowSkillEffectList(this, gamepadEffects, anchor, null,
            Vector2.zero, GamepadEffectSpacing, placement: SkillEffectTooltipPlacement.AboveCenter);
        shownGamepadEffectAnchor = anchor;
        shownGamepadEffectAnchorMatrix = anchor.localToWorldMatrix;
        shownGamepadEffectAnchorRect = anchor.rect;
    }

    [Header("Shop Effect Text Cursor Tooltip")]
    [Tooltip("Screen-pixel distance from the mouse cursor to the left edge of the linked effect tooltip.")]
    [SerializeField, Min(0f)] private float shopEffectCursorRightGap = 12f;
    [Tooltip("Screen-pixel vertical offset of the linked effect tooltip from the cursor.")]
    [SerializeField] private float shopEffectCursorTopOffset = 8f;

    public float ShopEffectCursorRightGap => shopEffectCursorRightGap;
    public float ShopEffectCursorTopOffset => shopEffectCursorTopOffset;

    [Header("Skill Resource Icons")]
    [SerializeField] private Sprite costResourceIcon;
    [SerializeField] private Sprite hpResourceIcon;
    [SerializeField] private Sprite uniqueResourceIcon;
    [SerializeField] private Sprite moveResourceIcon;

    [Header("Open Close")]
    [SerializeField] private CanvasGroup panelCanvasGroup;
    [SerializeField, Min(0.01f)] private float openCloseFadeDuration = 0.25f;
    [SerializeField] private bool deactivateOnClose;

    [Header("Stock Rarity Weight")]
    [SerializeField] private float commonRarityWeight = RestRoomShopService.DefaultCommonWeight;
    [SerializeField] private float rareRarityWeight = RestRoomShopService.DefaultRareWeight;
    [SerializeField] private float epicRarityWeight = RestRoomShopService.DefaultEpicWeight;
    [SerializeField] private float uniqueRarityWeight = RestRoomShopService.DefaultUniqueWeight;

    private readonly List<RestRoomShopGoods> currentStock = new();
    private Coroutine panelFadeRoutine;

    private void Awake()
    {
        EnsureBindings();
    }

    [SerializeField] private GameObject tradeEndAction;

    private void OnEnable()
    {
        EnsureBindings();
        StopPanelFade();
        SetPanelCanvasState(0f, false);
        ClearGoodsSlots();
    }

    private void Update()
    {
        if (panelRoot != null && panelRoot.activeInHierarchy && currentStock.Count > 0)
            RefreshRemainingPrices();
    }

    private void LateUpdate()
    {
        RectTransform anchor = shownGamepadEffectAnchor;
        if (anchor == null || gamepadEffectTooltip == null)
            return;

        Matrix4x4 matrix = anchor.localToWorldMatrix;
        Rect rect = anchor.rect;
        if (matrix == shownGamepadEffectAnchorMatrix && rect == shownGamepadEffectAnchorRect)
            return;

        shownGamepadEffectAnchorMatrix = matrix;
        shownGamepadEffectAnchorRect = rect;
        gamepadEffectTooltip.UpdateSkillEffectListPosition(this, anchor, null, Vector2.zero,
            GamepadEffectSpacing, SkillEffectTooltipPlacement.AboveCenter);
    }

    private void RefreshRemainingPrices()
    {
        for (int i = 0; i < currentStock.Count; i++)
        {
            RestRoomShopGoods goods = currentStock[i];
            if (goods == null)
                continue;

            int basePrice;
            if (goods.Kind == RestRoomShopGoodsKind.Relic && goods.Relic != null)
                basePrice = goods.Relic.RedDustiumCost;
            else if (goods.Kind == RestRoomShopGoodsKind.Skill && goods.Skill != null)
                basePrice = goods.Skill.RedDustiumCost;
            else
                continue;

            int updatedPrice = BattleEquipmentEffectService.ModifyShopPrice(basePrice);
            if (goods.Price == updatedPrice)
                continue;

            goods.SetPrice(updatedPrice);
            if (i < goodsSlots.Count && goodsSlots[i] != null)
                goodsSlots[i].RefreshPrice();
        }
    }

    private void OnDisable()
    {
        if (tradeEndAction != null) tradeEndAction.SetActive(false);
        ResetGamepadFocus();
        StopPanelFade();
        ClearGoodsSlots();
    }

    public void Open()
    {
        ShowingGamepadEffects = true;
        PurchasesThisVisit = 0;
        EnsureBindings();
        SetPanelRootActive(true);
        Refresh();

        StopPanelFade();
        SetPanelCanvasState(0f, false);
        panelFadeRoutine = StartCoroutine(FadePanel(1f, true, false));
    }

    public void Close()
    {
        ResetGamepadFocus();
        EnsureBindings();
        StopPanelFade();
        SetPanelCanvasInteraction(false);
        panelFadeRoutine = StartCoroutine(FadePanel(0f, false, true));
    }

    public void Refresh()
    {
        EnsureBindings();
        ClearGoodsSlots();

        if (DataManager.Instance == null ||
            DataManager.Instance.RelicDatabase == null)
        {
            return;
        }

        List<RestRoomShopGoods> stock = RestRoomShopService.CreateStock(
            null,
            DataManager.Instance.RelicDatabase.GetAll(),
            GetUnavailableSkillIds(),
            GetUnavailableRelicIds(),
            SkillOwnershipPolicy.GetPartyCharacterIds(DataManager.Instance.PartyRuntimeStore),
            new BattleSkillRewardRandom(DataManager.Instance.MapRuntimeStore?.Get()?.GetRoomRandom()?.Shop),
            commonRarityWeight,
            rareRarityWeight,
            epicRarityWeight,
            uniqueRarityWeight);

        currentStock.Clear();
        currentStock.AddRange(stock);
        BindStock(currentStock);
        RefreshRemainingPrices();
    }

    public List<ResumeShopGoodsSaveData> CaptureResumeStock()
    {
        var saved = new List<ResumeShopGoodsSaveData>();
        for (int i = 0; i < currentStock.Count; i++)
        {
            RestRoomShopGoods goods = currentStock[i];
            if (goods != null)
                saved.Add(new ResumeShopGoodsSaveData { Kind = goods.Kind, Id = goods.Id, Price = goods.Price });
        }
        return saved;
    }

    public void OpenSavedStock(IReadOnlyList<ResumeShopGoodsSaveData> savedStock)
    {
        ShowingGamepadEffects = true;
        PurchasesThisVisit = 0;
        EnsureBindings();
        currentStock.Clear();
        if (savedStock != null)
        {
            for (int i = 0; i < savedStock.Count; i++)
            {
                ResumeShopGoodsSaveData saved = savedStock[i];
                if (saved == null || string.IsNullOrWhiteSpace(saved.Id)) continue;
                // 이전 저장 데이터에 기억 상품이 남아 있더라도 복원하지 않습니다.
                if (saved.Kind == RestRoomShopGoodsKind.Relic && DataManager.Instance.RelicDatabase.TryGet(saved.Id, out RelicData relic))
                    currentStock.Add(new RestRoomShopGoods(saved.Kind, saved.Id, GameDataLocalization.RelicName(relic), GameDataLocalization.RelicEffectDescription(relic), saved.Price, relic: relic));
            }
        }
        SetPanelRootActive(true);
        ClearGoodsSlots();
        BindStock(currentStock);
        RefreshRemainingPrices();
        StopPanelFade();
        SetPanelCanvasState(1f, true);
    }

    private void BindStock(IReadOnlyList<RestRoomShopGoods> stock)
    {
        if (!CreateGoodsSlots())
            return;

        int bindCount = Mathf.Min(stock?.Count ?? 0, goodsSlots.Count);
        for (int i = 0; i < bindCount; i++)
            BindGoodsSlot(goodsSlots[i], stock[i]);

        // Keep exactly four instances; empty offers remain hidden.
        for (int i = bindCount; i < goodsSlots.Count; i++)
            goodsSlots[i].gameObject.SetActive(false);
    }

    private bool CreateGoodsSlots()
    {
        if (goodsSlots.Count == RestRoomShopService.DefaultTotalGoodsCount)
            return true;

        if (goodsPrefab == null || contentRoot == null)
        {
            Debug.LogError("[RestRoomShopPanel] Assign Goods Prefab and Content Root in the Inspector.", this);
            return false;
        }

        ClearGoodsSlots();
        for (int i = 0; i < RestRoomShopService.DefaultTotalGoodsCount; i++)
        {
            GoodsIconItem item = Instantiate(goodsPrefab, contentRoot, false);
            item.name = $"Goods{i + 1:00}";
            item.gameObject.SetActive(false);
            goodsSlots.Add(item);
        }

        return true;
    }

    private void BindGoodsSlot(GoodsIconItem item, RestRoomShopGoods goods)
    {
        if (item == null || goods == null)
            return;

        goods.Icon = ResolveIcon(goods);
        item.ConfigureResourceIcons(costResourceIcon, hpResourceIcon, uniqueResourceIcon, moveResourceIcon);
        item.Initialize(goods, OnGoodsClicked);
    }

    private void OnGoodsClicked(GoodsIconItem item, RestRoomShopGoods goods)
    {
        if (item == null || goods == null)
            return;

        if (SteamBattleStateSynchronizer.TryBlockSharedBattleStateEdit())
            return;

        if (DataManager.Instance == null || DataManager.Instance.BattleRuntimeStore == null)
            return;

        RefreshRemainingPrices();
        BattleRuntimeData runtime = DataManager.Instance.BattleRuntimeStore.GetOrCreate();
        if (runtime.Remnant < goods.Price)
        {
            ShowWarning(GameLocalization.Get(LocalizationKeys.Warning.InsufficientCurrency));
            return;
        }

        if (!CanPurchase(runtime, goods))
            return;

        if (UIManager.Instance == null)
        {
            Debug.LogWarning("[RestRoomShopPanel] CHECK 프리팹을 표시할 UIManager를 찾을 수 없습니다.", this);
            return;
        }

        if (UIManager.Instance.IsConfirmDialogOpen)
            return;

        UIManager.Instance.ShowConfirmDialog(
            GameLocalization.Get(LocalizationKeys.Dialog.PurchaseConfirm),
            () =>
            {
                UIManager.Instance?.HideConfirmDialog();
                ConfirmGoodsPurchase(item, goods);
            },
            () => UIManager.Instance?.HideConfirmDialog());
    }

    private void ConfirmGoodsPurchase(GoodsIconItem item, RestRoomShopGoods goods)
    {
        if (item == null || goods == null)
            return;

        if (SteamBattleStateSynchronizer.TryBlockSharedBattleStateEdit())
            return;

        if (DataManager.Instance == null || DataManager.Instance.BattleRuntimeStore == null)
            return;

        RefreshRemainingPrices();
        BattleRuntimeData runtime = DataManager.Instance.BattleRuntimeStore.GetOrCreate();

        // 확인창이 열린 사이에 재화/보유 상태가 바뀔 수 있으므로 구매 직전에 다시 검사합니다.
        if (runtime.Remnant < goods.Price)
        {
            ShowWarning(GameLocalization.Get(LocalizationKeys.Warning.InsufficientCurrency));
            return;
        }

        if (!CanPurchase(runtime, goods))
            return;

        if (!TryOpenEquipPanel(goods))
        {
            ShowWarning(GameLocalization.Get(LocalizationKeys.Warning.EquipPanelUnavailable));
            return;
        }

        runtime.Remnant -= goods.Price;
        DataManager.Instance.BattleRuntimeStore.Set(runtime);
        BattleGoldHudUI.RefreshAll();
        item.MarkPurchased();
        PurchasesThisVisit++;
    }

    private static bool TryOpenShopSkill(string skillId)
    {
        var reward = new BattleRewardData
        {
            Type = BattleRewardType.Skill,
            RewardId = skillId.Trim(),
            SourceKey = $"Shop|Skill|{skillId}"
        };
        SkillRewardRoller.PrepareRoomOffers(reward,
            DataManager.Instance?.MapRuntimeStore?.Get()?.GetRoomRandom()?.ShopCards);
        return BattleRewardSkillPanelUI.TryOpenSkillReward(reward);
    }

    private bool TryOpenEquipPanel(RestRoomShopGoods goods)
    {
        if (goods == null || string.IsNullOrWhiteSpace(goods.Id))
            return false;

        return goods.Kind switch
        {
            RestRoomShopGoodsKind.Skill => TryOpenShopSkill(goods.Id),
            RestRoomShopGoodsKind.Relic => BattleRewardRelicPanelUI.TryOpenRelicReward(goods.Id),
            _ => false
        };
    }

    private bool CanPurchase(BattleRuntimeData runtime, RestRoomShopGoods goods)
    {
        if (goods.Kind == RestRoomShopGoodsKind.Relic && HasRelicAnywhere(goods.Id))
        {
            ShowWarning(GameLocalization.Get(LocalizationKeys.Warning.RelicAlreadyOwned));
            return false;
        }

        if (goods.Kind == RestRoomShopGoodsKind.Skill && HasSkillAnywhere(runtime, goods.Id))
        {
            ShowWarning(GameLocalization.Get(LocalizationKeys.Warning.SkillAlreadyOwned));
            return false;
        }

        return true;
    }

    private Sprite ResolveIcon(RestRoomShopGoods goods)
    {
        if (goods == null || DataManager.Instance == null)
            return null;

        if (goods.Kind == RestRoomShopGoodsKind.Skill)
        {
            if (goods.Skill?.Icon != null)
                return goods.Skill.Icon;

            if (DataManager.Instance.SkillIconDatabase != null &&
                DataManager.Instance.SkillIconDatabase.TryGetIcon(goods.Id, out Sprite skillIcon))
            {
                return skillIcon;
            }
        }

        if (goods.Kind == RestRoomShopGoodsKind.Relic &&
            DataManager.Instance.RelicIconDatabase != null &&
            DataManager.Instance.RelicIconDatabase.TryGetIcon(goods.Id, out Sprite relicIcon))
        {
            return relicIcon;
        }

        return null;
    }

    private HashSet<string> GetUnavailableSkillIds()
    {
        HashSet<string> ids = new(StringComparer.OrdinalIgnoreCase);

        if (DataManager.Instance == null)
            return ids;

        BattleRuntimeData runtime = DataManager.Instance.BattleRuntimeStore?.GetOrCreate();

        if (runtime?.SkillInventoryIds != null)
        {
            for (int i = 0; i < runtime.SkillInventoryIds.Count; i++)
                AddSkillAndPairedVariant(ids, runtime.SkillInventoryIds[i]);
        }

        IReadOnlyDictionary<string, CharacterRuntimeData> characters =
            DataManager.Instance.CharacterRuntimeStore?.GetAll();

        if (characters == null)
            return ids;

        foreach (KeyValuePair<string, CharacterRuntimeData> pair in characters)
        {
            CharacterRuntimeData character = pair.Value;

            if (character?.EquippedSkillIds == null)
                continue;

            for (int i = 0; i < character.EquippedSkillIds.Length; i++)
                AddSkillAndPairedVariant(ids, character.EquippedSkillIds[i]);
        }

        return ids;
    }

    private void AddSkillAndPairedVariant(HashSet<string> ids, string skillId)
    {
        if (ids == null || string.IsNullOrWhiteSpace(skillId))
            return;

        string normalizedId = skillId.Trim();
        ids.Add(normalizedId);

        if (SkillRarityUtility.TryGetPairedVariantId(normalizedId, out string pairedSkillId) &&
            !string.IsNullOrWhiteSpace(pairedSkillId))
        {
            ids.Add(pairedSkillId.Trim());
        }
    }

    private HashSet<string> GetUnavailableRelicIds()
    {
        HashSet<string> ids = new(StringComparer.OrdinalIgnoreCase);

        if (DataManager.Instance == null)
            return ids;

        BattleRuntimeData runtime = DataManager.Instance.BattleRuntimeStore?.GetOrCreate();

        if (runtime?.OwnedRelicIds != null)
        {
            for (int i = 0; i < runtime.OwnedRelicIds.Count; i++)
                AddId(ids, runtime.OwnedRelicIds[i]);
        }

        IReadOnlyDictionary<string, CharacterRuntimeData> characters =
            DataManager.Instance.CharacterRuntimeStore?.GetAll();

        if (characters == null)
            return ids;

        foreach (KeyValuePair<string, CharacterRuntimeData> pair in characters)
        {
            CharacterRuntimeData character = pair.Value;

            if (character?.EquippedRelicIds == null)
                continue;

            for (int i = 0; i < character.EquippedRelicIds.Length; i++)
                AddId(ids, character.EquippedRelicIds[i]);
        }

        return ids;
    }

    private bool HasRelicAnywhere(string relicId)
    {
        if (string.IsNullOrWhiteSpace(relicId))
            return false;

        return GetUnavailableRelicIds().Contains(relicId.Trim());
    }

    private bool HasSkillAnywhere(BattleRuntimeData runtime, string skillId)
    {
        if (runtime == null || string.IsNullOrWhiteSpace(skillId))
            return false;

        string targetId = skillId.Trim();

        if (runtime.SkillInventoryIds != null)
        {
            for (int i = 0; i < runtime.SkillInventoryIds.Count; i++)
            {
                if (IsSameSkillOrPairedVariant(runtime.SkillInventoryIds[i], targetId))
                    return true;
            }
        }

        IReadOnlyDictionary<string, CharacterRuntimeData> characters =
            DataManager.Instance?.CharacterRuntimeStore?.GetAll();

        if (characters == null)
            return false;

        foreach (KeyValuePair<string, CharacterRuntimeData> pair in characters)
        {
            CharacterRuntimeData character = pair.Value;

            if (character?.EquippedSkillIds == null)
                continue;

            for (int i = 0; i < character.EquippedSkillIds.Length; i++)
            {
                if (IsSameSkillOrPairedVariant(character.EquippedSkillIds[i], targetId))
                    return true;
            }
        }

        return false;
    }

    private bool IsSameSkillOrPairedVariant(string ownedSkillId, string targetSkillId)
    {
        if (string.IsNullOrWhiteSpace(ownedSkillId) || string.IsNullOrWhiteSpace(targetSkillId))
            return false;

        string normalizedOwnedSkillId = ownedSkillId.Trim();
        string normalizedTargetSkillId = targetSkillId.Trim();

        if (string.Equals(normalizedOwnedSkillId, normalizedTargetSkillId, StringComparison.Ordinal))
            return true;

        return SkillRarityUtility.TryGetPairedVariantId(normalizedOwnedSkillId, out string pairedSkillId) &&
               string.Equals(pairedSkillId, normalizedTargetSkillId, StringComparison.Ordinal);
    }

    private void NormalizeOwnedRelics(BattleRuntimeData runtime)
    {
        if (runtime == null)
            return;

        runtime.OwnedRelicIds ??= new List<string>();
        HashSet<string> uniqueIds = new(StringComparer.OrdinalIgnoreCase);

        for (int i = runtime.OwnedRelicIds.Count - 1; i >= 0; i--)
        {
            string relicId = runtime.OwnedRelicIds[i];

            if (string.IsNullOrWhiteSpace(relicId))
            {
                runtime.OwnedRelicIds.RemoveAt(i);
                continue;
            }

            relicId = relicId.Trim();

            if (!uniqueIds.Add(relicId))
            {
                runtime.OwnedRelicIds.RemoveAt(i);
                continue;
            }

            runtime.OwnedRelicIds[i] = relicId;
        }
    }

    private void AddId(HashSet<string> ids, string id)
    {
        if (ids == null || string.IsNullOrWhiteSpace(id))
            return;

        ids.Add(id.Trim());
    }

    private void ShowWarning(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return;

        BattleWarningUI.ShowMessage(message);
    }

    private void ClearGoodsSlots()
    {
        ResetGamepadFocus();
        for (int i = 0; i < goodsSlots.Count; i++)
        {
            GoodsIconItem slot = goodsSlots[i];
            if (slot == null)
                continue;

            slot.Clear();
            slot.gameObject.SetActive(false);
            Destroy(slot.gameObject);
        }

        goodsSlots.Clear();
    }

    private void EnsureBindings()
    {
        if (panelRoot == null)
            panelRoot = gameObject;

        if (panelCanvasGroup == null)
            panelCanvasGroup = ResolvePanelCanvasGroup();

        if (contentRoot == null)
        {
            Transform foundContent = FindChildRecursive(transform, "Content");
            contentRoot = foundContent != null ? foundContent : transform;
        }
    }

    private Transform FindChildRecursive(Transform root, string childName)
    {
        if (root == null || string.IsNullOrWhiteSpace(childName))
            return null;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (string.Equals(child.name, childName, StringComparison.OrdinalIgnoreCase))
                return child;

            Transform nested = FindChildRecursive(child, childName);
            if (nested != null)
                return nested;
        }

        return null;
    }

    private void SetPanelRootActive(bool active)
    {
        if (panelRoot != null)
        {
            panelRoot.SetActive(active);
            return;
        }

        gameObject.SetActive(active);
    }

    private IEnumerator FadePanel(float targetAlpha, bool interactableAtEnd, bool notifyClosed)
    {
        EnsureBindings();

        if (panelCanvasGroup == null)
        {
            if (notifyClosed)
            {
                ClearGoodsSlots();
                if (deactivateOnClose)
                    SetPanelRootActive(false);
                Closed?.Invoke();
            }

            panelFadeRoutine = null;
            yield break;
        }

        float startAlpha = panelCanvasGroup.alpha;
        float duration = Mathf.Max(0.01f, openCloseFadeDuration);
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            t = t * t * (3f - 2f * t);
            panelCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
            yield return null;
        }

        SetPanelCanvasState(targetAlpha, interactableAtEnd);

        if (notifyClosed)
        {
            ClearGoodsSlots();
            if (deactivateOnClose)
                SetPanelRootActive(false);
            Closed?.Invoke();
        }

        panelFadeRoutine = null;
    }

    private void StopPanelFade()
    {
        if (panelFadeRoutine == null)
            return;

        StopCoroutine(panelFadeRoutine);
        panelFadeRoutine = null;
    }

    private void SetPanelCanvasState(float alpha, bool interactable)
    {
        if (tradeEndAction != null) tradeEndAction.SetActive(interactable);
        if (panelCanvasGroup == null)
            panelCanvasGroup = ResolvePanelCanvasGroup();

        if (panelCanvasGroup == null)
            return;

        panelCanvasGroup.alpha = Mathf.Clamp01(alpha);
        panelCanvasGroup.interactable = interactable;
        panelCanvasGroup.blocksRaycasts = interactable;
    }

    private void SetPanelCanvasInteraction(bool interactable)
    {
        if (tradeEndAction != null) tradeEndAction.SetActive(interactable);
        if (panelCanvasGroup == null)
            panelCanvasGroup = ResolvePanelCanvasGroup();

        if (panelCanvasGroup == null)
            return;

        panelCanvasGroup.interactable = interactable;
        panelCanvasGroup.blocksRaycasts = interactable;
    }

    private CanvasGroup ResolvePanelCanvasGroup()
    {
        GameObject target = panelRoot != null ? panelRoot : gameObject;
        CanvasGroup group = target.GetComponent<CanvasGroup>();
        return group != null ? group : target.AddComponent<CanvasGroup>();
    }
}
