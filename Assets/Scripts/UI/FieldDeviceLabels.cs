using System.Collections.Generic;
using DoorToHeaven.Combat;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Texte au-dessus de chaque objet posé (étape 90) : son nom et le nombre de tours restants (« FUMÉE · 2 tours »). Créé par ObjectiveHud,
    /// à partir d'un repère existant (même police, même contour).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FieldDeviceLabels : MonoBehaviour
    {
        private const int FontSize = 17;
        private const float LabelHeight = 2.3f;

        private readonly List<Text> labels = new List<Text>();
        private Text model;
        private FieldDevices devices;
        private Camera mainCamera;

        public static FieldDeviceLabels Create(Text marker, FieldDevices field)
        {
            var root = new GameObject("FieldDeviceLabels", typeof(RectTransform));
            root.transform.SetParent(marker.transform.parent, false);
            root.transform.SetSiblingIndex(marker.transform.GetSiblingIndex()); // sous les panneaux
            var view = root.AddComponent<FieldDeviceLabels>();
            view.model = marker;
            view.devices = field;
            field.Changed += view.Refresh;
            view.Refresh();
            return view;
        }

        private void OnDestroy()
        {
            if (devices != null)
            {
                devices.Changed -= Refresh;
            }
        }

        private void Refresh()
        {
            IReadOnlyList<FieldDevice> shown = devices.Devices;
            while (labels.Count < shown.Count)
            {
                Text label = Instantiate(model, transform);
                label.name = "FieldDeviceLabel_" + (labels.Count + 1);
                label.fontSize = FontSize;
                label.color = Color.white;
                label.raycastTarget = false;
                labels.Add(label);
            }
            for (int i = 0; i < labels.Count; i++)
            {
                labels[i].gameObject.SetActive(i < shown.Count);
                if (i < shown.Count)
                {
                    labels[i].text = FieldDeviceRules.FormatLabel(shown[i], devices.Turn);
                }
            }
            LateUpdate();
        }

        private void LateUpdate()
        {
            IReadOnlyList<FieldDevice> shown = devices.Devices;
            if (shown.Count == 0)
            {
                return;
            }
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }
            for (int i = 0; mainCamera != null && i < shown.Count && i < labels.Count; i++)
            {
                Vector3 screen = mainCamera.WorldToScreenPoint(devices.GetWorldPosition(shown[i]) + Vector3.up * LabelHeight);
                labels[i].enabled = screen.z > 0f;
                labels[i].rectTransform.position = new Vector3(screen.x, screen.y, 0f);
            }
        }
    }
}
