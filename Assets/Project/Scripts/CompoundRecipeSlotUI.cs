using System;
using Relic.Gameplay.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// CompoundRecipeSlot 한 개의 결과물과 재료 3개 표시를 담당합니다.
/// 발견되지 않은 대상은 Icon을 끄고 qus를 켭니다.
/// </summary>
[DisallowMultipleComponent]
public sealed class CompoundRecipeSlotUI : MonoBehaviour
{
    [Header("레시피 번호")]
    [Tooltip("Background/Value에 표시할 레시피 번호입니다. 비워두면 자동으로 찾습니다.")]
    [SerializeField] private TMP_Text recipeNumberText;

    [Header("결과 연성제")]
    [SerializeField] private Image compoundIcon;
    [SerializeField] private GameObject compoundQuestion;

    [Header("재료 1")]
    [SerializeField] private Image material1Icon;
    [SerializeField] private GameObject material1Question;

    [Header("재료 2")]
    [SerializeField] private Image material2Icon;
    [SerializeField] private GameObject material2Question;

    [Header("재료 3")]
    [SerializeField] private Image material3Icon;
    [SerializeField] private GameObject material3Question;

    [Header("Selection backgrounds")]
    [SerializeField] private GameObject compoundSelection;
    [SerializeField] private GameObject material1Selection;
    [SerializeField] private GameObject material2Selection;
    [SerializeField] private GameObject material3Selection;

    [Header("Material Back Colors")]
    [Tooltip("연성제/재료 칸에 마우스를 올렸을 때 Back 색입니다. 알파는 유지하고 RGB만 적용됩니다.")]
    [SerializeField] private Color materialHoverBackColor = UIHoverColor.LobbyBackHighlight;
    [Tooltip("연성제/재료 칸을 누르는 중일 때 Back 색입니다.")]
    [SerializeField] private Color materialPressedBackColor = new Color32(0x11, 0x11, 0x11, 0xFF);
    [Tooltip("패드 포커스일 때 Back 색입니다. 다른 상태보다 우선합니다.")]
    [SerializeField] private Color materialGamepadFocusBackColor = UIHoverColor.LobbyBackHighlight;
    [Tooltip("클릭 확정 직후 0.16초 동안 섞이는 깜빡임 색입니다. (최대 60%)")]
    [SerializeField] private Color materialConfirmFlashColor = Color.white;
    [Header("미발견 재료")]
    [Tooltip("켜면 발견하지 못한 재료 칸에 '?'를 띄우지 않고 빈칸으로 둡니다. (결과물 칸은 그대로 '?' 표시)")]
    [SerializeField] private bool hideUndiscoveredMaterialQuestion = true;

    private LobbyCultureTankPanelPresenter cultureTankPresenter;
    internal string CompoundId { get; private set; }

    public void Bind(DataManager dataManager, CompoundData compound, CompoundReferenceNameTooltip tooltip)
    {
        if (dataManager == null || compound == null)
            return;

        CompoundId = compound.CompoundId;
        ResolveReferences();
        ResolveCultureTankPresenter();

        bool compoundDiscovered = RecordDiscoveryService.IsCompoundDiscovered(dataManager, compound.CompoundId);
        ApplyRecipeLabel(compound, compoundDiscovered);
        Sprite compoundSprite = null;
        if (compoundDiscovered)
            TryGetCompoundIcon(dataManager, compound.CompoundId, out compoundSprite);

        ApplyEntry(
            compoundIcon,
            compoundQuestion,
            compoundDiscovered,
            compoundSprite,
            null, null);

        bool material1Discovered = ApplyMaterial(dataManager, compound.MaterialId1, material1Icon, material1Question, tooltip);
        bool material2Discovered = ApplyMaterial(dataManager, compound.MaterialId2, material2Icon, material2Question, tooltip);
        bool material3Discovered = ApplyMaterial(dataManager, compound.MaterialId3, material3Icon, material3Question, tooltip);

        // 발견하지 못한 재료는 '?' 없이 빈칸으로 둡니다.
        if (hideUndiscoveredMaterialQuestion)
        {
            if (!material1Discovered && material1Question != null) material1Question.SetActive(false);
            if (!material2Discovered && material2Question != null) material2Question.SetActive(false);
            if (!material3Discovered && material3Question != null) material3Question.SetActive(false);
        }

        Transform compoundRoot = transform.Find("Compound");
        ConfigureCompoundInteraction(compoundRoot, compound, compoundDiscovered);

        Transform materials = transform.Find("Materials");
        ConfigureMaterialInteraction(materials?.Find("Material1"), compound.MaterialId1, material1Discovered, material1Icon, tooltip, dataManager);
        ConfigureMaterialInteraction(materials?.Find("Material2"), compound.MaterialId2, material2Discovered, material2Icon, tooltip, dataManager);
        ConfigureMaterialInteraction(materials?.Find("Material3"), compound.MaterialId3, material3Discovered, material3Icon, tooltip, dataManager);
    }

