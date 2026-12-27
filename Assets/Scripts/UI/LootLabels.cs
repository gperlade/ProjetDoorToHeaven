using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Objectives;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Repère au-dessus de chaque butin (étape 167) : son contenu et les tours restants. Hors de l'image, il reste au bord de l'écran.
    /// Créé par ObjectiveHud.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LootLabels : MonoBehaviour
    {
        private const int FontSize = 17;
        private const float ScreenMargin = 70f;
        private static readonly Color LabelColor = new Color(1f, 0.86f, 0.42f);
        private static readonly Color LastTurnColor = new Color(1f, 0.6f, 0.3f);

        private readonly List<Text> labels = new List<Text>();
        private LootController loot;
        private MissionController mission;
        private Camera mainCamera;

        internal IReadOnlyList<Text> Labels => labels;

        public static LootLabels Create(Text marker, LootController controller, MissionController missionController)
        {
            var root = new GameObject("LootLabels", typeof(RectTransform));
            root.transform.SetParent(marker.transform.parent, false);
            root.transform.SetSiblingIndex(marker.transform.GetSiblingIndex()); // sous les panneaux
            var view = root.AddComponent<LootLabels>();
            view.loot = controller;
            view.mission = missionController;
            for (int i = 0; i < LootRules.MaxDrops; i++)
            {
                Text label = Instantiate(marker, root.transform);
                label.name = "LootLabel_" + (i + 1);
                label.gameObject.SetActive(true);
                label.fontSize = FontSize;
                label.raycastTarget = false;
                view.labels.Add(label);
            }
            controller.Changed += view.Refresh;
            view.Refresh();
            return view;
        }

        private void OnDestroy()
        {
            if (loot != null)
            {
                loot.Changed -= Refresh;
            }
        }

        private void Refresh()
        {
            for (int i = 0; i < labels.Count; i++)
            {
                LootDrop drop = i < loot.Drops.Count ? loot.Drops[i] : null;
                labels[i].enabled = drop != null && drop.IsAvailable;
                if (labels[i].enabled)
                {
                    int left = loot.GetTurnsLeft(drop);
                    labels[i].text = LootRules.FormatMarker(drop.Loot.Kind, left) + "\n▼";
                    labels[i].color = left <= 1 ? LastTurnColor : LabelColor;
                }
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
            for (int i = 0; mainCamera != null && loot != null && i < labels.Count; i++)
            {
                if (labels[i].enabled)
                {
                    Vector3 screen = mainCamera.WorldToScreenPoint(loot.GetMarkerPosition(loot.Drops[i]));
                    Vector2 place = ObjectiveHud.ClampToScreen(screen, Screen.width, Screen.height, ScreenMargin);
                    labels[i].rectTransform.position = new Vector3(place.x, place.y, 0f);
                }
            }
        }
    }
}
