using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Relic.Gameplay.Data;

public class SpawnGridCell : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler, ICanvasRaycastFilter
{
    [SerializeField] private Button button;

    [Header("Ready Panel Grid Hierarchy")]
    [Tooltip("GridXX/Select. Info_Panel에서 캐릭터가 선택되면 비어 있는 Grid에서 활성화됩니다.")]
    [SerializeField] private GameObject selectObject;
    [Tooltip("GridXX/Back. 비워두면 자동 연결합니다.")]
    [SerializeField] private Image backImage;
    [Tooltip("GridXX/Line. 비워두면 자동 연결합니다.")]
    [SerializeField] private GameObject lineObject;
    [Tooltip("GridXX/Char. 배치된 캐릭터의 Ready 애니메이션을 표시합니다.")]
    [SerializeField] private Image characterImage;

    [Header("Colors")]
    [Tooltip("이전 SpawnGrid 색상 변경 방식을 사용할 때만 켭니다. 새 Ready_Panel에서는 Back 원래 색을 유지합니다.")]
    [SerializeField] private bool useLegacyCellColors = false;
    [SerializeField] private Color normalColor = Color.white;
    [SerializeField] private Color occupiedColor = Color.red;
    [SerializeField] private Color selectedColor = Color.blue;

    private const float HighlightBackAlpha = 214f / 255f;

    private Image cellImage;
    private SpawnGridPanel owner;
    private int gridIndex;
    private readonly ReadyCharacterClipPlayer readyClipPlayer = new();
    private string currentReadyCharacterId;
    private Image gridLine;
    private bool isPointerHovering;
    private bool isGridDragging;
    private int suppressClickUntilFrame = -1;

    public int GridIndex => gridIndex;
    public Sprite ReadyDragPreviewSprite => readyClipPlayer.InitialSprite;

    public void Init(SpawnGridPanel panel, int index)
    {
        owner = panel;
        gridIndex = index;

        AutoBindReadyPanelHierarchy();
        cellImage = backImage != null ? backImage : GetComponent<Image>();
        characterArea = transform.Find("Char") as RectTransform;
        floorQuad = backImage != null ? backImage.GetComponent<UIGridQuadMeshEffect>() : null;
        EnsureGridPointerRaycast();

        if (button == null)
            button = GetComponent<Button>();

        // Ready Grid는 Inspector에서 직접 연결한 Button만 사용합니다.
        // 플레이 중 AddComponent로 Inspector 대상 구조를 변경하지 않습니다.
        if (button != null)
        {
            if (button.targetGraphic == null && backImage != null)
                button.targetGraphic = backImage;

            button.onClick.RemoveListener(Execute);
            button.onClick.AddListener(Execute);
        }

        Refresh();
    }

