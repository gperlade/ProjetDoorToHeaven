using DoorToHeaven.Objectives;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// « SE RENDRE ? 55 % » au-dessus de l'ennemi que le soldat sélectionné peut sommer (étape 139) : le bouton ne dit pas de qui il s'agit.
    /// Créé par ObjectiveHud, à partir d'un repère existant (même police, même contour).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SurrenderLabel : MonoBehaviour
    {
        private const int FontSize = 17;
        private const float LabelHeight = 2.75f; // au-dessus de la barre de vie

        private static readonly Color LabelColor = new Color(0.75f, 0.95f, 0.8f);

        private Text label;
        private InteractController interact;
        private Camera mainCamera;
        private int shownChance = -1;

        public static SurrenderLabel Create(Text marker, InteractController interactions)
        {
            Text text = Instantiate(marker, marker.transform.parent);
            text.name = "SurrenderLabel";
            text.transform.SetSiblingIndex(marker.transform.GetSiblingIndex()); // sous les panneaux
            text.fontSize = FontSize;
            text.color = LabelColor;
            text.raycastTarget = false;
            text.enabled = false;
            text.gameObject.SetActive(true);
            var view = text.gameObject.AddComponent<SurrenderLabel>();
            view.label = text;
            view.interact = interactions;
            return view;
        }

        /// <summary>Ennemi désigné en ce moment (null : aucun).</summary>
        internal Units.Unit Shown { get; private set; }

        private void LateUpdate()
        {
            var surrender = interact != null && interact.CanInteract ? interact.Available as SurrenderInteraction : null;
            Shown = surrender?.Target;
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
            }
            if (Shown == null || mainCamera == null)
            {
                label.enabled = false;
                return;
            }
            if (shownChance != surrender.Chance)
            {
                shownChance = surrender.Chance;
                label.text = $"SE RENDRE ? {shownChance} %";
            }
            Vector3 screen = mainCamera.WorldToScreenPoint(Shown.transform.position + Vector3.up * LabelHeight);
            label.enabled = screen.z > 0f;
            label.rectTransform.position = new Vector3(screen.x, screen.y, 0f);
        }
    }
}
