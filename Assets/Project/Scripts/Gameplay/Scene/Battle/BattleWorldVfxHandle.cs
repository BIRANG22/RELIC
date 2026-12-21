using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class BattleWorldVfxHandle : MonoBehaviour
{
    private static readonly List<BattleWorldVfxHandle> ActiveHandles = new();

    private BattleBoardPresentation boardPresentation;
    public void SetBoardPresentation(BattleBoardPresentation board, bool alignToSurface = false)
    {
        boardPresentation = board;
        if (board != null && board.UsePlaneBoard && alignToSurface)
            transform.rotation = board.SurfaceRotation;
        RefreshSorting();
    }

    private Transform followTarget;
    private Vector3 followWorldOffset;
    private Renderer proxyRenderer;
    private Renderer[] directRenderers;
    private int[] directOrders;
    private int? lastDirectOrder;

    // Direct effects own only their hierarchy. The legacy camera and texture belong
    // exclusively to the non-combat Initialize path.
    public static bool TrySpawnDirect(
        BattleVfxEntry entry, Vector3 position, int visibleLayer, float lifeTime,
        System.Action<GameObject> configure, out BattleWorldVfxHandle handle)
    {
        handle = null;
        if (entry == null || entry.prefab == null)
            return false;

        GameObject anchor = new(entry.prefab.name + "_VfxAnchor");
        anchor.layer = visibleLayer;
        anchor.transform.position = position + entry.proxyWorldOffset;
        try
        {
            GameObject instance = Instantiate(entry.prefab, anchor.transform, false);
            SetVisibleLayer(instance.transform, visibleLayer);
            configure?.Invoke(instance);
            handle = anchor.AddComponent<BattleWorldVfxHandle>();
            handle.followWorldOffset = entry.proxyWorldOffset;
            handle.InitializeDirectSorting(instance, entry);
            handle.StartCoroutine(handle.DestroyAfter(lifeTime));
            return true;
        }
        catch
        {
            Destroy(anchor);
            throw;
        }
    }

    internal static void SetVisibleLayer(Transform root, int layer)
    {
        root.gameObject.layer = layer;
        foreach (Transform child in root)
            SetVisibleLayer(child, layer);
    }

    public void InitializeDirectSorting(GameObject instance, BattleVfxEntry entry)
    {
        lastDirectOrder = null;
        sortingOrderOffset = entry.proxySortingOrderOffset;
        sortingWorldYOffset = entry.proxySortingWorldYOffset;
        yMultiplier = entry.proxyYMultiplier;
        directRenderers = instance.GetComponentsInChildren<Renderer>(true);
        directOrders = new int[directRenderers.Length];
        for (int i = 0; i < directRenderers.Length; i++)
        {
            Renderer renderer = directRenderers[i];
            directOrders[i] = renderer.sortingOrder;
            if (!string.IsNullOrWhiteSpace(entry.proxySortingLayerName))
                renderer.sortingLayerName = entry.proxySortingLayerName;
        }
        RefreshSorting();
    }

    private int sortingOrderOffset;
    private float sortingWorldYOffset;
    private float yMultiplier;
    private Transform sortingTarget;
    private float sortingTargetWorldYOffset;
    private GameObject renderGroup;
    private RenderTexture renderTexture;
    private Material runtimeMaterial;
    private bool cleanedUp;
    private bool renderPlaybackSlowed;

    private readonly List<ParticleSpeedState> particleStates = new();
    private readonly List<AnimatorSpeedState> animatorStates = new();

    private struct ParticleSpeedState
    {
        public ParticleSystem Particle;
        public float SimulationSpeed;
    }

    private struct AnimatorSpeedState
    {
        public Animator Animator;
        public float Speed;
    }

    public static void PauseAllActiveHandles()
    {
        for (int i = ActiveHandles.Count - 1; i >= 0; i--)
        {
            BattleWorldVfxHandle handle = ActiveHandles[i];

            if (handle == null)
            {
                ActiveHandles.RemoveAt(i);
                continue;
            }

            handle.ApplySlowMotionPlayback();
        }
    }

    public static void ResumeAllActiveHandles()
    {
        for (int i = ActiveHandles.Count - 1; i >= 0; i--)
        {
            BattleWorldVfxHandle handle = ActiveHandles[i];

            if (handle == null)
            {
                ActiveHandles.RemoveAt(i);
                continue;
            }

            handle.RestorePlayback();
        }
    }

    public void Initialize(
        Transform followTarget,
        Vector3 followWorldOffset,
        Renderer proxyRenderer,
        int sortingOrderOffset,
        float sortingWorldYOffset,
        float yMultiplier,
        GameObject renderGroup,
        RenderTexture renderTexture,
        Material runtimeMaterial)
    {
        this.followTarget = followTarget;
        this.followWorldOffset = followWorldOffset;
        this.proxyRenderer = proxyRenderer;
        this.sortingOrderOffset = sortingOrderOffset;
        this.sortingWorldYOffset = sortingWorldYOffset;
        this.yMultiplier = yMultiplier;
        this.renderGroup = renderGroup;
        this.renderTexture = renderTexture;
        this.runtimeMaterial = runtimeMaterial;

        RefreshTransformAndSorting();

        if (BattleVfxPlaybackPauseController.IsGlobalPauseActive)
            ApplySlowMotionPlayback();
    }

    public void SetSortingTarget(Transform target, float worldYOffset)
    {
        sortingTarget = target;
        sortingTargetWorldYOffset = worldYOffset;
        RefreshSorting();
    }

    public void SetWorldPosition(Vector3 position)
    {
        followTarget = null;
        transform.position = position + followWorldOffset;
        RefreshSorting();
    }

    public IEnumerator DestroyAfter(float lifeTime)
    {
        if (lifeTime <= 0f)
        {
            yield return null;
        }
        else
        {
            float elapsed = 0f;

            while (elapsed < lifeTime)
            {
                elapsed += BattleVfxPlaybackPauseController.IsGlobalPauseActive
                    ? Time.deltaTime * BattleVfxPlaybackPauseController.ActiveSpeedMultiplier
                    : Time.deltaTime;

                yield return null;
            }
        }

        if (this != null)
            Destroy(gameObject);
    }

    private void OnEnable()
    {
        if (!ActiveHandles.Contains(this))
            ActiveHandles.Add(this);
    }

    private void OnDisable()
    {
        RestorePlayback();
        ActiveHandles.Remove(this);
    }

    private void LateUpdate()
    {
        if (directRenderers == null && followTarget == null && sortingTarget == null)
            return;

        RefreshTransformAndSorting();
    }

    private void OnDestroy()
    {
        RestorePlayback();
        ActiveHandles.Remove(this);
        Cleanup();
    }

    private void RefreshTransformAndSorting()
    {
        if (followTarget != null)
            transform.position = followTarget.position + followWorldOffset;

        RefreshSorting();
    }

    private void RefreshSorting()
    {
        if (proxyRenderer == null && directRenderers == null)
            return;

        float sortingY = transform.position.y + sortingWorldYOffset;

        if (sortingTarget != null)
            sortingY = sortingTarget.position.y + sortingTargetWorldYOffset;

        if (boardPresentation != null && boardPresentation.UsePlaneBoard)
            sortingY = boardPresentation.GetSortingCoordinate(
                sortingTarget != null ? sortingTarget.position : transform.position) +
                (sortingTarget != null ? sortingTargetWorldYOffset : sortingWorldYOffset);

        int order = BattleWorldVfxSortUtility.CalculateSortingOrder(
            sortingY,
            yMultiplier,
            sortingOrderOffset);

        if (directRenderers == null)
        {
            proxyRenderer.sortingOrder = order;
            return;
        }

        if (lastDirectOrder == order)
            return;

        lastDirectOrder = order;
        for (int i = 0; i < directRenderers.Length; i++)
        {
            Renderer renderer = directRenderers[i];
            if (renderer != null && renderer.sortingOrder != order + directOrders[i])
                renderer.sortingOrder = order + directOrders[i];
        }
    }

    private void ApplySlowMotionPlayback()
    {
        if (renderPlaybackSlowed || renderGroup == null)
            return;

        particleStates.Clear();
        animatorStates.Clear();

        ParticleSystem[] particles = renderGroup.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < particles.Length; i++)
        {
            ParticleSystem particle = particles[i];

            if (particle == null || IsManagedByPlaybackController(particle))
                continue;

            float simulationSpeed = GetParticleSimulationSpeed(particle);
            particleStates.Add(new ParticleSpeedState
            {
                Particle = particle,
                SimulationSpeed = simulationSpeed
            });

            SetParticleSimulationSpeed(
                particle,
                simulationSpeed * BattleVfxPlaybackPauseController.SlowMotionSpeedMultiplier);
        }

        Animator[] animators = renderGroup.GetComponentsInChildren<Animator>(true);
        for (int i = 0; i < animators.Length; i++)
        {
            Animator animator = animators[i];

            if (animator == null || IsManagedByPlaybackController(animator))
                continue;

            animatorStates.Add(new AnimatorSpeedState
            {
                Animator = animator,
                Speed = animator.speed
            });

            animator.speed *= BattleVfxPlaybackPauseController.SlowMotionSpeedMultiplier;
        }

        renderPlaybackSlowed = true;
    }

    private void RestorePlayback()
    {
        if (!renderPlaybackSlowed)
            return;

        for (int i = 0; i < particleStates.Count; i++)
        {
            ParticleSpeedState state = particleStates[i];

            if (state.Particle != null)
                SetParticleSimulationSpeed(state.Particle, state.SimulationSpeed);
        }

        for (int i = 0; i < animatorStates.Count; i++)
        {
            AnimatorSpeedState state = animatorStates[i];

            if (state.Animator != null)
                state.Animator.speed = state.Speed;
        }

        particleStates.Clear();
        animatorStates.Clear();
        renderPlaybackSlowed = false;
    }

    private static bool IsManagedByPlaybackController(Component component)
    {
        return component != null &&
               component.GetComponentInParent<BattleVfxPlaybackPauseController>() != null;
    }

    private static float GetParticleSimulationSpeed(ParticleSystem particle)
    {
        ParticleSystem.MainModule main = particle.main;
        return main.simulationSpeed;
    }

    private static void SetParticleSimulationSpeed(ParticleSystem particle, float simulationSpeed)
    {
        ParticleSystem.MainModule main = particle.main;
        main.simulationSpeed = Mathf.Max(0f, simulationSpeed);
    }

    private void Cleanup()
    {
        if (cleanedUp)
            return;

        cleanedUp = true;

        if (renderTexture != null)
        {
            renderTexture.Release();
            Destroy(renderTexture);
            renderTexture = null;
        }

        if (runtimeMaterial != null)
        {
            Destroy(runtimeMaterial);
            runtimeMaterial = null;
        }

        if (renderGroup != null)
        {
            Destroy(renderGroup);
            renderGroup = null;
        }
    }
}
