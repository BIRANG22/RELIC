using System.Collections.Generic;
using System.Reflection;
using Relic.Gameplay.Data;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// 스킬 보상 패널(Skill_panel)에 캐릭터 SkillPrefab을 띄웁니다.
/// BattleRewardSkillPanelUI가 정한 표시 캐릭터 ID로 CharacterPrefabDB의 SkillPrefab을 찾아
/// 화면 밖 월드 위치에 생성하고, 전용 카메라로 RenderTexture에 찍어 이 RawImage에 보여 줍니다.
/// (SpriteRenderer/SpriteSkin 프리팹은 Overlay 캔버스 안에서 직접 그려지지 않기 때문입니다.)
/// Skill_panel/Background/image_spawn에 붙여 사용합니다.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RawImage))]
public sealed class SkillPanelCharacterView : MonoBehaviour
{
    // ===== 연결 =====
    [Header("연결")]
    [Tooltip("표시 캐릭터 ID를 알려 주는 스킬 보상 패널입니다. 비어 있으면 부모에서 찾습니다.")]
    public BattleRewardSkillPanelUI panel;

    // ===== 렌더링 =====
    [Header("렌더링")]
    [Tooltip("캐릭터와 전용 카메라가 쓰는 레이어 이름입니다. 다른 카메라가 보지 않는 레이어여야 합니다.")]
    public string renderLayerName = "SkillPanelChar";

    [Tooltip("캐릭터를 생성할 월드 위치입니다. 전투 화면과 겹치지 않는 먼 곳으로 둡니다.")]
    public Vector3 spawnWorldPosition = new Vector3(0f, -1000f, 0f);

    [Tooltip("캐릭터 위치 보정값(유닛)입니다. 화면에서 위아래·좌우 위치를 맞출 때 씁니다.")]
    public Vector3 characterOffset = Vector3.zero;

    [Tooltip("직교 카메라일 때만 씁니다. 1유닛이 이 RawImage에서 몇 픽셀인지이며, 100이면 100 PPU 스프라이트가 원본 크기로 보입니다.")]
    [Min(1f)] public float pixelsPerUnit = 100f;

    [Tooltip("RenderTexture 해상도 배율입니다. 1이면 이 RawImage 크기(예: 1920×1080) 그대로입니다.")]
    [Range(0.25f, 2f)] public float resolutionScale = 1f;

    [Tooltip("사용할 렌더러 번호입니다. -1이면 기본 렌더러를 씁니다.")]
    public int rendererIndex = -1;

    // ===== 카메라 =====
    [Header("카메라")]
    [Tooltip("전용 카메라 위치입니다. 캐릭터 생성 위치(spawnWorldPosition) 기준 로컬 좌표입니다.")]
    public Vector3 cameraLocalPosition = new Vector3(0f, -0.34f, -32.48f);

    [Tooltip("전용 카메라 회전(도)입니다.")]
    public Vector3 cameraLocalRotation = Vector3.zero;

    [Tooltip("켜면 직교(Orthographic), 끄면 원근(Perspective) 카메라입니다. 직교일 때는 Pixels Per Unit으로 크기를 맞춥니다.")]
    public bool orthographic = false;

    [Tooltip("원근 카메라의 세로 시야각(Field of View, Vertical)입니다.")]
    [Range(1f, 179f)] public float fieldOfView = 30f;

    [Tooltip("카메라가 그리기 시작하는 가장 가까운 거리(Near)입니다.")]
    [Min(0.001f)] public float nearClipPlane = 0.01f;

    [Tooltip("카메라가 그리는 가장 먼 거리(Far)입니다.")]
    [Min(0.01f)] public float farClipPlane = 100f;

    // ===== 캐릭터 =====
    [Header("캐릭터")]
    [Tooltip("켜면 2D 조명의 영향을 받지 않도록 스프라이트 머티리얼을 Unlit으로 바꿉니다. 아래 '조명'을 쓰려면 꺼 두어야 합니다(Unlit은 조명을 받지 않습니다).")]
    public bool useUnlitMaterial = false;

    [Tooltip("Unlit로 바꿀 때 쓰는 머티리얼입니다. 비어 있으면 Sprite-Unlit-Default 셰이더로 만듭니다.")]
    public Material unlitMaterial;

    [Tooltip("켜면 게임이 멈춰 있어도(타임스케일 0) 캐릭터 애니메이션이 움직입니다.")]
    public bool useUnscaledAnimator = true;

