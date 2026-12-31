using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

[DisallowMultipleComponent]
public sealed class GuidePageVideo : MonoBehaviour
{
    [SerializeField] private VideoPlayer player;
    [SerializeField] private RawImage screen;

    public void ClearClip()
    {
        player.clip = null;
    }

    public void Play()
    {
        if (player.clip == null || player.isPlaying) return;

        player.renderMode = VideoRenderMode.APIOnly;
        player.audioOutputMode = VideoAudioOutputMode.None;
        player.isLooping = true;
        player.Play();
    }

    private void LateUpdate()
    {
        if (!player.isPrepared || player.texture == null) return;
        if (screen.texture != player.texture) screen.texture = player.texture;
        screen.enabled = true;
    }

    private void OnDisable()
    {
        player.Stop();
        screen.texture = null;
        screen.enabled = false;
    }
}
