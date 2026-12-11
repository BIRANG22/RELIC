using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class PausedUiAudioCleanupTests
{
    [UnityTest]
    public IEnumerator RepeatedOneShots_AreDestroyedWhileGameTimeIsPaused()
    {
        Assume.That(AudioManager.Instance, Is.Null, "Run in an isolated test scene.");
        float previousTimeScale = Time.timeScale;
        GameObject managerObject = new GameObject("AudioCleanupTest");
        GameObject templateObject = new GameObject("AudioTemplate");
        AudioClip clip = AudioClip.Create("ShortSilentClip", 441, 1, 44100, false);
        try
        {
            AudioManager manager = managerObject.AddComponent<AudioManager>();
            AudioSource template = templateObject.AddComponent<AudioSource>();
            template.clip = clip;
            template.volume = 0;
            template.loop = false;
            Time.timeScale = 0;
            var sources = new List<AudioSource>();
            for (int i = 0; i < 20; i++)
                sources.Add(manager.PlaySfxClip(template));

            Assert.That(managerObject.transform.childCount, Is.EqualTo(20));
            // Bounded real-time wait: the old scaled-time cleanup fails instead
            // of leaving the test hung at timeScale zero.
            yield return new WaitForSecondsRealtime(0.3f);
            yield return null;
            foreach (AudioSource source in sources)
                Assert.That(source == null, Is.True);
            Assert.That(managerObject.transform.childCount, Is.Zero);
        }
        finally
        {
            Time.timeScale = previousTimeScale;
            Object.Destroy(managerObject);
            Object.Destroy(templateObject);
            Object.Destroy(clip);
        }
    }
}
