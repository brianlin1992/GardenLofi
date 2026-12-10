using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UnityEngine.UI.Extensions
{
    [AddComponentMenu("UI/Effects/Extensions/Nicer Outline")]
    public class NicerOutline : BaseMeshEffect
    {
        [SerializeField]
        private Color m_EffectColor = new Color(0f, 0f, 0f, 0.5f);

        [Header("Outline")]
        [SerializeField]
        private Vector2 m_OutlineDistance = new Vector2(1f, -1f);

        [SerializeField]
        private bool m_Use8Direction = false;

        [Header("Shadow")]
        [SerializeField]
        private bool m_ShadowEnabled = false;

        [SerializeField]
        private Vector2 m_ShadowDistance = new Vector2(1f, -1f);

        [SerializeField]
        private bool m_UseGraphicAlpha = true;

        private readonly List<UIVertex> m_Verts = new List<UIVertex>(256);
        private readonly List<UIVertex> m_OriginalVerts = new List<UIVertex>(256);

        private Text m_Text;

        protected override void Awake()
        {
            base.Awake();
            m_Text = GetComponent<Text>();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            if (m_Text == null)
                m_Text = GetComponent<Text>();
        }

        private static Vector2 ClampDistance(Vector2 v)
        {
            v.x = Mathf.Clamp(v.x, -600f, 600f);
            v.y = Mathf.Clamp(v.y, -600f, 600f);
            return v;
        }

        private void AddCopies(
            List<UIVertex> source,
            List<UIVertex> target,
            Color32 color,
            float x,
            float y)
        {
            for (int i = 0; i < source.Count; i++)
            {
                var vt = source[i];

                var pos = vt.position;
                pos.x += x;
                pos.y += y;
                vt.position = pos;

                var c = color;
                if (m_UseGraphicAlpha)
                    c.a = (byte)((c.a * vt.color.a) / 255);

                vt.color = c;
                target.Add(vt);
            }
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive())
                return;

            m_Verts.Clear();
            m_OriginalVerts.Clear();

            vh.GetUIVertexStream(m_OriginalVerts);
            if (m_OriginalVerts.Count == 0)
                return;

            // Best Fit scaling
            float bestFit = 1f;
            if (m_Text != null && m_Text.resizeTextForBestFit)
            {
                bestFit =
                    (float)m_Text.cachedTextGenerator.fontSizeUsedForBestFit /
                    (m_Text.resizeTextMaxSize - 1);
            }

            Vector2 outline = ClampDistance(m_OutlineDistance) * bestFit;
            Vector2 shadow = ClampDistance(m_ShadowDistance) * bestFit;

            var color32 = (Color32)m_EffectColor;

            // --- Shadow (behind everything) ---
            if (m_ShadowEnabled)
            {
                AddCopies(m_OriginalVerts, m_Verts, color32, shadow.x, shadow.y);
            }

            // --- Outline ---
            AddCopies(m_OriginalVerts, m_Verts, color32, +outline.x, +outline.y);
            AddCopies(m_OriginalVerts, m_Verts, color32, +outline.x, -outline.y);
            AddCopies(m_OriginalVerts, m_Verts, color32, -outline.x, +outline.y);
            AddCopies(m_OriginalVerts, m_Verts, color32, -outline.x, -outline.y);

            if (m_Use8Direction)
            {
                AddCopies(m_OriginalVerts, m_Verts, color32, +outline.x, 0f);
                AddCopies(m_OriginalVerts, m_Verts, color32, -outline.x, 0f);
                AddCopies(m_OriginalVerts, m_Verts, color32, 0f, +outline.y);
                AddCopies(m_OriginalVerts, m_Verts, color32, 0f, -outline.y);
            }

            // --- Original on top ---
            m_Verts.AddRange(m_OriginalVerts);

            vh.Clear();
            vh.AddUIVertexTriangleStream(m_Verts);
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            m_OutlineDistance = ClampDistance(m_OutlineDistance);
            m_ShadowDistance = ClampDistance(m_ShadowDistance);
            base.OnValidate();
        }
#endif
    }
}