    // ===== 조명 =====
    [Header("조명")]
    [Tooltip("켜면 캐릭터를 비추는 Spot Light 2D를 만들고, 스킬 콘텐츠가 나타나기 시작할 때 밝기를 올립니다.")]
    public bool useLight = true;

    [Tooltip("조명 위치(유닛)입니다. 캐릭터 위치 기준입니다.")]
    public Vector3 lightLocalPosition = Vector3.zero;

    [Tooltip("조명 색입니다.")]
    public Color lightColor = Color.white;

    [Tooltip("조명 안쪽 반경(Radius Inner)입니다.")]
    [Min(0f)] public float lightInnerRadius = 0f;

    [Tooltip("조명 바깥쪽 반경(Radius Outer)입니다.")]
    [Min(0f)] public float lightOuterRadius = 20f;

    [Tooltip("안쪽 스팟 각도(Inner Spot Angle)입니다.")]
    [Range(0f, 360f)] public float lightInnerSpotAngle = 360f;

    [Tooltip("바깥쪽 스팟 각도(Outer Spot Angle)입니다.")]
    [Range(0f, 360f)] public float lightOuterSpotAngle = 360f;

    [Tooltip("가장자리로 갈수록 어두워지는 정도(Falloff Strength)입니다.")]
    [Range(0f, 1f)] public float lightFalloffStrength = 0.5f;

    [Tooltip("밝기가 올라가기 시작하는 값(Intensity)입니다.")]
    public float lightStartIntensity = 0f;

    [Tooltip("밝기가 올라간 뒤의 값(Intensity)입니다.")]
    public float lightEndIntensity = 20f;

    [Tooltip("밝기가 시작 값에서 끝 값까지 올라가는 시간(초, 실제 시간)입니다.")]
    [Min(0f)] public float lightRampDuration = 1f;

    [Tooltip("밝기가 올라가는 속도 곡선입니다. 가로 0~1 = 진행, 세로 0~1 = 밝기.")]
    public AnimationCurve lightRampCurve = AnimationCurve.Linear(0f, 0f, 1f, 1f);

    [Tooltip("스킬 콘텐츠가 나타날 때까지 기다리는 최대 시간(초)입니다. 넘으면 바로 밝기를 올립니다.")]
    [Min(0f)] public float lightMaxWaitForEyeOpen = 3f;

    // ===== 스프라이트 색 =====
    [Header("스프라이트 색")]
    [Tooltip("켜면 캐릭터가 나타날 때 스프라이트 색의 명도(HSV V)와 알파를 올립니다. 시간과 곡선은 '조명'의 올라가는 값(Light Ramp Duration/Curve)을 같이 씁니다.")]
    public bool useSpriteColorFade = true;

    [Tooltip("시작 명도(HSV V, 0~1)입니다. Unity 색상 창의 0~100 값에서 100으로 나눈 값입니다.")]
    [Range(0f, 1f)] public float spriteStartValue = 0f;

    [Tooltip("올라간 뒤의 명도(HSV V, 0~1)입니다. 0.2 = 색상 창의 20입니다.")]
    [Range(0f, 1f)] public float spriteEndValue = 0.2f;

    [Tooltip("시작 알파(0~1)입니다.")]
    [Range(0f, 1f)] public float spriteStartAlpha = 0f;

    [Tooltip("올라간 뒤의 알파(0~1)입니다. 1 = 100입니다.")]
    [Range(0f, 1f)] public float spriteEndAlpha = 1f;

    private readonly List<SpriteRenderer> spriteTargets = new List<SpriteRenderer>();
    private readonly List<Vector2> spriteHueSaturation = new List<Vector2>();
    private float spriteProgress;
    private float spriteFrom;
    private float spriteTo;
    private float spriteElapsed;
    private float spriteDuration;
    private AnimationCurve spriteCurve;
    private bool spriteAnimating;

    [Tooltip("선택지(스킬 카드, 교체 칸 클릭 전 카드 클릭, 스킵)를 고르면 조명 밝기가 시작 값(0)으로 내려가는 시간(초, 실제 시간)입니다. 0이면 바로 꺼집니다.")]
    [Min(0f)] public float lightOffDuration = 0.6f;

    [Tooltip("조명이 내려가는 속도 곡선입니다. 가로 0~1 = 진행, 세로 0~1 = 내려간 정도.")]
    public AnimationCurve lightOffCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    private Light2D viewLight;
    private bool lightTurningOff;
    private float lightOffElapsed;
    private float lightOffFrom;
    private bool lightWaitingForEyeOpen;
    private float lightWaitElapsed;
    private bool lightRamping;
    private float lightRampElapsed;