    private static bool ApplyMaterial(
        DataManager dataManager,
        string itemId,
        Image icon,
        GameObject question,
        CompoundReferenceNameTooltip tooltip)
    {
        bool discovered = !string.IsNullOrWhiteSpace(itemId)
            && RecordDiscoveryService.IsItemDiscovered(dataManager, itemId.Trim());

        Sprite sprite = null;
        if (discovered)
        {
            if (dataManager.ItemIconDatabase != null)
                dataManager.ItemIconDatabase.TryGetIcon(itemId.Trim(), out sprite);

        }

        string normalizedItemId = itemId.Trim();
        ApplyEntry(
            icon,
            question,
            discovered,
            sprite,
            discovered ? () => GetItemDisplayName(dataManager, normalizedItemId) : null,
            tooltip);

        return discovered;
    }

    private static void ApplyEntry(
        Image icon,
        GameObject question,
        bool discovered,
        Sprite sprite,
        Func<string> displayNameProvider,
        CompoundReferenceNameTooltip tooltip)
    {
        if (question != null)
            question.SetActive(!discovered);

        if (icon == null)
            return;

        icon.sprite = discovered ? sprite : null;
        icon.gameObject.SetActive(discovered);
        icon.raycastTarget = discovered;
        icon.preserveAspect = true;

        CompoundReferenceIconHover hover = icon.GetComponent<CompoundReferenceIconHover>();
        if (!discovered || tooltip == null || displayNameProvider == null)
        {
            if (hover != null)
                hover.Clear();
            return;
        }

        if (hover == null)
            hover = icon.gameObject.AddComponent<CompoundReferenceIconHover>();

        hover.Initialize(tooltip, icon.rectTransform, displayNameProvider);
    }


    private void ConfigureCompoundInteraction(
        Transform compoundRoot,
        CompoundData compound,
        bool discovered)
    {
        if (compoundRoot == null || compound == null)
            return;

        LobbyCultureTankPanelPresenter.ApplySlotLine(compoundRoot.Find("Line")?.GetComponent<Image>(), discovered);
        Image back = compoundRoot.Find("Back")?.GetComponent<Image>();
        if (back == null)
            back = compoundRoot.Find("back")?.GetComponent<Image>();

        if (back != null)
            back.raycastTarget = true;

        string materialId1 = string.IsNullOrWhiteSpace(compound.MaterialId1) ? string.Empty : compound.MaterialId1.Trim();
        string materialId2 = string.IsNullOrWhiteSpace(compound.MaterialId2) ? string.Empty : compound.MaterialId2.Trim();
        string materialId3 = string.IsNullOrWhiteSpace(compound.MaterialId3) ? string.Empty : compound.MaterialId3.Trim();
        bool canRegisterRecipe = discovered
            && !string.IsNullOrEmpty(materialId1)
            && !string.IsNullOrEmpty(materialId2)
            && !string.IsNullOrEmpty(materialId3);

        CompoundRecipeMaterialInteraction interaction = compoundRoot.GetComponent<CompoundRecipeMaterialInteraction>();
        if (interaction == null)
            interaction = compoundRoot.gameObject.AddComponent<CompoundRecipeMaterialInteraction>();

        interaction.Configure(
            back,
            canRegisterRecipe,
            () => TryRegisterRecipeMaterials(materialId1, materialId2, materialId3),
            null, null, null,
            () => cultureTankPresenter != null && cultureTankPresenter.IsRecipeMaterialSelected(materialId1) &&
                cultureTankPresenter.IsRecipeMaterialSelected(materialId2) && cultureTankPresenter.IsRecipeMaterialSelected(materialId3),
            compoundSelection, allowReadOnlyFocus: true, effectRecipe: discovered ? compound : null);
        ApplyMaterialColors(interaction);
    }