    // Both the floor and the visible character route pointer events to this cell.
    private void EnsureGridPointerRaycast()
    {
        Image rootImage = GetComponent<Image>();
        if (rootImage == null)
        {
            rootImage = gameObject.AddComponent<Image>();
            rootImage.color = new Color(1f, 1f, 1f, 0f);
        }
        rootImage.raycastTarget = true;

        Graphic[] childGraphics = GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < childGraphics.Length; i++)
        {
            Graphic graphic = childGraphics[i];
            if (graphic != null && graphic.transform != transform)
                graphic.raycastTarget = graphic == characterImage;
        }
    }

    private RectTransform characterArea;
    private UIGridQuadMeshEffect floorQuad;
    internal bool HasCharacter { get; private set; }

    internal bool ContainsFloor(Vector2 point, Camera camera)
    {
        return RectTransformUtility.RectangleContainsScreenPoint((RectTransform)transform, point, camera)
            && (floorQuad == null || !floorQuad.isActiveAndEnabled || floorQuad.IsRaycastLocationValid(point, camera));
    }

    internal bool ContainsBody(Vector2 point, Camera camera)
    {
        // Use Char's width down to the feet, excluding the scaled animation padding.
        return characterArea != null && characterImage != null && characterImage.isActiveAndEnabled
            && RectTransformUtility.ScreenPointToLocalPointInRectangle(characterArea, point, camera, out Vector2 local)
            && local.x >= characterArea.rect.xMin && local.x <= characterArea.rect.xMax
            && local.y <= characterArea.rect.yMax && local.y >= characterArea.InverseTransformPoint(transform.position).y;
    }

    public bool IsRaycastLocationValid(Vector2 point, Camera camera)
    {
        if (owner == null) return true;
        if (!owner.IsChoosingPlacementTarget)
        {
            SpawnGridCell source = owner.CharacterAtPointer(point, camera);
            if (source != null) return source == this;
        }
        return ContainsFloor(point, camera);
    }

    private void OnDisable()
    {
        isPointerHovering = false;
        if (lineObject != null) lineObject.SetActive(false);
        StopReadyAnimation();
    }

    public void Execute()
    {
        if (owner == null || Time.frameCount <= suppressClickUntilFrame)
            return;

        owner.OnClickCell(gridIndex);
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (owner == null || eventData == null || eventData.button != PointerEventData.InputButton.Left)
            return;

        isGridDragging = owner.BeginGridDrag(gridIndex, eventData);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (isGridDragging)
            owner?.UpdateDragPreview(eventData);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!isGridDragging)
            return;

        isGridDragging = false;
        suppressClickUntilFrame = Time.frameCount + 1;
        owner?.EndGridDrag(gridIndex, eventData);
    }

    public void OnDrop(PointerEventData eventData)
    {
        if (owner == null || eventData == null)
            return;

        if (owner.HandleDrop(gridIndex, eventData.pointerDrag))
            suppressClickUntilFrame = Time.frameCount + 1;
    }


    public Vector2 GetCharacterImageRectSize()
    {
        AutoBindReadyPanelHierarchy();
        if (characterImage == null)
            return new Vector2(96f, 96f);

        Rect rect = characterImage.rectTransform.rect;
        return rect.width > 0f && rect.height > 0f ? rect.size : new Vector2(96f, 96f);
    }

    public void Refresh()
    {
        int partySlotIndex = GetPartySlotIndexOnThisGrid();
        bool hasPartySlot = partySlotIndex >= 0;
        HasCharacter = hasPartySlot;
        bool isSelected = owner != null && owner.IsSelectedGrid(gridIndex);

        // Info_Panel에서 캐릭터가 선택된 동안에는 캐릭터가 없는 Grid만 Select를 표시합니다.
        bool canPlaceHere = owner != null && owner.IsPlacementCandidateGrid(gridIndex);
        if (selectObject != null)
            selectObject.SetActive(canPlaceHere);

        ApplyBackVisual(hasPartySlot, isSelected, canPlaceHere);

        if (gridLine == null)
            gridLine = transform.Find("GridLine")?.GetComponent<Image>();
        if (gridLine != null)
        {
            float brightness = hasPartySlot ? 0.7f : 0.3f;
            gridLine.color = new Color(brightness, brightness, brightness, gridLine.color.a);
        }

        RefreshCharacterImage(partySlotIndex, hasPartySlot);
        // During placement, let the pointer reach the floor behind tall sprites.
        if (characterImage != null)
            characterImage.raycastTarget = hasPartySlot && owner != null && !owner.IsChoosingPlacementTarget;
        RefreshOccupiedHoverLine(hasPartySlot);
    }


    public void OnPointerEnter(PointerEventData eventData)
    {
        if (LobbyReadyDragHoverGate.BlockHover(eventData) &&
            !LobbyReadyDragHoverGate.AllowsGridTargetHover &&
            (owner == null || !owner.IsChoosingPlacementTarget)) return;
        SetGridHover(true);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        SetGridHover(false);
    }

    internal void ShowPlacementHover(bool hovered)
    {
        SetGridHover(hovered);
        if (backImage != null)
            SetBackAlpha(backImage, hovered && (HasCharacter || (owner != null && owner.IsPlacementCandidateGrid(gridIndex))));
    }

    internal bool IsGridHovered => isPointerHovering;

    internal void SetGridHover(bool hovered)
    {
        if (isPointerHovering == hovered) return;
        isPointerHovering = hovered;
        RefreshBackVisualOnly();
        RefreshOccupiedHoverLine(GetPartySlotIndexOnThisGrid() >= 0);
    }

    // 배치된 캐릭터의 그리드에서만 호버 테두리를 표시합니다.
    private void RefreshOccupiedHoverLine(bool occupied)
    {
        if (lineObject == null) AutoBindReadyPanelHierarchy();
        if (lineObject != null)
            lineObject.SetActive(isPointerHovering && occupied);
    }

    private void RefreshBackVisualOnly()
    {
        int partySlotIndex = GetPartySlotIndexOnThisGrid();
        bool hasPartySlot = partySlotIndex >= 0;
        bool isSelected = owner != null && owner.IsSelectedGrid(gridIndex);
        bool canPlaceHere = owner != null && owner.IsPlacementCandidateGrid(gridIndex);
        ApplyBackVisual(hasPartySlot, isSelected, canPlaceHere);
    }

    private void ApplyBackVisual(bool hasPartySlot, bool isSelected, bool canPlaceHere)
    {
        if (cellImage == null)
            cellImage = backImage != null ? backImage : GetComponent<Image>();

        if (cellImage == null)
            return;

        if (useLegacyCellColors && backImage == null)
        {
            if (isSelected)
                cellImage.color = selectedColor;
            else if (hasPartySlot)
                cellImage.color = occupiedColor;
            else
                cellImage.color = normalColor;

            return;
        }


        bool showHighlight = isPointerHovering && (hasPartySlot || canPlaceHere);
        SetBackAlpha(cellImage, showHighlight);
    }

    private static void SetBackAlpha(Image image, bool visible)
    {
        Color color = image.color;
        color.a = visible ? HighlightBackAlpha : 0f;
        image.color = color;
        if (visible)
        {
            if (!image.gameObject.activeSelf) image.gameObject.SetActive(true);
            if (!image.enabled) image.enabled = true;
            if (image.canvasRenderer.GetAlpha() != 1f) image.canvasRenderer.SetAlpha(1f);
        }
    }

    private void AutoBindReadyPanelHierarchy()
    {
        if (backImage == null)
        {
            Transform back = transform.Find("Back");
            if (back != null)
                backImage = back.GetComponent<Image>();
        }

        if (selectObject == null)
        {
            Transform select = transform.Find("Select");
            if (select != null)
                selectObject = select.gameObject;
        }

        if (lineObject == null)
        {
            Transform line = transform.Find("Line");
            if (line != null)
                lineObject = line.gameObject;
        }

        if (characterImage == null)
        {
            Transform charRoot = transform.Find("Char");
            if (charRoot != null)
                characterImage = charRoot.GetComponent<Image>();

            if (characterImage == null && charRoot != null)
                characterImage = charRoot.GetComponentInChildren<Image>(true);
        }
    }

    private void RefreshCharacterImage(int partySlotIndex, bool hasPartySlot)
    {
        AutoBindReadyPanelHierarchy();

        if (characterImage == null)
            return;

        if (!hasPartySlot ||
            DataManager.Instance == null ||
            DataManager.Instance.PartyRuntimeStore == null ||
            DataManager.Instance.CharacterDatabase == null ||
            DataManager.Instance.CharacterIconDatabase == null)
        {
            ClearCharacterImage();
            return;
        }

        string characterId = DataManager.Instance.PartyRuntimeStore.GetCharacterId(partySlotIndex);
        if (string.IsNullOrWhiteSpace(characterId))
        {
            ClearCharacterImage();
            return;
        }

        characterId = characterId.Trim();

        // 실제 캐릭터 마스터 데이터가 존재하는 경우에만 Ready_Panel에 표시합니다.
        if (!DataManager.Instance.CharacterDatabase.TryGet(characterId, out var characterMaster) || characterMaster == null)
        {
            ClearCharacterImage();
            return;
        }

        if (readyClipPlayer.IsPlaying &&
            string.Equals(currentReadyCharacterId, characterId, System.StringComparison.OrdinalIgnoreCase))
            return;

        CharacterIconDatabase icons = DataManager.Instance.CharacterIconDatabase;
        StopReadyAnimation();
        if (icons.TryGetReadyClips(characterId, out AnimationClip idle, out AnimationClip idleEvent) &&
            readyClipPlayer.TryPlay(this, characterImage, idleEvent != null ? idleEvent : idle))
        {
            currentReadyCharacterId = characterId;
            return;
        }

        ClearCharacterImage();
    }

    private void ClearCharacterImage()
    {
        StopReadyAnimation();

        if (characterImage == null)
            return;

        characterImage.sprite = null;
        characterImage.enabled = false;
        if (characterImage.gameObject.activeSelf)
            characterImage.gameObject.SetActive(false);
    }

    private void StopReadyAnimation()
    {
        readyClipPlayer.Stop(this);
        currentReadyCharacterId = null;
    }

    private int GetPartySlotIndexOnThisGrid()
    {
        if (DataManager.Instance == null)
            return -1;

        PartyRuntimeStore partyStore = DataManager.Instance.PartyRuntimeStore;

        if (partyStore == null) return -1;

        for (int i = 0; i < partyStore.MaxPartyCountValue; i++)
        {
            if (partyStore.GetSpawnGridIndex(i) == gridIndex && !string.IsNullOrWhiteSpace(partyStore.GetCharacterId(i)))
                return i;
        }

        return -1;
    }
}
