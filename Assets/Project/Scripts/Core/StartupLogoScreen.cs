using UnityEngine;
using UnityEngine.SceneManagement;

// Keep the first player scene independent of Bootstrap's data, audio and UI assets.
public sealed class StartupLogoScreen : MonoBehaviour
{
    [SerializeField] private Sprite logo;

    private async void Start()
    {
        using var cover = Application.isEditor ? null : SceneLoadingIndicator.Show(startupLogo: logo);
        if (cover != null) await Awaitable.NextFrameAsync();
        var load = SceneManager.LoadSceneAsync(SceneName.Bootstrap, LoadSceneMode.Single);
        if (load == null)
        {
            Debug.LogError("Could not load Bootstrap.");
            return;
        }
        await load;
        // Bootstrap acquires the same cover in Start before this request is released.
        if (cover != null) await Awaitable.NextFrameAsync();
    }
}
