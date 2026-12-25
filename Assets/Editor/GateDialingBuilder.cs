using DoorToHeaven.Campaign;
using DoorToHeaven.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Outil d'éditeur (étape 53) : construit l'écran de composition de la porte de la scène Base (anneaux, 39 symboles, chevrons,
    /// vortex, surface bleue), uniquement avec des formes dessinées par le code.
    /// </summary>
    internal static class GateDialingBuilder
    {
        private const float GateSize = 780f;
        private const int ChevronCount = 9;
        /// <summary>Chevrons dans l'ordre du verrouillage : trois à droite, trois à gauche, celui du haut en dernier (les deux du bas ne servent pas).</summary>
        private static readonly int[] LockOrder = { 1, 2, 3, 6, 7, 8, 0 };

        private static readonly Color GlyphColor = new Color(0.72f, 0.86f, 1f, 1f);
        private static readonly Color MetalLight = new Color(0.36f, 0.39f, 0.43f, 1f);
        private static readonly Color MetalDark = new Color(0.17f, 0.19f, 0.22f, 1f);

        internal static GateDialingHud BuildWindow(Transform root, int uiLayer, Font font)
        {
            var window = new GameObject("GateDialingPanel", typeof(RectTransform)) { layer = uiLayer };
            var windowRect = (RectTransform)window.transform;
            windowRect.SetParent(root, false);
            CombatTestSceneBuilder.StretchInParent(windowRect, Vector2.zero, Vector2.zero);
            window.AddComponent<Image>().color = new Color(0.015f, 0.02f, 0.035f, 1f); // opaque : capte aussi les clics

            RectTransform gate = CreateCentered("Gate", windowRect, uiLayer, GateSize);
            gate.anchoredPosition = new Vector2(0f, 72f);

            // Du fond vers l'avant : passage ouvert, anneaux, symboles, chevrons, vortex.
            RingGraphic horizon = CreateRing("Horizon", gate, uiLayer, GateSize * 0.74f, 0f, 1f, new Color(0.62f, 0.86f, 1f, 1f), new Color(0.08f, 0.30f, 0.72f, 1f));
            var ripples = new RingGraphic[4];
            for (int i = 0; i < ripples.Length; i++)
            {
                ripples[i] = CreateRing("Ripple" + (i + 1), gate, uiLayer, GateSize * 0.72f, 0.86f, 1f, new Color(1f, 1f, 1f, 0f), Color.white);
            }
            CreateRing("OuterRing", gate, uiLayer, GateSize, 0.90f, 1f, MetalLight, MetalDark);
            RingGraphic symbols = CreateRing("SymbolRing", gate, uiLayer, GateSize, 0.755f, 0.89f, MetalDark, new Color(0.24f, 0.26f, 0.30f, 1f));
            CreateRing("InnerRing", gate, uiLayer, GateSize, 0.72f, 0.75f, MetalDark, MetalLight);
            const float glyphRadius = GateSize * 0.5f * 0.822f;
            for (int glyph = 1; glyph <= GateGlyphs.Count; glyph++)
            {
                float angle = GateDialingTimeline.GetGlyphAngle(glyph);
                GlyphIcon icon = CreateGlyphIcon("Symbol" + glyph, symbols.rectTransform, uiLayer, GlyphColor);
                PlaceOnCircle(icon.rectTransform, angle, glyphRadius, new Vector2(46f, 46f));
                icon.SetGlyph(glyph);
            }

            var chevrons = new ChevronGraphic[LockOrder.Length];
            for (int i = 0; i < ChevronCount; i++)
            {
                var chevronObject = new GameObject("Chevron" + (i + 1), typeof(RectTransform)) { layer = uiLayer };
                chevronObject.transform.SetParent(gate, false);
                ChevronGraphic chevron = chevronObject.AddComponent<ChevronGraphic>();
                chevron.color = new Color(0.33f, 0.22f, 0.16f, 1f);
                chevron.raycastTarget = false;
                PlaceOnCircle(chevron.rectTransform, i * 360f / ChevronCount, GateSize * 0.5f * 0.955f, new Vector2(74f, 62f));
                int order = System.Array.IndexOf(LockOrder, i);
                if (order >= 0)
                {
                    chevrons[order] = chevron;
                }
            }

            GlyphIcon current = CreateGlyphIcon("CurrentGlyph", gate, uiLayer, GlyphColor);
            current.rectTransform.sizeDelta = new Vector2(260f, 260f);
            RingGraphic vortex = CreateRing("Vortex", gate, uiLayer, GateSize * 1.05f, 0f, 1f, Color.white, new Color(0.35f, 0.68f, 1f, 0.75f), 0.28f);

            Text title = CombatTestSceneBuilder.CreateUiText("GateDialingTitle", windowRect, uiLayer, font, 34, FontStyle.Bold, TextAnchor.UpperLeft, string.Empty);
            CombatTestSceneBuilder.StretchInParent(title.rectTransform, new Vector2(48f, 0f), new Vector2(-48f, -36f));
            Text hint = CombatTestSceneBuilder.CreateUiText("GateDialingHint", windowRect, uiLayer, font, 20, FontStyle.Normal, TextAnchor.LowerRight,
                "Clic ou Espace : passer");
            hint.color = new Color(1f, 1f, 1f, 0.45f);
            CombatTestSceneBuilder.StretchInParent(hint.rectTransform, new Vector2(48f, 30f), new Vector2(-48f, -36f));
            Text status = CombatTestSceneBuilder.CreateUiText("GateDialingStatus", windowRect, uiLayer, font, 30, FontStyle.Bold, TextAnchor.LowerCenter, string.Empty);
            CombatTestSceneBuilder.StretchInParent(status.rectTransform, new Vector2(48f, 136f), new Vector2(-48f, 0f));

            // En bas : l'adresse, symbole après symbole.
            const float cell = 88f;
            const float spacing = 12f;
            var sequence = new GlyphIcon[GateGlyphs.AddressLength + 1];
            for (int i = 0; i < sequence.Length; i++)
            {
                bool origin = i == sequence.Length - 1;
                RectTransform box = CombatTestSceneBuilder.CreateUiPanel("DialedGlyph" + (i + 1), windowRect, uiLayer, new Vector2(0.5f, 0f),
                    new Vector2((i - (sequence.Length - 1) * 0.5f) * (cell + spacing), 32f), new Vector2(cell, cell),
                    origin ? new Color(0.30f, 0.22f, 0.06f, 0.95f) : new Color(0.08f, 0.10f, 0.13f, 0.95f));
                sequence[i] = CreateGlyphIcon("GlyphIcon", box, uiLayer, GlyphColor);
                CombatTestSceneBuilder.StretchInParent(sequence[i].rectTransform, Vector2.zero, Vector2.zero);
            }

            window.SetActive(false);
            GateDialingHud hud = root.gameObject.AddComponent<GateDialingHud>();
            hud.Configure(window, title, status, symbols.rectTransform, chevrons, current, sequence, vortex, horizon, ripples);
            return hud;
        }

        /// <summary>Symbole de la porte, centré dans son parent (aussi utilisé par la fenêtre PORTE DES ÉTOILES).</summary>
        internal static GlyphIcon CreateGlyphIcon(string objectName, Transform parent, int uiLayer, Color color)
        {
            var iconObject = new GameObject(objectName, typeof(RectTransform)) { layer = uiLayer };
            iconObject.transform.SetParent(parent, false);
            GlyphIcon icon = iconObject.AddComponent<GlyphIcon>();
            icon.color = color;
            icon.raycastTarget = false;
            return icon;
        }

        private static RingGraphic CreateRing(string objectName, Transform parent, int uiLayer, float size, float inner, float outer,
            Color inside, Color outside, float roughness = 0f)
        {
            RectTransform rect = CreateCentered(objectName, parent, uiLayer, size);
            RingGraphic ring = rect.gameObject.AddComponent<RingGraphic>();
            ring.raycastTarget = false;
            ring.Configure(inner, outer, inside, outside, roughness);
            return ring;
        }

        private static RectTransform CreateCentered(string objectName, Transform parent, int uiLayer, float size)
        {
            var created = new GameObject(objectName, typeof(RectTransform)) { layer = uiLayer };
            var rect = (RectTransform)created.transform;
            rect.SetParent(parent, false);
            rect.sizeDelta = new Vector2(size, size);
            return rect;
        }

        /// <summary>Pose un élément sur le cercle, le bas tourné vers le centre. angle : depuis le haut, dans le sens des aiguilles d'une montre.</summary>
        private static void PlaceOnCircle(RectTransform rect, float angle, float radius, Vector2 size)
        {
            float radians = angle * Mathf.Deg2Rad;
            rect.sizeDelta = size;
            rect.anchoredPosition = new Vector2(Mathf.Sin(radians), Mathf.Cos(radians)) * radius;
            rect.localRotation = Quaternion.Euler(0f, 0f, -angle);
        }
    }
}