    private void ConfigureMaterialInteraction(
        Transform materialRoot,
        string itemId,
        bool discovered,
        Image icon,
        CompoundReferenceNameTooltip tooltip,
        DataManager dataManager)
    {
        if (materialRoot == null)
            return;

        Image back = materialRoot.Find("Back")?.GetComponent<Image>();
        if (back == null)
            back = materialRoot.Find("back")?.GetComponent<Image>();

        if (back != null)
            back.raycastTarget = true;

        string normalizedItemId = string.IsNullOrWhiteSpace(itemId) ? string.Empty : itemId.Trim();
        System.Func<string> displayNameProvider = discovered && !string.IsNullOrEmpty(normalizedItemId)
            ? () => GetItemDisplayName(dataManager, normalizedItemId)
            : null;

        CompoundRecipeMaterialInteraction interaction = materialRoot.GetComponent<CompoundRecipeMaterialInteraction>();
        if (interaction == null)
            interaction = materialRoot.gameObject.AddComponent<CompoundRecipeMaterialInteraction>();

        interaction.Configure(
            back,
            discovered && !string.IsNullOrEmpty(normalizedItemId),
            () => TryRegisterRecipeMaterial(normalizedItemId),
            tooltip,
            icon != null ? icon.rectTransform : materialRoot as RectTransform,
            displayNameProvider,
            () => cultureTankPresenter != null && cultureTankPresenter.IsRecipeMaterialSelected(normalizedItemId),
            icon == material1Icon ? material1Selection : icon == material2Icon ? material2Selection : material3Selection);
        ApplyMaterialColors(interaction);
    }
    private void ApplyMaterialColors(CompoundRecipeMaterialInteraction interaction)
    {
        if (interaction != null)
            interaction.SetColors(materialHoverBackColor, materialPressedBackColor, materialGamepadFocusBackColor, materialConfirmFlashColor);
    }


    private static void ConfigureNameHoverArea(
        Transform root,
        RectTransform targetRect,
        bool enabled,
        System.Func<string> displayNameProvider,
        CompoundReferenceNameTooltip tooltip)
    {
        if (root == null)
            return;

        Image back = root.Find("Back")?.GetComponent<Image>();
        if (back == null)
            back = root.Find("back")?.GetComponent<Image>();
        if (back != null)
            back.raycastTarget = true;

        CompoundReferenceAreaHover hover = root.GetComponent<CompoundReferenceAreaHover>();
        if (hover == null)
            hover = root.gameObject.AddComponent<CompoundReferenceAreaHover>();

        hover.Configure(tooltip, targetRect != null ? targetRect : root as RectTransform, enabled, displayNameProvider);
    }

    private void TryRegisterRecipeMaterial(string itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId))
            return;

        ResolveCultureTankPresenter();
        cultureTankPresenter?.TryRegisterRecipeMaterial(itemId);
    }

    private void TryRegisterRecipeMaterials(string materialId1, string materialId2, string materialId3)
    {
        ResolveCultureTankPresenter();
        cultureTankPresenter?.TryRegisterRecipeMaterials(materialId1, materialId2, materialId3);
    }

    private void ResolveCultureTankPresenter()
    {
        if (cultureTankPresenter == null)
            cultureTankPresenter = FindFirstObjectByType<LobbyCultureTankPanelPresenter>(FindObjectsInactive.Include);
    }

    private static string GetItemDisplayName(DataManager dataManager, string itemId)
    {
        ItemData item = dataManager?.ItemDatabase?.Get(itemId);
        return item != null && !string.IsNullOrWhiteSpace(item.Name)
            ? GameDataLocalization.ItemName(item)
            : itemId;
    }

    private void ApplyRecipeLabel(CompoundData compound, bool discovered)
    {
        if (recipeNumberText == null || compound == null)
            return;

        int recipeNumber = GetTrailingNumber(compound.CompoundId);
        if (recipeNumber == int.MaxValue)
        {
            recipeNumberText.text = string.Empty;
            return;
        }

        string displayName = "???";
        if (discovered)
        {
            string localizedName = GameDataLocalization.CompoundName(compound);
            if (!string.IsNullOrWhiteSpace(localizedName))
                displayName = localizedName.Trim();
        }

        recipeNumberText.text = $"{recipeNumber:D2}. {displayName}";
    }

    private void ResolveReferences()
    {
        if (recipeNumberText == null)
        {
            Transform value = transform.Find("Background/Value");
            if (value != null)
                recipeNumberText = value.GetComponent<TMP_Text>();
        }

        Transform compound = transform.Find("Compound");
        Transform materials = transform.Find("Materials");

        if (compound != null)
        {
            compoundIcon ??= FindImage(compound, "Icon");
            compoundQuestion ??= FindObject(compound, "qus");
        }

        if (materials != null)
        {
            BindMaterialReferences(materials.Find("Material1"), ref material1Icon, ref material1Question);
            BindMaterialReferences(materials.Find("Material2"), ref material2Icon, ref material2Question);
            BindMaterialReferences(materials.Find("Material3"), ref material3Icon, ref material3Question);
        }
    }

    private static void BindMaterialReferences(Transform root, ref Image icon, ref GameObject question)
    {
        if (root == null)
            return;

        icon ??= FindImage(root, "Icon");
        question ??= FindObject(root, "qus");
    }

    private static Image FindImage(Transform root, string name)
    {
        Transform target = root.Find(name);
        return target != null ? target.GetComponent<Image>() : null;
    }

    private static GameObject FindObject(Transform root, string name)
    {
        Transform target = root.Find(name);
        return target != null ? target.gameObject : null;
    }

    private static int GetTrailingNumber(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return int.MaxValue;

        int index = id.Length - 1;
        while (index >= 0 && char.IsDigit(id[index]))
            index--;

        string number = id.Substring(index + 1);
        return int.TryParse(number, out int parsed) ? parsed : int.MaxValue;
    }

    private static bool TryGetCompoundIcon(DataManager dataManager, string compoundId, out Sprite icon)
    {
        icon = null;

        if (dataManager == null || dataManager.RelicIconDatabase == null || string.IsNullOrWhiteSpace(compoundId))
            return false;

        string id = compoundId.Trim();
        if (dataManager.RelicIconDatabase.TryGetIcon(id, out icon) && icon != null)
            return true;

        const string prefix = "Compound_";
        if (!id.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return false;

        string suffix = id.Substring(prefix.Length);
        return dataManager.RelicIconDatabase.TryGetIcon($"Relic_A_{suffix}", out icon) && icon != null;
    }
}


