using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Relic.Gameplay.Data
{
    /// <summary>
    /// SkillDescriptionFormatter가 생성한 effecticon 링크 위치에 상태 효과 아이콘을 표시합니다.
    /// Sprite는 공용 StatusEffectIconDatabase에서 자동으로 불러옵니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SkillEffectInlineIconRenderer : MonoBehaviour
    {
        private const string LinkPrefix = "effecticon:";
        private const float GlobalEffectIconScale = 1.6f;
        private TMP_Text targetText;
        private readonly List<Image> spawnedIcons = new();
        private string lastText = null;
        private bool refreshRequested;
        private bool underlineIcons;

        public void SetUnderlineIcons(bool enabled)
        {
            if (underlineIcons == enabled) return;
            underlineIcons = enabled;
            RequestRefresh();
        }

        public void Bind(TMP_Text text)
        {
            targetText = text;
            RequestRefresh();
        }

        public void RequestRefresh()
        {
            refreshRequested = true;
        }

        private void OnEnable()
        {
            refreshRequested = true;
        }

        private void OnDisable()
        {
            ClearIcons();
            lastText = null;
        }

        private void LateUpdate()
        {
            if (targetText == null)
                targetText = GetComponent<TMP_Text>();

            if (targetText == null)
                return;

            string current = targetText.text ?? string.Empty;
            if (!refreshRequested && string.Equals(lastText, current, StringComparison.Ordinal))
                return;

            refreshRequested = false;
            lastText = current;
            RebuildIcons();
        }

        private void RebuildIcons()
        {
            ClearIcons();

            if (targetText == null || string.IsNullOrEmpty(targetText.text) || !targetText.text.Contains(LinkPrefix))
                return;

            DataManager dataManager = DataManager.Instance;
            if (dataManager?.StatusEffectIconDatabase == null)
                return;

            LocaleTMPFontGuard.Prepare(targetText);
            targetText.ForceMeshUpdate();
            TMP_TextInfo textInfo = targetText.textInfo;
            if (textInfo == null || textInfo.linkCount <= 0)
                return;

            for (int i = 0; i < textInfo.linkCount; i++)
            {
                TMP_LinkInfo link = textInfo.linkInfo[i];
                string linkId = link.GetLinkID();
                if (string.IsNullOrWhiteSpace(linkId) || !linkId.StartsWith(LinkPrefix, StringComparison.Ordinal))
                    continue;

                string effectId = linkId.Substring(LinkPrefix.Length);
                if (string.IsNullOrWhiteSpace(effectId) ||
                    !dataManager.StatusEffectIconDatabase.TryGetIcon(effectId, out Sprite sprite) ||
                    sprite == null)
                    continue;

                int lastIndex = link.linkTextfirstCharacterIndex + link.linkTextLength - 1;
                if (lastIndex < 0 || lastIndex >= textInfo.characterCount)
                    continue;

                TMP_CharacterInfo character = textInfo.characterInfo[lastIndex];
                float height = Mathf.Max(1f, character.ascender - character.descender);
                float size = height * 0.9f * GlobalEffectIconScale;
                Vector3 position = new Vector3(
                    character.topRight.x + size * 0.58f,
                    (character.ascender + character.descender) * 0.5f,
                    0f);

                GameObject iconObject = new GameObject($"EffectIcon_{effectId}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                iconObject.transform.SetParent(targetText.rectTransform, false);

                RectTransform rect = iconObject.GetComponent<RectTransform>();
                rect.anchorMin = targetText.rectTransform.pivot;
                rect.anchorMax = targetText.rectTransform.pivot;
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(size, size);
                rect.localPosition = position;
                rect.localScale = Vector3.one;

                Image image = iconObject.GetComponent<Image>();
                image.sprite = sprite;
                image.preserveAspect = true;
                image.raycastTarget = false;
                spawnedIcons.Add(image);

            }
        }

        private void ClearIcons()
        {
            for (int i = spawnedIcons.Count - 1; i >= 0; i--)
            {
                Image image = spawnedIcons[i];
                if (image != null)
                    Destroy(image.gameObject);
            }
            spawnedIcons.Clear();
        }
    }

    internal static class EffectTextDimming
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Register()
        {
            TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(Apply);
            TMPro_EventManager.TEXT_CHANGED_EVENT.Add(Apply);
        }

        private static void Apply(UnityEngine.Object changed)
        {
            if (!(changed is TMP_Text text) || !text || !text.richText || text.overrideColorTags)
                return;

            // TMP color tags replace the base RGB. Treat normal #CCC and brighter as full strength.
            Color32 tint = text.color;
            if (tint.r >= 204 || tint.r != tint.g || tint.r != tint.b)
                return;

            TMP_TextInfo info = text.textInfo;
            if (info.characterCount == 0 || info.materialCount == 0)
                return;

            float factor = tint.r / 204f;
            bool dirty = false;
            int lastUnderline = -1;
            for (int i = 0; i < info.characterCount; i++)
            {
                ref TMP_CharacterInfo ch = ref info.characterInfo[i];
                if (!ch.isVisible || ch.elementType != TMP_TextElementType.Character)
                    continue;

                if (IsHighlight(ch.color))
                    dirty |= Dim(info.meshInfo[ch.materialReferenceIndex], ch.vertexIndex, 4, factor);

                if ((ch.style & FontStyles.Underline) != 0 && ch.underlineVertexIndex > lastUnderline &&
                    IsHighlight(ch.underlineColor))
                {
                    lastUnderline = ch.underlineVertexIndex;
                    dirty |= Dim(info.meshInfo[0], lastUnderline, 12, factor);
                }
            }

            // TMP fires TEXT_CHANGED after uploading the freshly generated mesh.
            if (dirty)
                text.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
        }

        private static bool IsHighlight(Color32 color)
        {
            int rgb = (color.r << 16) | (color.g << 8) | color.b;
            return rgb == 0x7295D6 || rgb == 0xD98A7E || rgb == 0xFFFFFF || rgb == 0xFFC978;
        }

        private static bool Dim(TMP_MeshInfo mesh, int start, int count, float factor)
        {
            if (start < 0 || start + count > mesh.vertexCount)
                return false;

            for (int i = start; i < start + count; i++)
            {
                ref Color32 color = ref mesh.colors32[i];
                color.r = (byte)Mathf.RoundToInt(color.r * factor);
                color.g = (byte)Mathf.RoundToInt(color.g * factor);
                color.b = (byte)Mathf.RoundToInt(color.b * factor);
            }
            return true;
        }
    }

    internal static class EffectLinkUnderline
    {
        private const float ThicknessScale = 0.6f;
        private const int UnderlineVertexCount = 12;

        internal static void Bind(TMP_Text text)
        {
            text.OnPreRenderText -= ThinUnderlines;
            text.OnPreRenderText += ThinUnderlines;
        }

        internal static void ThinUnderlines(TMP_TextInfo textInfo)
        {
            if (textInfo.linkCount == 0 || textInfo.materialCount == 0)
                return;

            // TMP appends three underline quads per segment to its primary material mesh.
            TMP_MeshInfo mesh = textInfo.meshInfo[0];
            int previousVertexIndex = -1;
            for (int i = 0; i < textInfo.linkCount; i++)
            {
                TMP_LinkInfo link = textInfo.linkInfo[i];
                string id = link.GetLinkID();
                if (!id.StartsWith("effecticon:", StringComparison.OrdinalIgnoreCase) &&
                    !id.StartsWith("gridicon:", StringComparison.OrdinalIgnoreCase))
                    continue;

                int start = link.linkTextfirstCharacterIndex;
                int end = Mathf.Min(start + link.linkTextLength, textInfo.characterCount);
                for (int characterIndex = start; characterIndex < end; characterIndex++)
                {
                    TMP_CharacterInfo character = textInfo.characterInfo[characterIndex];
                    if (!character.isVisible || (character.style & FontStyles.Underline) == 0)
                        continue;

                    int vertexIndex = character.underlineVertexIndex;
                    if (vertexIndex <= previousVertexIndex ||
                        vertexIndex + UnderlineVertexCount > mesh.vertexCount)
                        continue;

                    ThinSegment(mesh.vertices, vertexIndex);

                    previousVertexIndex = vertexIndex;
                }
            }
        }

        private static void ThinSegment(Vector3[] vertices, int vertexIndex)
        {
            float bottom = vertices[vertexIndex].y;
            float top = vertices[vertexIndex + 1].y;
            float center = (bottom + top) * 0.5f;

            for (int vertex = vertexIndex; vertex < vertexIndex + UnderlineVertexCount; vertex++)
                vertices[vertex].y = center + (vertices[vertex].y - center) * ThicknessScale;
        }
    }

    public static class SkillEffectInlineIconUtility
    {
        public static void SetText(TMP_Text target, string text) => SetTooltipTextWithoutIcons(target, text);

        public static void SetTooltipTextWithoutIcons(TMP_Text target, string text)
        {
            if (target == null)
                return;

            target.richText = true;
            string formatted = MonsterInfoSkillItemUI.FormatDetailForEffectHover(text);

            SkillEffectInlineIconRenderer renderer = target.GetComponent<SkillEffectInlineIconRenderer>();
            if (renderer != null)
                renderer.enabled = false; // OnDisable clears icons previously spawned.
            EffectLinkUnderline.Bind(target);
            LocaleTMPFontGuard.SetText(target, formatted);
        }
    }
}
