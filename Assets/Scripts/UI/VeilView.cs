using System.Collections.Generic;
using DoorToHeaven.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Aspect d'un soldat voilé (étape 118), provisoire et créé par le code : son modèle devient une silhouette bleutée transparente, et une
    /// étiquette donne les tours restants (« VOILÉ · 2 tours »). Créé par ObjectiveHud, à partir d'un repère existant (même police).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VeilView : MonoBehaviour
    {
        private const int FontSize = 17;
        private const float LabelHeight = 2.9f;
        private static readonly Color VeilColor = new Color(0.45f, 0.82f, 1f, 0.3f);
        private static readonly Color LabelColor = new Color(0.6f, 0.9f, 1f);

        /// <summary>Un soldat voilé : ses vraies matières, à lui rendre à la fin.</summary>
        private sealed class Shown
        {
            public UnitVeil Veil;
            public Text Label;
            public readonly List<Renderer> Parts = new List<Renderer>();
            public readonly List<Material[]> Materials = new List<Material[]>();
        }

        private readonly List<Shown> shown = new List<Shown>();
        private Text model;
        private Material material;
        private Camera mainCamera;

        /// <summary>Nombre de soldats affichés voilés (utile pour les tests).</summary>
        public int ShownCount => shown.Count;

        public static VeilView Create(Text marker)
        {
            var root = new GameObject("VeilView", typeof(RectTransform));
            root.transform.SetParent(marker.transform.parent, false);
            root.transform.SetSiblingIndex(marker.transform.GetSiblingIndex()); // sous les panneaux
            var view = root.AddComponent<VeilView>();
            view.model = marker;
            foreach (UnitVeil veil in FindObjectsByType<UnitVeil>())
            {
                if (veil.IsActive)
                {
                    view.Show(veil); // mission reprise : voile déjà allumé
                }
            }
            return view;
        }

        /// <summary>« VOILÉ · 2 tours » (public pour les tests).</summary>
        public static string FormatLabel(int turnsLeft) => "VOILÉ · " + FieldDeviceRules.FormatTurns(turnsLeft);

        private void OnEnable() => UnitVeil.Switched += OnSwitched;

        private void OnDisable() => UnitVeil.Switched -= OnSwitched;

        private void OnDestroy()
        {
            while (shown.Count > 0)
            {
                Hide(shown[0]);
            }
            Destroy(material);
        }

        private void OnSwitched(UnitVeil veil, bool on)
        {
            Shown entry = shown.Find(existing => existing.Veil == veil);
            if (on && entry == null)
            {
                Show(veil);
            }
            else if (!on && entry != null)
            {
                Hide(entry);
            }
        }

        private void Show(UnitVeil veil)
        {
            if (material == null)
            {
                // Matériau transparent sans éclairage, toujours présent dans un jeu compilé (le même que l'hologramme).
                material = new Material(Shader.Find("Sprites/Default")) { name = "Veil", color = VeilColor };
            }
            var entry = new Shown { Veil = veil, Label = Instantiate(model, transform) };
            entry.Label.name = "VeilLabel";
            entry.Label.gameObject.SetActive(true);
            entry.Label.fontSize = FontSize;
            entry.Label.color = LabelColor;
            entry.Label.raycastTarget = false;

            // Le modèle et son arme sont sous l'Animator ; la barre de vie et les marqueurs, non.
            var body = veil.GetComponentInChildren<Animator>();
            foreach (Renderer part in body != null ? body.GetComponentsInChildren<Renderer>(true) : System.Array.Empty<Renderer>())
            {
                Material[] original = part.sharedMaterials;
                var veiled = new Material[original.Length];
                System.Array.Fill(veiled, material);
                entry.Parts.Add(part);
                entry.Materials.Add(original);
                part.sharedMaterials = veiled;
            }
            shown.Add(entry);
        }

        private void Hide(Shown entry)
        {
            for (int i = 0; i < entry.Parts.Count; i++)
            {
                if (entry.Parts[i] != null)
                {
                    entry.Parts[i].sharedMaterials = entry.Materials[i];
                }
            }
            if (entry.Label != null)
            {
                Destroy(entry.Label.gameObject);
            }
            shown.Remove(entry);
        }

        private void LateUpdate()
        {
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }
            for (int i = shown.Count - 1; i >= 0 && mainCamera != null; i--)
            {
                Shown entry = shown[i];
                if (entry.Veil == null || !TargetFinder.IsInPlay(entry.Veil.Unit))
                {
                    entry.Label.enabled = false; // rentré à la base
                    continue;
                }
                entry.Label.text = FormatLabel(entry.Veil.TurnsLeft);
                Vector3 screen = mainCamera.WorldToScreenPoint(entry.Veil.transform.position + Vector3.up * LabelHeight);
                entry.Label.enabled = screen.z > 0f;
                entry.Label.rectTransform.position = new Vector3(screen.x, screen.y, 0f);
            }
        }
    }
}
