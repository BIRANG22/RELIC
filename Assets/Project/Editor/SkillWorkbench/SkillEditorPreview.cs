using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Relic.Editor.SkillWorkbench
{
    // No gameplay component is enabled in the preview objects.
    // 에디터 미리보기 전용 씬(PreviewRenderUtility)에서는 파티클(메시·투명)이 제대로 그려지지 않아,
    // 현재 열린 씬의 먼 위치에 숨김 객체(저장 안 됨)로 생성하고, 전용 레이어만 보는 숨김 카메라로 그립니다.
    public sealed class SkillEditorPreview : IDisposable
    {
        const int PreviewLayer = 31;
        static readonly Vector3 PreviewOrigin = new Vector3(50000f, 50000f, 0f);
        const float PreviewCameraPitch = 20f;
        const float PreviewCameraDistance = 30f;
        static readonly Vector3 PreviewCameraTarget = new Vector3(0f, 1f, 0f);
        static readonly Color PreviewBackground = new Color(.13f, .14f, .16f);

        readonly List<GameObject> instances = new();
        readonly List<(GameObject instance, float delay)> effects = new();
        readonly List<VfxSoundCue> cues = new();
        readonly HashSet<int> playedCues = new();
        float cueLoopDuration = 2f;
        // 사운드 항목(큐)을 볼륨·피치·반복 설정 그대로 재생하기 위한 숨김 오디오 소스입니다.
        static readonly List<(AudioSource source, double stopAt)> cueSources = new();
        Camera camera;
        readonly List<Light> lights = new();
        RenderTexture target;
        GameObject actor;
        GameObject sampleRoot;
        Transform vfxSpawnPoint;
        AnimationClip action;
        AnimationClip prepare;
        float prepareTime;
        public float Time;
        // 미리보기 길이는 스킬/VFX 모두 2초로 고정합니다. 더 긴 연출은 2초에서 잘리고 처음으로 돌아갑니다.
        public const float PreviewFixedDuration = 2f;
        public float Duration = PreviewFixedDuration;
        public float Speed = 1;
        public float Zoom = 5;
        public bool Playing;
        public bool Loop = true;
        double lastUpdate;
        public string Label;

        public SkillEditorPreview()
        {
            EditorApplication.update += Update;
        }

        void EnsureCamera()
        {
            if (camera != null) return;
            var go = new GameObject("SkillWorkbenchPreviewCamera") { hideFlags = HideFlags.HideAndDontSave };
            go.layer = PreviewLayer;
            camera = go.AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.nearClipPlane = .01f;
            camera.farClipPlane = 1000;
            camera.backgroundColor = PreviewBackground;
            camera.clearFlags = CameraClearFlags.SolidColor;
            // 2D 렌더러는 카메라 Culling Mask에 들어 있는 레이어의 2D 라이트만 적용합니다.
            // 씬의 Global Light 2D(보통 Default 레이어)가 미리보기 캐릭터에도 비치도록 Default 레이어를 함께 넣습니다.
            // 미리보기 위치(50000, 50000) 근처에는 씬 오브젝트가 없어 다른 물체가 찍히지 않습니다.
            camera.cullingMask = (1 << PreviewLayer) | (1 << 0);
            ConfigureUniversalCamera(camera);

            lights.Clear();
            lights.Add(CreateLight("SkillWorkbenchPreviewLight0", 1.2f, Quaternion.Euler(50f, -30f, 0f)));
            lights.Add(CreateLight("SkillWorkbenchPreviewLight1", .8f, Quaternion.Euler(340f, 218f, 177f)));
        }

        static Light CreateLight(string name, float intensity, Quaternion rotation)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            go.layer = PreviewLayer;
            go.transform.rotation = rotation;
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = intensity;
            light.cullingMask = 1 << PreviewLayer;
            light.shadows = LightShadows.None;
            return light;
        }

        // 후처리는 끄고, 렌더러는 게임과 같은 기본 렌더러(2D_Renderer_Renderer)를 씁니다.
        // 프로젝트 VFX 셰이더 다수가 2D 렌더러 전용 패스(Universal2D)만 있어서, 다른 렌더러에서는 그려지지 않습니다.
        static void ConfigureUniversalCamera(Camera cam)
        {
            Type dataType = FindType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData");
            if (dataType == null) return;
            var data = cam.GetComponent(dataType) ?? cam.gameObject.AddComponent(dataType);
            dataType.GetProperty("renderPostProcessing")?.SetValue(data, false);
            dataType.GetMethod("SetRenderer")?.Invoke(data, new object[] { -1 });
        }

        static Type FindType(string fullName)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                var type = assembly.GetType(fullName);
                if (type != null) return type;
            }
            return null;
        }

        static void SetLayerRecursively(GameObject go, int layer)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        GameObject Spawn(GameObject prefab, Transform parent = null)
        {
            if (prefab == null) return null;
            GameObject previewRoot = parent != null ? parent.root.gameObject :
                new GameObject("PreviewInactiveRoot") { hideFlags = HideFlags.HideAndDontSave };
            bool wasActive = previewRoot.activeSelf;
            previewRoot.SetActive(false);
            if (parent == null)
            {
                previewRoot.transform.position = PreviewOrigin;
                previewRoot.layer = PreviewLayer;
                instances.Add(previewRoot);
            }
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
            SetLayerRecursively(instance, PreviewLayer);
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
                Duration = PreviewFixedDuration; Label = vfx.name; return;
            }
            action = clip != null ? clip : resolver.ActionClip;
            prepare = clip != null ? null : resolver.PrepareClip;
            prepareTime = clip != null ? 0 : resolver.PrepareDuration;
            if (clip == null)
            {
                cues.AddRange(resolver.SoundCues);
                cueLoopDuration = Mathf.Max(.01f, resolver.SkillLoopDuration);
                foreach (var prefab in resolver.PrepareVfx.Distinct()) effects.Add((Spawn(resolver.Workspace.Current(prefab) as GameObject ?? prefab, vfxSpawnPoint), 0));
                foreach (var prefab in resolver.ActionVfx.Distinct()) effects.Add((Spawn(resolver.Workspace.Current(prefab) as GameObject ?? prefab, vfxSpawnPoint), prepareTime));
            }
            Duration = PreviewFixedDuration;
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
                        PlayCue(cues[i], cueLoopDuration);
            }
            CleanupCueSources(now);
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
            if (Event.current.type != EventType.Repaint || rect.width < 2 || rect.height < 2) return;
            EnsureCamera();
            float scale = EditorGUIUtility.pixelsPerPoint;
            int width = Mathf.Max(2, Mathf.RoundToInt(rect.width * scale));
            int height = Mathf.Max(2, Mathf.RoundToInt(rect.height * scale));
            if (target == null || target.width != width || target.height != height)
            {
                if (target != null) { target.Release(); Object.DestroyImmediate(target); }
                target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave };
            }
            Quaternion pitch = Quaternion.Euler(PreviewCameraPitch, 0f, 0f);
            camera.orthographicSize = Zoom;
            camera.aspect = (float)width / height;
            camera.transform.rotation = pitch;
            // X 20° 내려다보는 각도로, 거리 30을 유지하며 (0, 1, 0)을 화면 가운데에 둡니다.
            camera.transform.position = PreviewOrigin + PreviewCameraTarget - pitch * Vector3.forward * PreviewCameraDistance;
            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = null;
            GUI.DrawTexture(rect, target, ScaleMode.StretchToFill, false);
        }

        void Clear()
        {
            foreach (var instance in instances) if (instance != null) Object.DestroyImmediate(instance);
            instances.Clear(); effects.Clear(); actor = null; sampleRoot = null; vfxSpawnPoint = null;
            cues.Clear(); playedCues.Clear(); StopAudio();
            action = null; prepare = null; Playing = false;
        }

        public void Dispose()
        {
            EditorApplication.update -= Update;
            Clear();
            if (camera != null) Object.DestroyImmediate(camera.gameObject);
            camera = null;
            foreach (var light in lights) if (light != null) Object.DestroyImmediate(light.gameObject);
            lights.Clear();
            if (target != null) { target.Release(); Object.DestroyImmediate(target); target = null; }
            StopAudio();
        }

        public static bool PlayAudio(AudioClip clip)
        {
            var method = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.AudioUtil")?.GetMethod("PlayPreviewClip",
                BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null,
                new[] { typeof(AudioClip), typeof(int), typeof(bool) }, null);
            if (method == null || clip == null) return false;
            method.Invoke(null, new object[] { clip, 0, false });
            return true;
        }
        public static void StopAudio()
        {
            typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.AudioUtil")?
                .GetMethod("StopAllPreviewClips", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.Invoke(null, null);
            foreach (var entry in cueSources)
                if (entry.source != null) Object.DestroyImmediate(entry.source.gameObject);
            cueSources.Clear();
        }

        // 게임(AudioManager.PlayVfxSfxCue)과 같은 볼륨·피치(랜덤 피치 포함)·반복 설정으로 재생합니다. 공간감은 미리보기에서 쓰지 않습니다.
        public static bool PlayCue(VfxSoundCue cue, float loopDuration)
        {
            if (cue == null || cue.clip == null) return false;
            var go = new GameObject("SkillWorkbenchPreviewAudio") { hideFlags = HideFlags.HideAndDontSave };
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.clip = cue.clip;
            source.volume = Mathf.Clamp01(cue.volume);
            source.pitch = cue.GetPlaybackPitch();
            source.loop = cue.loop;
            source.Play();
            float pitch = Mathf.Max(.01f, Mathf.Abs(source.pitch));
            double length = cue.loop ? Mathf.Max(.01f, loopDuration) : cue.clip.length / pitch + .1f;
            cueSources.Add((source, EditorApplication.timeSinceStartup + length));
            return true;
        }

        static void CleanupCueSources(double now)
        {
            for (int i = cueSources.Count - 1; i >= 0; i--)
            {
                var entry = cueSources[i];
                if (entry.source != null && now < entry.stopAt) continue;
                if (entry.source != null) Object.DestroyImmediate(entry.source.gameObject);
                cueSources.RemoveAt(i);
            }
        }
    }
}
