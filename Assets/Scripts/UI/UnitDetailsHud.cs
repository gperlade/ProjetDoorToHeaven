using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Fenêtre de détail du soldat sélectionné, placée sur le Canvas "TacticalHud" : F1 l'ouvre ou la ferme.
    /// Première version : elle n'affiche que le passif de la classe. Elle se ferme avec Échap ou quand la sélection change.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnitDetailsHud : MonoBehaviour
    {
        private const string LogPrefix = "[UnitDetailsHud] ";
        private const string ActionMapName = "Tactical";

        [Tooltip("Sélection des soldats. Si vide, elle est recherchée.")]
        [SerializeField] private UnitSelectionController selection;
        [SerializeField] private GameObject panel;
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text detailsLabel;

        private InputAction detailsAction;
        private InputAction cancelAction;
        private Unit shownUnit;

        /// <summary>Vrai quand la fenêtre est ouverte.</summary>
        public bool IsOpen => panel != null && panel.activeSelf;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(UnitSelectionController unitSelection, GameObject panelRoot, Text title, Text details)
        {
            selection = unitSelection;
            panel = panelRoot;
            titleLabel = title;
            detailsLabel = details;
        }

        /// <summary>Titre de la fenêtre (public pour les tests) : « ALPHA — SOLDAT ».</summary>
        public static string FormatTitle(string unitName, string className)
        {
            string title = string.IsNullOrEmpty(unitName) ? "SOLDAT" : unitName.ToUpperInvariant();
            if (!string.IsNullOrEmpty(className))
            {
                title += " — " + className.ToUpperInvariant();
            }
            return title;
        }

        /// <summary>Texte du passif (public pour les tests) : nom en gras puis description.</summary>
        public static string FormatDetails(PassiveData passive)
        {
            if (passive == null)
            {
                return "Passif : aucun";
            }
            string text = "Passif : <b>" + passive.DisplayName + "</b>";
            if (!string.IsNullOrEmpty(passive.Description))
            {
                text += "\n" + passive.Description;
            }
            return text;
        }

        /// <summary>Ouvre la fenêtre pour le soldat sélectionné, ou la ferme si elle est ouverte.</summary>
        public void Toggle()
        {
            if (IsOpen)
            {
                Close();
                return;
            }

            Unit unit = selection != null ? selection.SelectedUnit : null;
            if (unit == null || panel == null)
            {
                return;
            }

            shownUnit = unit;
            unit.TryGetComponent(out UnitClass unitClass);
            if (titleLabel != null)
            {
                titleLabel.text = FormatTitle(unit.DisplayName, unitClass != null ? unitClass.DisplayName : null);
            }
            if (detailsLabel != null)
            {
                detailsLabel.text = FormatDetails(PassiveRules.GetPassive(unit));
            }
            panel.SetActive(true);
        }

        /// <summary>Ferme la fenêtre.</summary>
        public void Close()
        {
            shownUnit = null;
            if (panel != null && panel.activeSelf)
            {
                panel.SetActive(false);
            }
        }

        private void Awake()
        {
            if (selection == null)
            {
                selection = FindAnyObjectByType<UnitSelectionController>();
            }
            if (panel != null)
            {
                panel.SetActive(false);
            }

            InputActionAsset actions = InputSystem.actions;
            InputActionMap map = actions != null ? actions.FindActionMap(ActionMapName) : null;
            detailsAction = map != null ? map.FindAction("UnitDetails") : null;
            cancelAction = map != null ? map.FindAction("Cancel") : null;
            if (detailsAction == null)
            {
                Debug.LogError(LogPrefix + $"Action \"{ActionMapName}/UnitDetails\" introuvable : la touche F1 ne fonctionnera pas.", this);
            }
        }

        private void Update()
        {
            if (detailsAction != null && detailsAction.WasPressedThisFrame())
            {
                Toggle();
                return;
            }
            if (!IsOpen)
            {
                return;
            }
            // Fermeture : Échap, ou changement de sélection (la fenêtre décrit un seul soldat).
            Unit selected = selection != null ? selection.SelectedUnit : null;
            if ((cancelAction != null && cancelAction.WasPressedThisFrame()) || selected != shownUnit)
            {
                Close();
            }
        }
    }
}
