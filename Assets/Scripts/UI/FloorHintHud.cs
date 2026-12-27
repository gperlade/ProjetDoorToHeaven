using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Petit texte sous la souris (étape 77) quand le soldat sélectionné peut aller aux deux étages du bâtiment survolé :
    /// il dit lequel est affiché, et comment passer à l'autre. Créé par ObjectiveHud quand la carte a des bâtiments.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FloorHintHud : MonoBehaviour
    {
        public const string RoofText = "TOIT\n<size=15>Alt gauche : intérieur</size>";
        public const string InteriorText = "INTÉRIEUR\n<size=15>Alt gauche : toit</size>";
        public const string UpperFloorText = "ÉTAGE\n<size=15>Alt gauche : rez-de-chaussée</size>";
        public const string GroundFloorText = "REZ-DE-CHAUSSÉE\n<size=15>Alt gauche : étage</size>";
        private const int FontSize = 18;
        private const float PointerGap = 46f;

        private RoofVisibilityController roofs;
        private Text label;

        /// <summary>Crée le texte, copie d'un repère existant (même police, même contour).</summary>
        public static FloorHintHud Create(Text model, RoofVisibilityController controller)
        {
            Text text = Instantiate(model, model.transform.parent);
            text.name = "FloorHint";
            text.transform.SetSiblingIndex(model.transform.GetSiblingIndex()); // sous les panneaux
            text.fontSize = FontSize;
            text.color = Color.white;
            text.raycastTarget = false;
            text.gameObject.SetActive(true);
            var hint = text.gameObject.AddComponent<FloorHintHud>();
            hint.roofs = controller;
            hint.label = text;
            text.enabled = false;
            return hint;
        }

        /// <summary>Texte à montrer : l'étage affiché, et l'autre tant qu'Alt gauche n'est pas déjà enfoncé.</summary>
        public static string GetText(bool roofHidden, bool otherFloor, bool hasUpperFloor = false)
        {
            if (hasUpperFloor) // étape 146
            {
                return otherFloor ? (roofHidden ? "REZ-DE-CHAUSSÉE" : "ÉTAGE") : roofHidden ? GroundFloorText : UpperFloorText;
            }
            if (otherFloor)
            {
                return roofHidden ? "INTÉRIEUR" : "TOIT";
            }
            return roofHidden ? InteriorText : RoofText;
        }

        // Après RoofVisibilityController : le texte suit l'étage affiché à cette image ou à la précédente.
        private void LateUpdate()
        {
            bool visible = roofs != null && roofs.Hovered != null && roofs.HasFloorChoice && Mouse.current != null;
            if (label.enabled != visible)
            {
                label.enabled = visible;
            }
            if (!visible)
            {
                return;
            }
            string text = GetText(roofs.Hovered.IsHidden, roofs.ShowsOtherFloor, roofs.Hovered.Above != null);
            if (label.text != text)
            {
                label.text = text;
            }
            Vector2 pointer = Mouse.current.position.ReadValue();
            transform.position = new Vector3(pointer.x, pointer.y - PointerGap, 0f);
        }
    }
}
