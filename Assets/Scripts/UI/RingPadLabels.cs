using DoorToHeaven.Maps;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Texte au-dessus des deux plateformes d'anneaux (étape 97) : « ANNEAUX », ou le nombre de tours avant de pouvoir s'en resservir. Créé
    /// par ObjectiveHud, à partir d'un repère existant (même police, même contour).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RingPadLabels : MonoBehaviour
    {
        private const int FontSize = 17;
        private const float LabelHeight = 1.1f;
        private static readonly Color LabelColor = new Color(1f, 0.82f, 0.45f);

        private readonly Text[] labels = new Text[2];
        private TransportRings rings;
        private Camera mainCamera;
        private int shownTurns = -1;

        public static RingPadLabels Create(Text marker, TransportRings transportRings)
        {
            var root = new GameObject("RingPadLabels", typeof(RectTransform));
            root.transform.SetParent(marker.transform.parent, false);
            root.transform.SetSiblingIndex(marker.transform.GetSiblingIndex()); // sous les panneaux
            var view = root.AddComponent<RingPadLabels>();
            view.rings = transportRings;
            for (int i = 0; i < view.labels.Length; i++)
            {
                Text label = Instantiate(marker, root.transform);
                label.name = "RingPadLabel_" + (i + 1);
                label.gameObject.SetActive(true);
                label.fontSize = FontSize;
                label.color = LabelColor;
                label.raycastTarget = false;
                label.enabled = false;
                view.labels[i] = label;
            }
            return view;
        }

        private void LateUpdate()
        {
            if (rings == null || !rings.IsSet)
            {
                return;
            }
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }
            bool changed = shownTurns != rings.TurnsLeft;
            shownTurns = rings.TurnsLeft;
            for (int i = 0; mainCamera != null && i < labels.Length; i++)
            {
                if (changed)
                {
                    labels[i].text = RingPadRules.FormatLabel(shownTurns);
                }
                Vector3 screen = mainCamera.WorldToScreenPoint(rings.GetWorldPosition(i) + Vector3.up * LabelHeight);
                labels[i].enabled = screen.z > 0f;
                labels[i].rectTransform.position = new Vector3(screen.x, screen.y, 0f);
            }
        }
    }
}