    private RawImage image;
    private GameObject viewRoot;
    private Camera viewCamera;
    private RenderTexture renderTexture;
    private GameObject characterInstance;
    private string characterInstanceId;
    private Material createdUnlitMaterial;

    private void Awake()
    {
        image = GetComponent<RawImage>();
        image.raycastTarget = false;
    }

    private void OnEnable()
    {
        if (image == null) image = GetComponent<RawImage>();
        if (panel == null) panel = GetComponentInParent<BattleRewardSkillPanelUI>(true);

        BattleRewardSkillPanelUI.DisplayCharacterChanged -= OnDisplayCharacterChanged;
        BattleRewardSkillPanelUI.DisplayCharacterChanged += OnDisplayCharacterChanged;
        BattleRewardSkillPanelUI.ContentRevealStarted -= OnContentRevealStarted;
        BattleRewardSkillPanelUI.ContentRevealStarted += OnContentRevealStarted;
        BattleRewardSkillPanelUI.SelectionConfirmed -= OnSelectionLightOff;
        BattleRewardSkillPanelUI.SelectionConfirmed += OnSelectionLightOff;

        if (!Application.isPlaying)
            return;

        Show(panel != null ? panel.DisplayCharacterId : null);
    }

    private void OnDisable()
    {
        BattleRewardSkillPanelUI.DisplayCharacterChanged -= OnDisplayCharacterChanged;
        BattleRewardSkillPanelUI.ContentRevealStarted -= OnContentRevealStarted;
        BattleRewardSkillPanelUI.SelectionConfirmed -= OnSelectionLightOff;
        lightTurningOff = false;
        lightWaitingForEyeOpen = false;
        lightRamping = false;
        spriteAnimating = false;
        SetRendering(false);
    }

    private void OnDestroy()
    {
        DestroySafe(viewRoot);
        viewRoot = null;
        ReleaseRenderTexture();
        DestroySafe(createdUnlitMaterial);
    }

    private void LateUpdate()
    {
        if (viewCamera != null && viewCamera.enabled)
        {
            // 플레이 중 인스펙터에서 바꾼 카메라 값을 바로 반영합니다.
            ApplyCameraSettings();
            EnsureRenderTexture();
            UpdateLight();
            UpdateSpriteFade();
        }
    }

    private void OnDisplayCharacterChanged(BattleRewardSkillPanelUI source, string characterId)
    {
        if (!Application.isPlaying)
            return;
        if (panel != null && source != panel)
            return;

        if (isActiveAndEnabled)
            Show(characterId);
    }

    /// <summary>지정한 캐릭터의 SkillPrefab을 표시합니다. 없으면 아무것도 표시하지 않습니다.</summary>
    public void Show(string characterId)
    {
        characterId = string.IsNullOrWhiteSpace(characterId) ? null : characterId.Trim();

        if (characterId == null || !TryGetSkillPrefab(characterId, out GameObject prefab))
        {
            ClearCharacter();
            SetRendering(false);
            return;
        }

        if (characterInstance == null || characterInstanceId != characterId)
        {
            ClearCharacter();
            EnsureViewRoot();
            characterInstance = Instantiate(prefab, viewRoot.transform, false);
            characterInstance.name = prefab.name + "_SkillPanelView";
            characterInstanceId = characterId;
            PrepareCharacter(characterInstance);
            CollectSpriteTargets(characterInstance);
        }

        characterInstance.transform.localPosition = characterOffset;
        characterInstance.SetActive(true);
        SetRendering(true);
        spriteProgress = 0f;
        StartSpriteFade(1f, lightRampDuration, lightRampCurve);
        BeginLightIntro();
    }

    // ===== 조명 연출 =====
    // 패널이 켜질 때 밝기를 시작 값으로 두고, 스킬 콘텐츠가 나타나기 시작하면(BattleRewardSkillPanelUI.ContentRevealStarted) 끝 값까지 올립니다.
    // 콘텐츠가 이미 나타난 뒤라면(예: 표시 캐릭터가 바뀜) 바로 올립니다.
    private void BeginLightIntro()
    {
        lightRamping = false;
        lightTurningOff = false;
        lightWaitingForEyeOpen = false;
        if (!useLight)
        {
            if (viewLight != null) viewLight.enabled = false;
            return;
        }

        EnsureLight();
        if (viewLight == null)
            return;

        ApplyLightSettings();
        viewLight.intensity = lightStartIntensity;

        if (panel != null && !panel.IsContentRevealed)
        {
            lightWaitingForEyeOpen = true;
            lightWaitElapsed = 0f;
        }
        else
        {
            StartLightRamp();
        }
    }

