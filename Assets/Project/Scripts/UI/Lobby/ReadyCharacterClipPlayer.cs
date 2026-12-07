using System.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.UI;

internal sealed class ReadyCharacterClipPlayer
{
    private ClipSampler sampler;
    private Coroutine playback;
    private AnimationClip currentClip;

    public bool IsPlaying => playback != null;
    public Sprite InitialSprite { get; private set; }

    public bool TryPlay(MonoBehaviour owner, Image image, AnimationClip clip)
    {
        if (!owner.isActiveAndEnabled || clip == null || clip.length <= 0f)
            return false;

        if (IsPlaying && currentClip == clip)
            return true;

        Stop(owner);
        sampler = new ClipSampler(owner.transform, clip);
        InitialSprite = sampler.Sprite;
        if (InitialSprite == null)
        {
            Stop(owner);
            return false;
        }

        currentClip = clip;
        image.sprite = InitialSprite;
        image.enabled = true;
        image.gameObject.SetActive(true);
        playback = owner.StartCoroutine(Play(image, clip.length));
        return true;
    }

    public static Sprite SampleInitialSprite(Transform parent, AnimationClip clip)
    {
        using var preview = new ClipSampler(parent, clip);
        return preview.Sprite;
    }

    public void Stop(MonoBehaviour owner)
    {
        if (playback != null)
        {
            owner.StopCoroutine(playback);
            playback = null;
        }

        sampler?.Dispose();
        sampler = null;
        currentClip = null;
        InitialSprite = null;
    }

    private IEnumerator Play(Image image, float clipLength)
    {
        double startTime = Time.unscaledTimeAsDouble;
        while (true)
        {
            sampler.Evaluate((Time.unscaledTimeAsDouble - startTime) % clipLength);
            Sprite sprite = sampler.Sprite;
            if (sprite != null && image.sprite != sprite)
                image.sprite = sprite;

            yield return null;
        }
    }

    // The original clips drive SpriteRenderer.m_Sprite. The Canvas Image presents the sampled frame.
    private sealed class ClipSampler : System.IDisposable
    {
        private readonly SpriteRenderer spriteRenderer;
        private readonly PlayableGraph graph;
        private readonly AnimationClipPlayable playable;

        public Sprite Sprite => spriteRenderer.sprite;

        public ClipSampler(Transform parent, AnimationClip clip)
        {
            GameObject target = new GameObject("Ready Character Clip Sampler", typeof(SpriteRenderer), typeof(Animator));
            target.transform.SetParent(parent, false);
            spriteRenderer = target.GetComponent<SpriteRenderer>();
            spriteRenderer.forceRenderingOff = true;

            Animator animator = target.GetComponent<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.fireEvents = false;

            graph = PlayableGraph.Create("Ready Character Animation");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            AnimationPlayableOutput output = AnimationPlayableOutput.Create(graph, "Ready Character Sprite", animator);
            playable = AnimationClipPlayable.Create(graph, clip);
            output.SetSourcePlayable(playable);
            graph.Play();
            Evaluate(0d);
        }

        public void Evaluate(double time)
        {
            playable.SetTime(time);
            graph.Evaluate(0f);
        }

        public void Dispose()
        {
            if (graph.IsValid())
                graph.Destroy();

            if (spriteRenderer != null)
                Object.Destroy(spriteRenderer.gameObject);
        }
    }
}