[DisallowMultipleComponent]
internal sealed class CompoundRecipeMaterialInteraction : MonoBehaviour,
    IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    private static readonly Color32 NormalColor = new Color32(0x22, 0x22, 0x22, 0xFF);
    private static readonly Color32 PressedColor = new Color32(0x11, 0x11, 0x11, 0xFF);
    private const float ConfirmFlashDuration = 0.16f;

    private GameObject selectionBackground;
    private GameObject gamepadFocusIndicator;
    private System.Func<bool> selectionProvider;
    private Image back;
    private bool interactionEnabled;
    private bool allowReadOnlyFocus;
    public bool GamepadInteractable => interactionEnabled || allowReadOnlyFocus;
    internal bool CanConfirm => interactionEnabled;
    internal bool IsRegistered => selectionProvider?.Invoke() == true;
    private bool pointerInside;
    private bool pointerPressed;
    private bool clickCanceledByExit;
    private float confirmFlashEnd;
    private Action onClick;
    private LobbyCompoundReferenceUI effectOwner;
    private CompoundData effectRecipe;
    private CompoundReferenceNameTooltip nameTooltip;
    private RectTransform nameTarget;
    private System.Func<string> displayNameProvider;
    // 색상은 CompoundRecipeSlotUI의 인스펙터 값을 SetColors로 전달받습니다.
    private Color hoverColor = UIHoverColor.LobbyBackHighlight;
    private Color pressedColor = PressedColor;
    private Color gamepadFocusColor = UIHoverColor.LobbyBackHighlight;
    private Color confirmFlashColor = Color.white;

    internal void SetColors(Color hover, Color pressed, Color gamepadFocus, Color confirmFlash)
    {
        hoverColor = hover;
        pressedColor = pressed;
        gamepadFocusColor = gamepadFocus;
        confirmFlashColor = confirmFlash;

        if (isActiveAndEnabled)
            RefreshBack();
    }


    public void Configure(
        Image targetBack,
        bool enabled,
        Action clickAction,
        CompoundReferenceNameTooltip tooltip,
        RectTransform tooltipTarget,
        System.Func<string> nameProvider,
        System.Func<bool> isSelected = null,
        GameObject selection = null,
        bool allowReadOnlyFocus = false,
        CompoundData effectRecipe = null)
    {
        HideCompoundEffect();
        this.effectRecipe = effectRecipe;
        effectOwner = effectRecipe != null ? GetComponentInParent<LobbyCompoundReferenceUI>() : null;
        selectionBackground = selection;
        gamepadFocusIndicator = transform.Find("Select")?.gameObject;
        selectionProvider = isSelected;
        back = targetBack;
        interactionEnabled = enabled;
        this.allowReadOnlyFocus = allowReadOnlyFocus;
        onClick = clickAction;
        nameTooltip = tooltip;
        nameTarget = tooltipTarget;
        displayNameProvider = nameProvider;
        pointerInside = false;
        pointerPressed = false;
        clickCanceledByExit = false;
        ApplyRgb(NormalColor);
        nameTooltip?.Hide();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (LobbyReadyDragHoverGate.BlockHover(eventData)) return;
        if (!GamepadInteractable)
            return;

        if (!GamepadNavigationRouter.UsingGamepad || GamepadNavigationRouter.UsingGamepadPointer)
            ShowCompoundEffect();
        pointerInside = true;
        ApplyRgb(hoverColor);
        if (nameTooltip != null && nameTarget != null && displayNameProvider != null)
            nameTooltip.Show(nameTarget, displayNameProvider);
    }

    internal void ShowCompoundEffect()
    {
        if (isActiveAndEnabled && effectOwner != null && effectRecipe != null)
            effectOwner.ShowRecipeEffect((RectTransform)transform, effectRecipe);
    }

    internal void HideCompoundEffect()
    {
        if (effectOwner != null)
            effectOwner.HideRecipeEffect((RectTransform)transform);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        HideCompoundEffect();
        pointerInside = false;

        // 누른 채 슬롯 밖으로 나간 클릭은 취소합니다.
        // 이후 다시 슬롯 안으로 들어와 버튼을 놓아도 등록/제거가 실행되지 않습니다.
        if (pointerPressed)
            clickCanceledByExit = true;

        ApplyRgb(NormalColor);
        nameTooltip?.Hide();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (!interactionEnabled || eventData.button != PointerEventData.InputButton.Left)
            return;

        pointerPressed = true;
        clickCanceledByExit = false;
        ApplyRgb(pressedColor);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (!interactionEnabled || eventData.button != PointerEventData.InputButton.Left)
            return;

        bool gamepadConfirm = GamepadNavigationRouter.Dispatching &&
            GamepadNavigationRouter.IsGamepadFocused(transform);
        bool shouldInvoke = pointerPressed && (gamepadConfirm || (pointerInside && !clickCanceledByExit));
        pointerPressed = false;
        clickCanceledByExit = false;

        if (shouldInvoke)
        {
            confirmFlashEnd = Time.unscaledTime + ConfirmFlashDuration;
            onClick?.Invoke();
        }
        if (isActiveAndEnabled)
            RefreshBack();
    }

    private void OnDisable()
    {
        HideCompoundEffect();
        confirmFlashEnd = 0f;
        pointerInside = false;
        pointerPressed = false;
        clickCanceledByExit = false;
        ApplyRgb(NormalColor);
    }

    private void LateUpdate() => RefreshBack();

    private void RefreshBack()
    {
        ApplyRgb(pointerPressed ? pressedColor : pointerInside ? hoverColor : (Color)NormalColor);
    }

    private void ApplyRgb(Color rgb)
    {
        bool gamepadFocused = isActiveAndEnabled && GamepadNavigationRouter.IsGamepadFocused(transform);
        bool selected = isActiveAndEnabled && IsRegistered;
        if (selectionBackground == gamepadFocusIndicator)
            selected |= gamepadFocused;
        if (selectionBackground != null && selectionBackground.activeSelf != selected)
            selectionBackground.SetActive(selected);
        if (gamepadFocusIndicator != null && gamepadFocusIndicator != selectionBackground &&
            gamepadFocusIndicator.activeSelf != gamepadFocused)
            gamepadFocusIndicator.SetActive(gamepadFocused);
        if (back == null)
            return;

        Color color = gamepadFocused ? gamepadFocusColor : rgb;
        float flash = Mathf.Clamp01((confirmFlashEnd - Time.unscaledTime) / ConfirmFlashDuration);
        color = Color.Lerp(color, confirmFlashColor, flash * 0.6f);
        color.a = back.color.a;
        back.color = color;
    }
}


[DisallowMultipleComponent]
internal sealed class CompoundReferenceAreaHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private CompoundReferenceNameTooltip tooltip;
    private RectTransform targetRect;
    private bool hoverEnabled;
    private System.Func<string> displayNameProvider;

    public void Configure(CompoundReferenceNameTooltip targetTooltip, RectTransform target, bool enabled, System.Func<string> nameProvider)
    {
        tooltip = targetTooltip;
        targetRect = target;
        hoverEnabled = enabled;
        displayNameProvider = nameProvider;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (LobbyReadyDragHoverGate.BlockHover(eventData)) return;
        if (hoverEnabled && tooltip != null && targetRect != null && displayNameProvider != null)
            tooltip.Show(targetRect, displayNameProvider);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        tooltip?.Hide();
    }

    private void OnDisable()
    {
        tooltip?.Hide();
    }
}
