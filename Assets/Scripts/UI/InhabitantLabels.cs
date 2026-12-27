using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Objectives;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Repère au-dessus de chaque habitant trouvé et à qui personne n'a encore parlé (étape 149). Rien pour ceux qui restent cachés, et rien au bord de
    /// l'écran : ce n'est pas un objectif. Créé par ObjectiveHud, à partir du repère de l'objectif.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InhabitantLabels : MonoBehaviour
    {
        private const int FontSize = 16;
        private const float LabelHeight = 2.1f;
        private static readonly Color LabelColor = new Color(0.62f, 1f, 0.66f);

        private readonly List<Text> labels = new List<Text>();
        private InhabitantController inhabitants;
        private MissionController mission;
        private Camera mainCamera;

        internal IReadOnlyList<Text> Labels => labels;

        public static InhabitantLabels Create(Text marker, InhabitantController controller, MissionController missionController)
        {
            var root = new GameObject("InhabitantLabels", typeof(RectTransform));
            root.transform.SetParent(marker.transform.parent, false);
            root.transform.SetSiblingIndex(marker.transform.GetSiblingIndex()); // sous les panneaux
            var view = root.AddComponent<InhabitantLabels>();
            view.inhabitants = controller;
            view.mission = missionController;
            for (int i = 0; i < controller.People.Count; i++)
            {
                Text label = Instantiate(marker, root.transform);
                label.name = "InhabitantLabel_" + (i + 1);
                label.gameObject.SetActive(true);
                label.fontSize = FontSize;
                label.color = LabelColor;
                label.text = (controller.AreMiners ? "MINEUR" : "HABITANT") + "\n▼";
                label.raycastTarget = false;
                label.enabled = false;
                view.labels.Add(label);
            }
            return view;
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
            for (int i = 0; mainCamera != null && inhabitants != null && i < labels.Count; i++)
            {
                Villager person = inhabitants.People[i];
                Vector3 screen = mainCamera.WorldToScreenPoint(person.transform.position + Vector3.up * LabelHeight);
                labels[i].enabled = InhabitantController.IsWaiting(person) && screen.z > 0f;
                if (labels[i].enabled)
                {
                    labels[i].rectTransform.position = new Vector3(screen.x, screen.y, 0f);
                }
            }
        }
    }
}
