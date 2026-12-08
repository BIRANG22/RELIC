using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Relic.Editor.SkillWorkbench
{
    // No gameplay component is enabled in the preview scene.
    public sealed class SkillEditorPreview : IDisposable
    {
        readonly PreviewRenderUtility render = new();
        readonly List<GameObject> instances = new();
        readonly List<(GameObject instance, float delay)> effects = new();
        readonly List<VfxSoundCue> cues = new();
        readonly HashSet<int> playedCues = new();
        GameObject actor;
        GameObject sampleRoot;
        Transform vfxSpawnPoint;
        AnimationClip action;
        AnimationClip prepare;
        float prepareTime;
        public float Time;
        public float Duration = 3;
        public float Speed = 1;
        public float Zoom = 5;
        public bool Playing;
        public bool Loop = true;
        double lastUpdate;
        public string Label;

        public SkillEditorPreview()
        {
            render.camera.orthographic = true;
            render.camera.nearClipPlane = .01f;
            render.camera.farClipPlane = 1000;
            render.camera.backgroundColor = new Color(.13f, .14f, .16f);
            render.camera.clearFlags = CameraClearFlags.SolidColor;
            render.lights[0].intensity = 1.2f;
            render.lights[1].intensity = .8f;
            EditorApplication.update += Update;
        }

        GameObject Spawn(GameObject prefab, Transform parent = null)
        {
            if (prefab == null) return null;
            GameObject previewRoot = parent != null ? parent.root.gameObject :
                new GameObject("PreviewInactiveRoot") { hideFlags = HideFlags.HideAndDontSave };
            bool wasActive = previewRoot.activeSelf;
            previewRoot.SetActive(false);
            if (parent == null) { render.AddSingleGO(previewRoot); instances.Add(previewRoot); }
            var instance = Object.Instantiate(prefab, parent != null ? parent : previewRoot.transform, false);
            instance.hideFlags = HideFlags.HideAndDontSave;
            if (parent == null) vfxSpawnPoint = ResolveVfxSpawnPoint(instance);
            foreach (var behaviour in instance.GetComponentsInChildren<MonoBehaviour>(true))
                if (behaviour != null) Object.DestroyImmediate(behaviour);
            foreach (var audio in instance.GetComponentsInChildren<AudioSource>(true)) Object.DestroyImmediate(audio);
            foreach (var listener in instance.GetComponentsInChildren<AudioListener>(true)) Object.DestroyImmediate(listener);
            foreach (var camera in instance.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(camera);
            foreach (var animator in instance.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
            foreach (var particle in instance.GetComponentsInChildren<ParticleSystem>(true))
            { particle.useAutoRandomSeed = false; particle.randomSeed = 1; particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); }
            previewRoot.SetActive(parent == null || wasActive);
            return instance;
        }

        internal static Transform ResolveVfxSpawnPoint(GameObject previewActor)
        {
            if (previewActor == null) return null;
            var unitAnimator = previewActor.GetComponentInChildren<BattleUnitAnimator>(true);
            if (unitAnimator == null) return previewActor.transform;
            var property = new SerializedObject(unitAnimator).FindProperty("vfxSpawnPoint");
            return property?.objectReferenceValue as Transform ?? unitAnimator.transform;
        }

        internal GameObject SpawnVfxForTest(GameObject prefab, Transform parent) => Spawn(prefab, parent);

        public void Load(SkillEditorResolver resolver, AnimationClip clip = null, GameObject vfx = null)
        {
            Clear(); Time = 0; lastUpdate = EditorApplication.timeSinceStartup;
            actor = Spawn(resolver.Workspace.Current(resolver.PreviewPrefab) as GameObject ?? resolver.PreviewPrefab);
            sampleRoot = actor != null ? actor.GetComponentInChildren<Animator>(true)?.gameObject ?? actor : null;
            if (vfx != null)
            {
                effects.Add((Spawn(resolver.Workspace.Current(vfx) as GameObject ?? vfx, vfxSpawnPoint), 0));
                Duration = 5; Label = vfx.name; return;
            }
            action = clip != null ? clip : resolver.ActionClip;
            prepare = clip != null ? null : resolver.PrepareClip;
            prepareTime = clip != null ? 0 : resolver.PrepareDuration;
            if (clip == null)
            {
                cues.AddRange(resolver.SoundCues);
                foreach (var prefab in resolver.PrepareVfx.Distinct()) effects.Add((Spawn(resolver.Workspace.Current(prefab) as GameObject ?? prefab, vfxSpawnPoint), 0));
                foreach (var prefab in resolver.ActionVfx.Distinct()) effects.Add((Spawn(resolver.Workspace.Current(prefab) as GameObject ?? prefab, vfxSpawnPoint), prepareTime));
            }
            Duration = Mathf.Max(prepareTime + (action != null ? action.length : 2), 1);
            Label = clip != null ? clip.name : resolver.Record?.Id + " / 준비·행동 연출";
            Sample();
        }

        void Update()
        {
            double now = EditorApplication.timeSinceStartup;
            if (Playing)
            {
                Time += (float)(now - lastUpdate) * Speed;
                if (Time > Duration)
                {
                    if (Loop) { Time %= Duration; playedCues.Clear(); StopAudio(); }
                    else { Time = Duration; Playing = false; }
                }
                for (int i = 0; i < cues.Count; i++)
                    if (Time >= cues[i].delay && playedCues.Add(i) && cues[i].clip != null)
                        PlayAudio(cues[i].clip);
            }
            lastUpdate = now;
        }

        void Sample()
        {
            if (sampleRoot != null)
            {
                var clip = prepare != null && Time < prepareTime ? prepare : action;
                float t = prepare != null && Time < prepareTime ? Time : Mathf.Max(0, Time - prepareTime);
                if (clip != null) clip.SampleAnimation(sampleRoot, Mathf.Min(t, clip.length));
            }
            foreach (var effect in effects)
            {
                if (effect.instance == null) continue;
                effect.instance.SetActive(Time >= effect.delay);
                if (Time < effect.delay) continue;
                foreach (var particle in effect.instance.GetComponentsInChildren<ParticleSystem>(true))
                    if (particle.transform.parent == null || particle.transform.parent.GetComponentInParent<ParticleSystem>() == null)
                        particle.Simulate(Time - effect.delay, true, true, true);
            }
        }

        public void Draw(Rect rect)
        {
            Sample();
            if (Event.current.type != EventType.Repaint) return;
            render.BeginPreview(rect, GUIStyle.none);
            render.camera.orthographicSize = Zoom;
            render.camera.transform.position = new Vector3(0, 1, -30);
            render.camera.transform.rotation = Quaternion.identity;
            render.Render(true);
            GUI.DrawTexture(rect, render.EndPreview(), ScaleMode.StretchToFill, false);
        }

        void Clear()
        {
            foreach (var instance in instances) if (instance != null) Object.DestroyImmediate(instance);
            instances.Clear(); effects.Clear(); actor = null; sampleRoot = null; vfxSpawnPoint = null;
            cues.Clear(); playedCues.Clear(); StopAudio();
            action = null; prepare = null; Playing = false;
        }
        public void Dispose() { EditorApplication.update -= Update; Clear(); render.Cleanup(); StopAudio(); }
        public static bool PlayAudio(AudioClip clip)
        {
            var method = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.AudioUtil")?.GetMethod("PlayPreviewClip",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null,
                new[] { typeof(AudioClip), typeof(int), typeof(bool) }, null);
            if (method == null || clip == null) return false;
            method.Invoke(null, new object[] { clip, 0, false });
            return true;
        }
        public static void StopAudio() => typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.AudioUtil")?
            .GetMethod("StopAllPreviewClips", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.Invoke(null, null);
    }
}
