using System.Collections.Generic;
using DoorToHeaven.Objectives;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Repère au-dessus de chaque villageois à sauver (étape 105). S'il n'y en a aucun à l'image, celui du plus proche de la caméra reste au bord de
    /// l'écran : le joueur sait toujours de quel côté aller. Créé par ObjectiveHud, à partir du repère de l'objectif.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VillagerLabels : MonoBehaviour
    {
        public const string LabelText = "VILLAGEOIS\n▼";
        private const int FontSize = 16;
        private const float LabelHeight = 2.1f;
        private const float ScreenMargin = 70f;
        private static readonly Color LabelColor = new Color(0.62f, 1f, 0.66f);

        private readonly List<Text> labels = new List<Text>();
        private EvacuationObjective evacuation;
        private Camera mainCamera;

        public static VillagerLabels Create(Text marker, EvacuationObjective objective)
        {
            var root = new GameObject("VillagerLabels", typeof(RectTransform));
            root.transform.SetParent(marker.transform.parent, false);
            root.transform.SetSiblingIndex(marker.transform.GetSiblingIndex()); // sous les panneaux
            var view = root.AddComponent<VillagerLabels>();
            view.evacuation = objective;
            foreach (Villager villager in objective.Villagers)
            {
                Text label = Instantiate(marker, root.transform);
                label.name = "VillagerLabel_" + (view.labels.Count + 1);
                label.gameObject.SetActive(true);
                label.fontSize = FontSize;
                label.color = LabelColor;
                label.text = LabelText;
                label.raycastTarget = false;
                label.enabled = false;
                view.labels.Add(label);
            }
            return view;
        }

        private void LateUpdate()
        {
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }
            if (evacuation == null || mainCamera == null)
            {
                return;
            }
            int nearest = -1;
            float best = float.MaxValue;
            bool anyOnScreen = false;
            for (int i = 0; i < labels.Count; i++)
            {
                bool waiting = evacuation.Villagers[i].State == VillagerState.Waiting;
                Vector3 position = evacuation.Villagers[i].transform.position + Vector3.up * LabelHeight;
                Vector3 screen = mainCamera.WorldToScreenPoint(position);
                bool onScreen = waiting && screen.z > 0f && screen.x > 0f && screen.x < Screen.width && screen.y > 0f && screen.y < Screen.height;
                labels[i].enabled = onScreen;
                labels[i].rectTransform.position = new Vector3(screen.x, screen.y, 0f);
                anyOnScreen |= onScreen;
                float distance = (position - mainCamera.transform.position).sqrMagnitude;
                if (waiting && distance < best)
                {
                    best = distance;
                    nearest = i;
                }
            }
            if (!anyOnScreen && nearest >= 0)
            {
                Vector3 screen = mainCamera.WorldToScreenPoint(evacuation.Villagers[nearest].transform.position + Vector3.up * LabelHeight);
                Vector2 edge = ObjectiveHud.ClampToScreen(screen, Screen.width, Screen.height, ScreenMargin);
                labels[nearest].enabled = true;
                labels[nearest].rectTransform.position = new Vector3(edge.x, edge.y, 0f);
            }
        }
    }
}