    private void OnContentRevealStarted(BattleRewardSkillPanelUI source)
    {
        if (panel != null && source != panel)
            return;
        if (lightWaitingForEyeOpen)
            StartLightRamp();
    }

    // 선택지(스킬 카드 또는 스킵)를 고르면 조명만 지금 밝기에서 시작 값(0)으로 내립니다. 캐릭터 스프라이트 색은 그대로입니다.
    private void OnSelectionLightOff(BattleRewardSkillPanelUI source)
    {
        if (panel != null && source != panel)
            return;
        if (viewLight == null || !useLight)
            return;

        lightWaitingForEyeOpen = false;
        lightRamping = false;
        lightTurningOff = true;
        lightOffElapsed = 0f;
        lightOffFrom = viewLight.intensity;
        if (lightOffDuration <= 0f)
        {
            lightTurningOff = false;
            viewLight.intensity = lightStartIntensity;
        }
    }

    private void StartLightRamp()
    {
        lightWaitingForEyeOpen = false;
        lightRamping = true;
        lightRampElapsed = 0f;
    }

    private void UpdateLight()
    {
        if (viewLight == null || !useLight)
            return;

        // 플레이 중 인스펙터에서 바꾼 조명 값을 바로 반영합니다.
        ApplyLightSettings();

        if (lightTurningOff)
        {
            lightOffElapsed += Time.unscaledDeltaTime;
            float offT = Mathf.Clamp01(lightOffElapsed / lightOffDuration);
            float offAmount = lightOffCurve != null && lightOffCurve.length > 0 ? lightOffCurve.Evaluate(offT) : offT;
            viewLight.intensity = Mathf.LerpUnclamped(lightOffFrom, lightStartIntensity, offAmount);
            if (offT >= 1f)
            {
                lightTurningOff = false;
                viewLight.intensity = lightStartIntensity;
            }
            return;
        }

        if (lightWaitingForEyeOpen)
        {
            lightWaitElapsed += Time.unscaledDeltaTime;
            if (lightWaitElapsed >= lightMaxWaitForEyeOpen)
                StartLightRamp();
            viewLight.intensity = lightStartIntensity;
            return;
        }

        if (!lightRamping)
            return;

        lightRampElapsed += Time.unscaledDeltaTime;
        float t = lightRampDuration <= 0f ? 1f : Mathf.Clamp01(lightRampElapsed / lightRampDuration);
        float amount = lightRampCurve != null && lightRampCurve.length > 0 ? lightRampCurve.Evaluate(t) : t;
        viewLight.intensity = Mathf.LerpUnclamped(lightStartIntensity, lightEndIntensity, amount);
        if (t >= 1f)
            lightRamping = false;
    }

    private void EnsureLight()
    {
        if (viewLight != null)
            return;

        EnsureViewRoot();
        GameObject lightObject = new GameObject("SkillPanelCharacterLight");
        lightObject.transform.SetParent(viewRoot.transform, false);
        int layer = LayerMask.NameToLayer(renderLayerName);
        if (layer >= 0)
            lightObject.layer = layer;

        viewLight = lightObject.AddComponent<Light2D>();
        viewLight.lightType = Light2D.LightType.Point; // 인스펙터의 'Spot'
        ApplyAllSortingLayers(viewLight);
        ApplyLightSettings();
        viewLight.intensity = lightStartIntensity;
    }

    private void ApplyLightSettings()
    {
        if (viewLight == null)
            return;

        viewLight.enabled = useLight;
        viewLight.transform.localPosition = characterOffset + lightLocalPosition;
        viewLight.color = lightColor;
        viewLight.pointLightInnerRadius = Mathf.Min(lightInnerRadius, lightOuterRadius);
        viewLight.pointLightOuterRadius = lightOuterRadius;
        viewLight.pointLightInnerAngle = Mathf.Min(lightInnerSpotAngle, lightOuterSpotAngle);
        viewLight.pointLightOuterAngle = lightOuterSpotAngle;
        viewLight.falloffIntensity = lightFalloffStrength;
    }

