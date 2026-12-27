using DoorToHeaven.AI;
using DoorToHeaven.Core;
using DoorToHeaven.Objectives;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Bouton de l'appui aérien (étape 140), à droite de « Vigilance pour tous » : F-302 prêt, en route, ou rentré. Pendant la visée, un texte rappelle
    /// les commandes et compte ceux qui se trouvent dans la bande. Créé par SquadOrdersHud, seulement si la mission a un F-302.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AirSupportHud : MonoBehaviour
    {
        private const string ReadyText = "APPUI F-302\n<size=13>({Tactical/AirSupport})</size>";
        private const string AimingText = "APPUI F-302\n<size=13>({Tactical/AirSupport}) : tourner</size>";
        private const string CalledText = "F-302 EN ROUTE\n<size=13>à la fin du tour</size>";
        private const string DoneText = "F-302 RENTRÉ\n<size=13>une fois par mission</size>";
        private const string HintText = "{Tactical/Select} : désigner la bande.  {Tactical/AirSupport} : la tourner.  {Tactical/Cancel} : annuler.\n";
        private const string UnseenText = "<color=#FF7A5C>Ce soldat ne voit pas cet endroit.</color>";

        private static readonly Vector2 ButtonSize = new Vector2(150f, 46f);
        private static readonly Vector2 HintSize = new Vector2(560f, 58f);
        private static readonly Color ButtonColor = new Color(0.10f, 0.13f, 0.17f, 0.85f);
        private static readonly Color ActiveColor = new Color(0.62f, 0.45f, 0.1f, 0.95f);
        private static readonly Color HintColor = new Color(0.05f, 0.07f, 0.10f, 0.88f);

        private AirSupportController support;
        private Button button;
        private KeyLabel label;
        private RectTransform hint;
        private Text hintLabel;

        internal Button Button => button;
        internal string HintLabel => hint.gameObject.activeSelf ? hintLabel.text : string.Empty;

        /// <summary>neighbour : le bouton à la droite duquel il se place.</summary>
        public static AirSupportHud Create(RectTransform neighbour, Font font, AirSupportController controller)
        {
            RectTransform rect = RuntimeUi.CreatePanel("AirSupportButton", neighbour, new Vector2(1f, 0.5f), new Vector2(ButtonSize.x + 8f, 0f), ButtonSize, ButtonColor);
            var hud = rect.gameObject.AddComponent<AirSupportHud>();
            hud.support = controller;
            hud.button = rect.gameObject.AddComponent<Button>();
            hud.button.targetGraphic = rect.GetComponent<Image>();
            Text text = RuntimeUi.CreateText("Label", rect, font, 17, FontStyle.Bold, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);
            text.lineSpacing = 0.9f;
            hud.label = text.gameObject.AddComponent<KeyLabel>();
            hud.button.onClick.AddListener(hud.OnClicked);

            hud.hint = RuntimeUi.CreatePanel("AirSupportHint", rect, new Vector2(0f, 0.5f), new Vector2(ButtonSize.x + 12f, 0f), HintSize, HintColor);
            hud.hint.GetComponent<Image>().raycastTarget = false;
            hud.hintLabel = RuntimeUi.CreateText("Text", hud.hint, font, 16, FontStyle.Normal, TextAnchor.MiddleLeft, new Vector2(14f, 0f), new Vector2(-8f, 0f));
            controller.Changed += hud.Refresh;
            hud.Refresh();
            return hud;
        }

        private void OnDestroy()
        {
            if (support != null)
            {
                support.Changed -= Refresh;
            }
        }

        private void OnClicked()
        {
            if (support.IsAiming)
            {
                support.Rotate();
            }
            else
            {
                support.TryStartAiming();
            }
            // Sinon la touche Entrée (« Submit » de l'interface) cliquerait à nouveau sur le bouton.
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        private void Update()
        {
            bool interactable = support.IsAiming || support.CanCall;
            if (button.interactable != interactable)
            {
                button.interactable = interactable;
            }
        }

        /// <summary>Des villageois ou des mineurs dans la bande : le tir les tuerait.</summary>
        private string FormatVillagers()
        {
            string warning = EvacuationObjective.FormatBlastWarning(FindAnyObjectByType<EvacuationObjective>(), support.TargetedCells)
                + InhabitantController.FormatBlastWarning(support.TargetedCells); // jamais les deux
            return warning.Length > 0 ? " " + warning : string.Empty;
        }

        private void Refresh()
        {
            label.Configure(support.IsAiming ? AimingText : support.Phase == AirSupportPhase.Called ? CalledText
                : support.Phase == AirSupportPhase.Done ? DoneText : ReadyText);
            button.targetGraphic.color = support.IsAiming || support.Phase == AirSupportPhase.Called ? ActiveColor : ButtonColor;
            hint.gameObject.SetActive(support.IsAiming);
            if (support.IsAiming)
            {
                hintLabel.text = ControlsCatalog.Format(HintText) + (!support.HasTarget ? "Tous ceux qui s'y trouvent seront touchés, sauf sous un toit."
                    : !support.IsTargetSeen ? UnseenText
                    : "Dans la bande : " + AirSupportRules.FormatVictims(support.EnemiesInZone, support.SoldiersInZone) + "." + FormatVillagers());
            }
        }
    }
}
