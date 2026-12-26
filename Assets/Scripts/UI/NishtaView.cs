using System.Collections.Generic;
using DoorToHeaven.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Étiquette violette au-dessus d'un soldat sous l'emprise du Nish'ta (étape 119) : « SOUS NISH'TA · 2 tours », le temps qu'il lui reste à
    /// jouer pour l'ennemi. Créé par ObjectiveHud, à partir d'un repère existant (même police).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NishtaView : MonoBehaviour
    {
        public static readonly Color LabelColor = new Color(0.86f, 0.62f, 1f);
        private const int FontSize = 17;
        private const float LabelHeight = 2.9f;

        private readonly Dictionary<UnitNishta, Text> labels = new Dictionary<UnitNishta, Text>();
        private Text model;
        private Camera mainCamera;

        /// <summary>Nombre d'étiquettes affichées (utile pour les tests).</summary>
        public int ShownCount => labels.Count;

        public static NishtaView Create(Text marker)
        {
            var root = new GameObject("NishtaView", typeof(RectTransform));
            root.transform.SetParent(marker.transform.parent, false);
            root.transform.SetSiblingIndex(marker.transform.GetSiblingIndex()); // sous les panneaux
            var view = root.AddComponent<NishtaView>();
            view.model = marker;
            foreach (UnitNishta state in FindObjectsByType<UnitNishta>())
            {
                if (state.IsActive)
                {
                    view.OnSwitched(state, true); // mission reprise
                }
            }
            return view;
        }

        /// <summary>« SOUS NISH'TA · 2 tours » (public pour les tests).</summary>
        public static string FormatLabel(int turnsLeft) => "SOUS NISH'TA · " + FieldDeviceRules.FormatTurns(turnsLeft);

        private void OnEnable() => UnitNishta.Switched += OnSwitched;

        private void OnDisable() => UnitNishta.Switched -= OnSwitched;

        private void OnSwitched(UnitNishta state, bool on)
        {
            if (!on)
            {
                if (labels.TryGetValue(state, out Text old))
                {
                    labels.Remove(state);
                    Destroy(old.gameObject);
                }
                return;
            }
            if (!labels.ContainsKey(state))
            {
                Text label = Instantiate(model, transform);
                label.name = "NishtaLabel";
                label.gameObject.SetActive(true);
                label.fontSize = FontSize;
                label.color = LabelColor;
                label.raycastTarget = false;
                labels.Add(state, label);
            }
        }

        private void LateUpdate()
        {
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }
            if (mainCamera == null)
            {
                return;
            }
            foreach (KeyValuePair<UnitNishta, Text> pair in labels)
            {
                pair.Value.text = FormatLabel(pair.Key.TurnsLeft);
                Vector3 screen = mainCamera.WorldToScreenPoint(pair.Key.transform.position + Vector3.up * LabelHeight);
                pair.Value.enabled = screen.z > 0f;
                pair.Value.rectTransform.position = new Vector3(screen.x, screen.y, 0f);
            }
        }
    }
}
