using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneFlowManager : Singleton<SceneFlowManager>
{
    [Header("Scene Transition")]
    [SerializeField] private bool useSceneTransition = true;
    [SerializeField] private bool playTransitionOnFirstLoad = false;

    public string CurrentScene => SceneManager.GetActiveScene().name;
    public bool IsLoading => isLoading;

    private bool isLoading;
    private bool hasLoadedSceneOnce;
    private bool transitionAlreadyClosedForNextLoad;

    protected override void Awake()
    {
        base.Awake();

        if (IsDuplicateInstance)
        {
            return;
        }
    }

    public async void LoadScene(string sceneName)
    {
        if (isLoading)
        {
            Debug.LogWarning($"[SceneFlowManager] Already loading scene. Ignored: {sceneName}");
            return;
        }

        if (string.IsNullOrWhiteSpace(sceneName))
        {
            Debug.LogError("[SceneFlowManager] sceneName is null or empty.");
            return;
        }

        if (CurrentScene == sceneName)
        {
            RelicTrace.Log($"[SceneFlowManager] Scene already loaded: {sceneName}");
            transitionAlreadyClosedForNextLoad = false;
            hasLoadedSceneOnce = true;
            return;
        }

        isLoading = true;

        try
        {
            StartupDiagnostics.Begin($"Scene.Load target={sceneName} current={CurrentScene}");
            RelicTrace.Log($"[SceneFlowManager] Loading scene: {sceneName}");
            await LoadDirectAsync(sceneName);
            transitionAlreadyClosedForNextLoad = false;
            hasLoadedSceneOnce = true;
            StartupDiagnostics.Success($"Scene.Load target={sceneName} active={CurrentScene}");
            RelicTrace.Log($"[SceneFlowManager] Loaded scene: {sceneName}");
        }
        catch (System.Exception exception)
        {
            StartupDiagnostics.Fail($"Scene.Load target={sceneName}", exception);
            throw;
        }
        finally
        {
            isLoading = false;
        }
    }

    // Direct callers have no transition canvas to cover the wait.
    internal static async Task LoadDirectAsync(string sceneName)
    {
        double start = Time.realtimeSinceStartupAsDouble;
        using var indicator = SceneLoadingIndicator.Show();
        await Awaitable.NextFrameAsync();
        double loadStart = Time.realtimeSinceStartupAsDouble;
        var operation = SceneManager.LoadSceneAsync(sceneName);
        if (operation == null)
            throw new System.InvalidOperationException($"Cannot load scene {sceneName}.");
        await operation;
        double end = Time.realtimeSinceStartupAsDouble;
        LogSceneTiming(sceneName, start, start, loadStart, end, end, end, end);
    }

    [System.Diagnostics.Conditional("UNITY_EDITOR"), System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
    private static void LogSceneTiming(string scene, double start, double closed, double loadStart,
        double loaded, double held, double revealed, double end)
    {
        Debug.Log($"[SceneTiming] {scene} total={(end - start) * 1000:F0}ms " +
            $"close={(closed - start) * 1000:F0}ms prepare={(loadStart - closed) * 1000:F0}ms " +
            $"load={(loaded - loadStart) * 1000:F0}ms hold={(held - loaded) * 1000:F0}ms " +
            $"stabilize={(revealed - held) * 1000:F0}ms open={(end - revealed) * 1000:F0}ms");
    }

    public async Task LoadSceneAsync(string sceneName)
    {
        if (isLoading)
        {
            Debug.LogWarning($"[SceneFlowManager] Already loading scene. Ignored: {sceneName}");
            return;
        }

        if (string.IsNullOrWhiteSpace(sceneName))
        {
            Debug.LogError("[SceneFlowManager] sceneName is null or empty.");
            return;
        }

        if (CurrentScene == sceneName)
        {
            RelicTrace.Log($"[SceneFlowManager] Scene already loaded: {sceneName}");
            if (transitionAlreadyClosedForNextLoad)
            {
                transitionAlreadyClosedForNextLoad = false;
                GetSceneTransition()?.ClearTransition();
            }
            hasLoadedSceneOnce = true;
            return;
        }

        isLoading = true;
        CanvasMaterialSceneTransition transition = null;

        try
        {
            transition = GetSceneTransition();
            bool continueFromClosedTransition = transitionAlreadyClosedForNextLoad &&
                                                useSceneTransition &&
                                                transition != null &&
                                                transition.IsTransitionRootActive;

            transitionAlreadyClosedForNextLoad = false;

            bool shouldPlayTransition = continueFromClosedTransition || ShouldPlayTransition(transition);

            double start = Time.realtimeSinceStartupAsDouble;
            if (shouldPlayTransition && !continueFromClosedTransition)
            {
                StartupDiagnostics.Begin($"Scene.Transition.Close target={sceneName}");
                await transition.PlayCloseAsync();
                StartupDiagnostics.Success($"Scene.Transition.Close target={sceneName}");
                await Task.Yield();
            }

            StartupDiagnostics.Begin($"Scene.Load target={sceneName} current={CurrentScene}");
            double closed = Time.realtimeSinceStartupAsDouble;
            using var indicator = SceneLoadingIndicator.Show();
            await Awaitable.NextFrameAsync();
            double loadStart = Time.realtimeSinceStartupAsDouble;
            AsyncOperation loadOperation = SceneManager.LoadSceneAsync(sceneName);

            if (loadOperation == null)
            {
                Debug.LogError($"[SceneFlowManager] Failed to load scene: {sceneName}");
                StartupDiagnostics.Fail($"Scene.Load target={sceneName}", new System.InvalidOperationException($"SceneManager.LoadSceneAsync returned null for '{sceneName}'."));

                if (shouldPlayTransition && transition != null)
                    transition.ClearTransition();

                return;
            }

            loadOperation.allowSceneActivation = true;
            RelicTrace.Log($"[SceneFlowManager] Async operation started: {sceneName}");

            while (!loadOperation.isDone)
            {
                await Task.Yield();
            }

            hasLoadedSceneOnce = true;
            StartupDiagnostics.Success($"Scene.Load target={sceneName} active={CurrentScene}");

            double loaded = Time.realtimeSinceStartupAsDouble;
            double held = loaded, revealed = loaded;
            if (shouldPlayTransition)
            {
                StartupDiagnostics.Begin($"Scene.Transition.Open target={sceneName}");
                await transition.HoldClosedAsync();
                held = Time.realtimeSinceStartupAsDouble;
                await transition.PlayOpenAsync(() =>
                {
                    revealed = Time.realtimeSinceStartupAsDouble;
                    indicator.Dispose();
                });
                StartupDiagnostics.Success($"Scene.Transition.Open target={sceneName}");
            }

            LogSceneTiming(sceneName, start, closed, loadStart, loaded, held, revealed, Time.realtimeSinceStartupAsDouble);
            RelicTrace.Log($"[SceneFlowManager] Loaded scene: {sceneName}");
        }
        catch (System.Exception exception)
        {
            if (transition != null)
                transition.ClearTransition();
            StartupDiagnostics.Fail($"Scene.Load target={sceneName}", exception);
            throw;
        }
        finally
        {
            isLoading = false;
        }
    }

    /// <summary>
    /// 다음 비동기 씬 로드가 이미 닫힌 전환 화면에서 시작하도록 지정합니다.
    /// 인트로처럼 씬 사이에 별도 화면을 끼워 넣은 뒤, 닫힘 연출을 중복 재생하지 않고
    /// 그대로 다음 씬을 로드한 후 열림 연출만 이어서 재생할 때 사용합니다.
    /// </summary>
    public void UseAlreadyClosedTransitionForNextLoad()
    {
        CanvasMaterialSceneTransition transition = GetSceneTransition();

        if (!useSceneTransition || transition == null)
        {
            transitionAlreadyClosedForNextLoad = false;
            return;
        }

        transitionAlreadyClosedForNextLoad = true;
    }

    internal async Task<bool> CoverLobbyForBattleAsync()
    {
        if (CurrentScene != SceneName.Lobby || transitionAlreadyClosedForNextLoad)
            return false;

        var transition = GetSceneTransition();
        if (!ShouldPlayTransition(transition) || transition.IsPlaying)
            return false;

        await transition.PlayCloseAsync();
        UseAlreadyClosedTransitionForNextLoad();
        return transitionAlreadyClosedForNextLoad;
    }

    internal void CancelPendingBattleCover()
    {
        if (!transitionAlreadyClosedForNextLoad)
            return;

        transitionAlreadyClosedForNextLoad = false;
        GetSceneTransition()?.ClearTransition();
    }

    private CanvasMaterialSceneTransition GetSceneTransition()
    {
        if (CanvasMaterialSceneTransition.Instance != null)
        {
            return CanvasMaterialSceneTransition.Instance;
        }

        return FindFirstObjectByType<CanvasMaterialSceneTransition>(FindObjectsInactive.Include);
    }

    private bool ShouldPlayTransition(CanvasMaterialSceneTransition transition)
    {
        if (!useSceneTransition)
        {
            return false;
        }

        if (transition == null)
        {
            Debug.LogWarning("[SceneFlowManager] Scene transition is enabled, but CanvasMaterialSceneTransition was not found.");
            return false;
        }

        // Bootstrap에서 Title 씬을 직접 불러오기 때문에
        // Title -> Lobby 이동은 SceneFlowManager 기준 첫 로드로 판정됩니다.
        // 타이틀에서 시작하는 첫 씬 이동은 설정값과 관계없이 전환 효과를 재생합니다.
        if (!hasLoadedSceneOnce &&
            !playTransitionOnFirstLoad &&
            CurrentScene != SceneName.Title)
        {
            return false;
        }

        return true;
    }
}
