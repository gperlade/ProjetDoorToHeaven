using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Objectives;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Repère au-dessus de chaque dalle des Anciens (étape 125) : « DALLE », ou « DALLE 1/2 » si elle est commencée. Hors de l'image, il reste au bord
    /// de l'écran, comme celui de l'objectif ; il disparaît une fois la dalle déchiffrée. Créé par ObjectiveHud.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SlabLabels : MonoBehaviour
    {
        private const int FontSize = 18;
        private const float ScreenMargin = 70f;
        private static readonly Color LabelColor = new Color(0.55f, 0.88f, 1f);

        private readonly List<Text> labels = new List<Text>();
        private StudyObjective study;
        private MissionController mission;
        private Camera mainCamera;

        internal IReadOnlyList<Text> Labels => labels;

        public static SlabLabels Create(Text marker, StudyObjective objective, MissionController missionController)
        {
            var root = new GameObject("SlabLabels", typeof(RectTransform));
            root.transform.SetParent(marker.transform.parent, false);
            root.transform.SetSiblingIndex(marker.transform.GetSiblingIndex()); // sous les panneaux
            var view = root.AddComponent<SlabLabels>();
            view.study = objective;
            view.mission = missionController;
            for (int i = 0; i < objective.Total; i++)
            {
                Text label = Instantiate(marker, root.transform);
                label.name = "SlabLabel_" + (i + 1);
                label.gameObject.SetActive(true);
                label.fontSize = FontSize;
                label.color = LabelColor;
                label.raycastTarget = false;
                view.labels.Add(label);
            }
            objective.Changed += view.Refresh;
            view.Refresh();
            return view;
        }

        private void OnDestroy()
        {
            if (study != null)
            {
                study.Changed -= Refresh;
            }
        }

        private void Refresh()
        {
            for (int i = 0; i < labels.Count; i++)
            {
                string text = study.GetMarker(i);
                labels[i].enabled = text.Length > 0;
                labels[i].text = text + "\n▼";
            }
        }

        private void LateUpdate()
        {
            if (mission != null && mission.Outcome != MissionOutcome.InProgress)
            {
                gameObject.SetActive(false); // écran de fin
                return;
            }
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }
            for (int i = 0; mainCamera != null && study != null && i < labels.Count; i++)
            {
                if (labels[i].enabled)
                {
                    Vector3 screen = mainCamera.WorldToScreenPoint(study.GetMarkerPosition(i));
                    Vector2 place = ObjectiveHud.ClampToScreen(screen, Screen.width, Screen.height, ScreenMargin);
                    labels[i].rectTransform.position = new Vector3(place.x, place.y, 0f);
                }
            }
        }
    }
}
