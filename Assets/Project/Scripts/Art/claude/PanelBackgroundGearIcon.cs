using UnityEngine;
using UnityEngine.UI;

// MainPanel/Background/Gear:
// 기어 둘레의 아이콘 5개 중 현재 패널(전투/이벤트/지도/상점/휴식) 아이콘만 강조 색으로 칠하고,
// 패널이 바뀌면 기어를 반시계 방향으로만 회전시켜 해당 아이콘을 기준 자리로 가져옵니다.
[DisallowMultipleComponent]
public sealed class PanelBackgroundGearIcon : MonoBehaviour
{
    public enum PanelKind { None, Battle, Event, Map, Shop, Rest }

    [Tooltip("회전시킬 기어 Transform입니다. 비어 있으면 이 오브젝트를 회전합니다.")]
    [SerializeField] private Transform gear;

    [Header("Icons")]
    [SerializeField] private GameObject battleIcon;
    [SerializeField] private GameObject eventIcon;
    [SerializeField] private GameObject mapIcon;
    [SerializeField] private GameObject shopIcon;
    [SerializeField] private GameObject restIcon;

    [Header("Icon Colors")]
    [Tooltip("현재 패널 아이콘 색상입니다.")]
    [SerializeField] private Color selectedColor = Color.white;
    [Tooltip("현재 패널이 아닌 아이콘 색상입니다.")]
    [SerializeField] private Color unselectedColor = new Color32(0x4D, 0x4D, 0x4D, 0xFF);

    [Header("Gear Z Angle Per Panel")]
    [Tooltip("각 패널 아이콘이 기준 자리에 오는 기어 Z 각도입니다. 13.5도를 기준으로 72도 간격입니다.")]
    [SerializeField] private float battleAngle = 13.5f;
    [SerializeField] private float eventAngle = 85.5f;
    [SerializeField] private float mapAngle = 157.5f;
    [SerializeField] private float shopAngle = 229.5f;
    [SerializeField] private float restAngle = 301.5f;

    [Header("Rotation")]
    [Tooltip("패널이 바뀔 때 반시계 방향으로 회전하는 시간(초)입니다. 0이면 바로 맞춥니다.")]
    [SerializeField, Min(0f)] private float rotateDuration = 0.4f;

    [Header("Rotation SFX")]
    [Tooltip("기어가 회전을 시작할 때 한 번 재생할 SFX입니다. 비어 있으면 재생하지 않습니다.")]
    [SerializeField, SoundId(SoundCategory.Sfx)] private string rotateSfxId = AudioIds.Sfx.BattleTimelineSlotRotate;
    [SerializeField, Range(0f, 1f)] private float rotateSfxVolume = 1f;

    private PanelKind currentKind = PanelKind.None;
    private bool initialized;
    private float currentAngle;
    private float startAngle;
    private float endAngle;
    private float rotateElapsed = -1f;

    public PanelKind CurrentKind => currentKind;
    public bool IsInitialized => initialized;
    public bool IsRotating => rotateElapsed >= 0f;
    // 회전 진행도(0~1, 회전과 같은 SmoothStep 곡선). 회전 중이 아니면 1입니다.
    public float RotationProgress => rotateElapsed < 0f || rotateDuration <= 0f
        ? 1f
        : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(rotateElapsed / rotateDuration));

    private Transform GearTransform => gear != null ? gear : transform;

    // 화면이 다른 연출에 가려져 있거나(canAnimate = false) 배경이 다 올라오지 않았으면
    // 이전 아이콘을 유지하고 기다렸다가, 패널이 잘 보이게 되면 그때 회전 연출을 재생합니다.
    public void Sync(PanelKind kind, float raiseProgress, bool canAnimate = true)
    {
        if (kind == PanelKind.None)
            return;

        if (!initialized || rotateDuration <= 0f || !isActiveAndEnabled)
        {
            if (initialized && kind == currentKind)
                return;

            initialized = true;
            currentKind = kind;
            ApplyColors(kind);
            rotateElapsed = -1f;
            SetAngle(ResolveAngle(kind));
            return;
        }

        if (kind == currentKind)
            return;

        bool panelVisible = canAnimate && raiseProgress >= 0.99f;
        if (!panelVisible)
            return;

        currentKind = kind;
        ApplyColors(kind);

        // 진행 중인 회전이 있으면 현재 각도에서 이어서, 반시계 방향(Z 증가)으로만 이동합니다.
        float target = ResolveAngle(kind);
        float delta = Mathf.Repeat(target - currentAngle, 360f);
        startAngle = currentAngle;
        endAngle = currentAngle + delta;
        rotateElapsed = delta > 0.001f ? 0f : -1f;
        if (rotateElapsed < 0f)
            SetAngle(target);
        else
            PlayRotateSfx();
    }

    private void Update()
    {
        if (rotateElapsed < 0f)
            return;

        rotateElapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(rotateElapsed / rotateDuration);
        SetAngle(Mathf.Lerp(startAngle, endAngle, Mathf.SmoothStep(0f, 1f, t)));
        if (t >= 1f)
        {
            rotateElapsed = -1f;
            SetAngle(Mathf.Repeat(endAngle, 360f));
        }
    }

    private void OnDisable()
    {
        if (rotateElapsed < 0f)
            return;

        rotateElapsed = -1f;
        SetAngle(Mathf.Repeat(endAngle, 360f));
    }

    private void PlayRotateSfx()
    {
        if (string.IsNullOrWhiteSpace(rotateSfxId) || AudioManager.Instance == null)
            return;

        AudioManager.Instance.PlaySfx(rotateSfxId, rotateSfxVolume);
    }

    private float ResolveAngle(PanelKind kind)
    {
        switch (kind)
        {
            case PanelKind.Battle: return battleAngle;
            case PanelKind.Event: return eventAngle;
            case PanelKind.Map: return mapAngle;
            case PanelKind.Shop: return shopAngle;
            case PanelKind.Rest: return restAngle;
            default: return currentAngle;
        }
    }

    private void SetAngle(float angle)
    {
        currentAngle = angle;
        Transform target = GearTransform;
        Vector3 euler = target.localEulerAngles;
        euler.z = angle;
        target.localEulerAngles = euler;
    }

    private void ApplyColors(PanelKind kind)
    {
        SetIcon(battleIcon, kind == PanelKind.Battle);
        SetIcon(eventIcon, kind == PanelKind.Event);
        SetIcon(mapIcon, kind == PanelKind.Map);
        SetIcon(shopIcon, kind == PanelKind.Shop);
        SetIcon(restIcon, kind == PanelKind.Rest);
    }

    private void SetIcon(GameObject icon, bool selected)
    {
        if (icon == null)
            return;

        if (!icon.activeSelf)
            icon.SetActive(true);

        Graphic graphic = icon.GetComponent<Graphic>();
        if (graphic != null)
            graphic.color = selected ? selectedColor : unselectedColor;
    }

    private void Reset()
    {
        gear = transform;
        battleIcon = FindChild("battle_icon");
        eventIcon = FindChild("event_icon");
        mapIcon = FindChild("map_icon");
        shopIcon = FindChild("shop_icon");
        restIcon = FindChild("rest_icon");
    }

    private GameObject FindChild(string childName)
    {
        Transform child = transform.Find(childName);
        return child != null ? child.gameObject : null;
    }
}
