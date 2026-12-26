using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Bouton « changer d'arme » (étape 82), juste au-dessus du panneau du soldat sélectionné : il montre l'arme qui n'est pas en main,
    /// ses munitions et la touche. Caché pour un soldat sans seconde arme, grisé quand il ne peut pas en changer. Créé par TacticalHud.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SidearmHud : MonoBehaviour
    {
        private const float Height = 44f;
        private const float Gap = 8f;
        private const int FontSize = 20;
        private static readonly Color ButtonColor = new Color(0.16f, 0.20f, 0.27f, 0.92f);

        private SidearmController controller;
        private UnitSelectionController selection;
        private Button button;
        private Text label;
        // Ce que le texte montre : il n'est refait que si l'une de ces valeurs change.
        private WeaponData shownWeapon;
        private int shownRounds;
        private int shownMagazine;

        internal Button Button => button;

        /// <summary>Crée le bouton, copie d'un bouton existant (même police, mêmes couleurs de survol), sur la largeur du panneau.</summary>
        public static SidearmHud Create(RectTransform unitPanel, Button model, UnitSelectionController unitSelection)
        {
            Button copy = Instantiate(model, unitPanel.parent);
            copy.name = "SidearmButton";
            copy.transform.SetSiblingIndex(unitPanel.GetSiblingIndex() + 1);
            copy.onClick = new Button.ButtonClickedEvent();
            foreach (KeyLabel key in copy.GetComponentsInChildren<KeyLabel>(true))
            {
                DestroyImmediate(key); // sinon il remettrait le texte du bouton copié
            }
            var rect = (RectTransform)copy.transform;
            rect.anchorMin = unitPanel.anchorMin;
            rect.anchorMax = unitPanel.anchorMax;
            rect.pivot = unitPanel.pivot;
            rect.sizeDelta = new Vector2(unitPanel.sizeDelta.x, Height);
            rect.anchoredPosition = unitPanel.anchoredPosition + new Vector2(0f, unitPanel.sizeDelta.y + Gap);
            if (copy.TryGetComponent(out Image image))
            {
                image.color = ButtonColor;
            }
            var hud = unitPanel.parent.gameObject.AddComponent<SidearmHud>();
            hud.button = copy;
            hud.label = copy.GetComponentInChildren<Text>(true);
            hud.label.fontSize = FontSize;
            hud.label.fontStyle = FontStyle.Bold;
            hud.selection = unitSelection;
            copy.onClick.AddListener(hud.OnClicked);
            copy.gameObject.SetActive(false);
            return hud;
        }

        /// <summary>« PRENDRE : ZAT'NIK'TEL 3/3 (X) » ; « VIDE » à la place des munitions quand il n'y en a plus.</summary>
        public static string FormatLabel(string weaponName, int rounds, int magazine, bool infinite)
        {
            string ammo = infinite ? "∞" : rounds > 0 ? rounds + "/" + magazine : "<color=#FF7A5C>VIDE</color>";
            return ControlsCatalog.Format($"PRENDRE : {weaponName.ToUpperInvariant()}   {ammo}   <size=16>({{Tactical/SwapWeapon}})</size>");
        }

        private void OnEnable() => KeyBindings.Changed += ForgetText;

        private void OnDisable() => KeyBindings.Changed -= ForgetText;

        /// <summary>Touche changée dans les options : le texte est refait à l'image suivante.</summary>
        private void ForgetText() => shownWeapon = null;

        private void Update()
        {
            if (controller == null)
            {
                controller = selection != null ? selection.GetComponent<SidearmController>() : null; // ajouté par MissionMapBuilder
            }
            UnitSidearm sidearm = controller != null ? controller.Selected : null;
            bool visible = sidearm != null && sidearm.Stowed != null;
            if (button.gameObject.activeSelf != visible)
            {
                button.gameObject.SetActive(visible);
            }
            if (!visible)
            {
                return;
            }
            if (sidearm.Stowed != shownWeapon || sidearm.StowedRounds != shownRounds || sidearm.StowedMagazine != shownMagazine)
            {
                shownWeapon = sidearm.Stowed;
                shownRounds = sidearm.StowedRounds;
                shownMagazine = sidearm.StowedMagazine;
                label.text = FormatLabel(shownWeapon.DisplayName, shownRounds, shownMagazine, sidearm.IsStowedInfinite);
            }
            bool interactable = controller.CanSwap;
            if (button.interactable != interactable)
            {
                button.interactable = interactable;
            }
        }

        private void OnClicked()
        {
            controller.TrySwap();
            // Sinon la touche Entrée (« Submit » de l'interface) cliquerait à nouveau sur le bouton.
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }
    }
}