    // Target Sorting Layers = Everything. (Light2D에 공개 설정 API가 없어 직렬화 필드를 채웁니다.)
    private static void ApplyAllSortingLayers(Light2D light)
    {
        FieldInfo field = typeof(Light2D).GetField("m_ApplyToSortingLayers", BindingFlags.Instance | BindingFlags.NonPublic);
        if (field == null)
            return;

        SortingLayer[] layers = SortingLayer.layers;
        int[] ids = new int[layers.Length];
        for (int i = 0; i < layers.Length; i++)
            ids[i] = layers[i].id;
        field.SetValue(light, ids);
    }

    private static bool TryGetSkillPrefab(string characterId, out GameObject prefab)
    {
        prefab = null;
        CharacterPrefabDatabase database = DataManager.Instance != null ? DataManager.Instance.CharacterPrefabDatabase : null;
        return database != null && database.TryGetSkillPrefab(characterId, out prefab) && prefab != null;
    }

    private void PrepareCharacter(GameObject instance)
    {
        int layer = LayerMask.NameToLayer(renderLayerName);
        if (layer >= 0)
            SetLayerRecursively(instance.transform, layer);

        if (useUnscaledAnimator)
        {
            foreach (Animator animator in instance.GetComponentsInChildren<Animator>(true))
                animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        }

        if (useUnlitMaterial)
        {
            Material unlit = GetUnlitMaterial();
            if (unlit != null)
            {
                foreach (SpriteRenderer sprite in instance.GetComponentsInChildren<SpriteRenderer>(true))
                    sprite.sharedMaterial = unlit;
            }
        }
    }

    // 캐릭터의 SpriteRenderer와 원래 색의 색상(H)·채도(S)를 저장합니다.
    private void CollectSpriteTargets(GameObject instance)
    {
        spriteTargets.Clear();
        spriteHueSaturation.Clear();
        if (instance == null)
            return;

        foreach (SpriteRenderer sprite in instance.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sprite == null)
                continue;
            Color.RGBToHSV(sprite.color, out float h, out float s, out float _);
            spriteTargets.Add(sprite);
            spriteHueSaturation.Add(new Vector2(h, s));
        }
    }

    private void StartSpriteFade(float to, float duration, AnimationCurve curve)
    {
        if (!useSpriteColorFade)
        {
            spriteAnimating = false;
            return;
        }

        spriteFrom = spriteProgress;
        spriteTo = to;
        spriteElapsed = 0f;
        spriteDuration = Mathf.Max(0f, duration);
        spriteCurve = curve;
        spriteAnimating = true;
        if (spriteDuration <= 0f)
        {
            spriteProgress = to;
            spriteAnimating = false;
        }
        ApplySpriteColors();
    }

    private void UpdateSpriteFade()
    {
        if (!spriteAnimating)
            return;

        spriteElapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(spriteElapsed / spriteDuration);
        float amount = spriteCurve != null && spriteCurve.length > 0 ? spriteCurve.Evaluate(t) : t;
        spriteProgress = Mathf.LerpUnclamped(spriteFrom, spriteTo, amount);
        if (t >= 1f)
        {
            spriteProgress = spriteTo;
            spriteAnimating = false;
        }
        ApplySpriteColors();
    }

    // spriteProgress 0 = 시작 값(V, 알파), 1 = 끝 값.
    private void ApplySpriteColors()
    {
        if (!useSpriteColorFade)
            return;

        float value = Mathf.LerpUnclamped(spriteStartValue, spriteEndValue, spriteProgress);
        float alpha = Mathf.LerpUnclamped(spriteStartAlpha, spriteEndAlpha, spriteProgress);
        for (int i = 0; i < spriteTargets.Count; i++)
        {
            SpriteRenderer sprite = spriteTargets[i];
            if (sprite == null)
                continue;
            Vector2 hs = spriteHueSaturation[i];
            Color color = Color.HSVToRGB(hs.x, hs.y, Mathf.Clamp01(value));
            color.a = Mathf.Clamp01(alpha);
            sprite.color = color;
        }
    }

    private Material GetUnlitMaterial()
    {
        if (unlitMaterial != null)
            return unlitMaterial;

        if (createdUnlitMaterial == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader != null)
                createdUnlitMaterial = new Material(shader) { name = "SkillPanelCharacterView_Unlit" };
        }

        return createdUnlitMaterial;
    }

    private void EnsureViewRoot()
    {
        if (viewRoot != null)
            return;

        viewRoot = new GameObject("SkillPanelCharacterViewRoot");
        viewRoot.transform.position = spawnWorldPosition;

        int layer = LayerMask.NameToLayer(renderLayerName);
        if (layer < 0)
            Debug.LogWarning($"[SkillPanelCharacterView] '{renderLayerName}' 레이어가 없습니다. 다른 카메라에도 보일 수 있습니다.", this);

        GameObject cameraObject = new GameObject("SkillPanelCharacterCamera");
        cameraObject.transform.SetParent(viewRoot.transform, false);

        viewCamera = cameraObject.AddComponent<Camera>();
        viewCamera.clearFlags = CameraClearFlags.SolidColor;
        viewCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
        viewCamera.cullingMask = layer >= 0 ? 1 << layer : 0;
        viewCamera.depth = -100f;
        viewCamera.allowHDR = false;
        viewCamera.allowMSAA = false;
        viewCamera.enabled = false;
        ApplyCameraSettings();

        UniversalAdditionalCameraData cameraData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
        cameraData.renderType = CameraRenderType.Base;
        cameraData.renderPostProcessing = false;
        cameraData.renderShadows = false;
        if (rendererIndex >= 0)
            cameraData.SetRenderer(rendererIndex);
    }

    private void ApplyCameraSettings()
    {
        if (viewCamera == null)
            return;

        Transform cameraTransform = viewCamera.transform;
        cameraTransform.localPosition = cameraLocalPosition;
        cameraTransform.localRotation = Quaternion.Euler(cameraLocalRotation);
        viewCamera.orthographic = orthographic;
        viewCamera.fieldOfView = fieldOfView;
        viewCamera.nearClipPlane = nearClipPlane;
        viewCamera.farClipPlane = Mathf.Max(farClipPlane, nearClipPlane + 0.01f);
    }

    private void SetRendering(bool rendering)
    {
        if (rendering)
        {
            EnsureViewRoot();
            viewRoot.SetActive(true);
            EnsureRenderTexture();
            viewCamera.enabled = true;
            image.texture = renderTexture;
            image.color = Color.white;
            image.enabled = true;
            return;
        }

        if (viewCamera != null)
            viewCamera.enabled = false;
        if (viewRoot != null)
            viewRoot.SetActive(false);
        if (image != null)
        {
            image.enabled = false;
            image.texture = null;
        }

        ReleaseRenderTexture();
    }

    private void EnsureRenderTexture()
    {
        if (viewCamera == null)
            return;

        Rect rect = ((RectTransform)transform).rect;
        float rectWidth = Mathf.Max(1f, rect.width);
        float rectHeight = Mathf.Max(1f, rect.height);
        int width = Mathf.Clamp(Mathf.RoundToInt(rectWidth * resolutionScale), 16, 4096);
        int height = Mathf.Clamp(Mathf.RoundToInt(rectHeight * resolutionScale), 16, 4096);

        // 직교 카메라일 때만: RawImage 크기(캔버스 단위) 기준으로 1유닛 = pixelsPerUnit 픽셀이 되도록 맞춥니다.
        if (viewCamera.orthographic)
            viewCamera.orthographicSize = rectHeight * 0.5f / pixelsPerUnit;

        if (renderTexture != null && renderTexture.width == width && renderTexture.height == height)
            return;

        ReleaseRenderTexture();
        renderTexture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
        {
            name = "SkillPanelCharacterView_RT",
            antiAliasing = 1,
            useMipMap = false
        };
        renderTexture.Create();
        viewCamera.targetTexture = renderTexture;
        if (image != null && image.enabled)
            image.texture = renderTexture;
    }

    private void ReleaseRenderTexture()
    {
        if (viewCamera != null)
            viewCamera.targetTexture = null;
        if (renderTexture == null)
            return;

        renderTexture.Release();
        DestroySafe(renderTexture);
        renderTexture = null;
    }

    private void ClearCharacter()
    {
        spriteTargets.Clear();
        spriteHueSaturation.Clear();
        spriteAnimating = false;
        DestroySafe(characterInstance);
        characterInstance = null;
        characterInstanceId = null;
    }

    private static void SetLayerRecursively(Transform root, int layer)
    {
        var stack = new Stack<Transform>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            Transform current = stack.Pop();
            current.gameObject.layer = layer;
            for (int i = 0; i < current.childCount; i++)
                stack.Push(current.GetChild(i));
        }
    }

    private static void DestroySafe(Object target)
    {
        if (target == null)
            return;
        if (Application.isPlaying) Destroy(target);
        else DestroyImmediate(target);
    }
}
