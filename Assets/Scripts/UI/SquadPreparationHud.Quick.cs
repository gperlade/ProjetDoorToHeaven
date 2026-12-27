using System.Collections.Generic;
using DoorToHeaven.Campaign;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Préparation rapide (étape 92) : deux boutons à côté du titre, créés au lancement. Le premier complète l'équipe, ou relève les
    /// soldats fatigués quand elle est pleine ; le second donne à l'équipe le meilleur équipement que la base possède. Un troisième, quand
    /// la base a un M.A.L.P. armé, l'emmène ou le laisse (étape 106).
    /// </summary>
    public sealed partial class SquadPreparationHud
    {
        private const float QuickButtonSpacing = 16f;
        private const float BestGearWidth = 300f;
        private const float SquadHelpWidth = 310f;
        private const float VehicleWidth = 320f;

        private Button squadHelpButton;
        private Text squadHelpLabel;
        private Button bestGearButton;
        private Button vehicleButton;
        private Text vehicleLabel;

        /// <summary>Crée les deux boutons à gauche d'ANNULER, à la première ouverture.</summary>
        private void EnsureQuickButtons()
        {
            if (squadHelpButton != null || cancelButton == null)
            {
                return;
            }
            var cancel = (RectTransform)cancelButton.transform;
            float right = cancel.anchoredPosition.x - cancel.sizeDelta.x - QuickButtonSpacing;
            bestGearButton = CreateQuickButton("BestGearButton", "MEILLEUR ÉQUIPEMENT", right, BestGearWidth);
            right -= BestGearWidth + QuickButtonSpacing;
            squadHelpButton = CreateQuickButton("SquadHelpButton", string.Empty, right, SquadHelpWidth);
            right -= SquadHelpWidth + QuickButtonSpacing;
            squadHelpLabel = squadHelpButton.GetComponentInChildren<Text>(true);
            bestGearButton.onClick.AddListener(EquipBest);
            squadHelpButton.onClick.AddListener(HelpSquad);
            vehicleButton = CreateQuickButton("VehicleButton", string.Empty, right, VehicleWidth);
            vehicleLabel = vehicleButton.GetComponentInChildren<Text>(true);
            vehicleButton.onClick.AddListener(ToggleVehicle);
            CreateTeamsButton(); // étape 126
        }

        private Button CreateQuickButton(string buttonName, string text, float right, float width)
        {
            Button button = RuntimeUi.CloneButton(cancelButton, cancelButton.transform.parent, buttonName, text);
            var rect = (RectTransform)button.transform;
            rect.anchoredPosition = new Vector2(right, rect.anchoredPosition.y);
            rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
            return button;
        }

        private void RefreshQuickButtons(CampaignState state, ArmoryRules rules, bool armoryActive)
        {
            EnsureQuickButtons();
            SquadHelp help = CampaignSquadSetup.GetHelp(state, settings.MedicalRules.Fatigue, IsBaseDefense);
            SetText(squadHelpLabel, help == SquadHelp.Relieve ? "RELEVER LES FATIGUÉS" : "COMPLÉTER L'ÉQUIPE");
            SetInteractable(squadHelpButton, help != SquadHelp.None);
            SetInteractable(bestGearButton, armoryActive && CampaignSquadSetup.HasBetterGear(state, rules));
            if (vehicleButton != null)
            {
                VehicleStatus vehicle = CampaignVehicles.GetStatus(state);
                vehicleButton.gameObject.SetActive(vehicle != VehicleStatus.None);
                SetText(vehicleLabel, CampaignVehicles.FormatButton(state));
                SetInteractable(vehicleButton, vehicle != VehicleStatus.Repairing);
            }
        }

        private void HelpSquad()
        {
            showingTeams = false;
            CampaignState state = CampaignSession.Current;
            if (state == null)
            {
                return;
            }
            List<SquadChange> changes = CampaignSquadSetup.Apply(state, settings.MedicalRules.Fatigue, IsBaseDefense);
            ShowQuickResult(changes.Count > 0, CampaignSquadSetup.FormatChanges(changes));
        }

        private void ToggleVehicle()
        {
            if (CampaignVehicles.Toggle(CampaignSession.Current))
            {
                choosing = false;
                lastMessage = string.Empty;
                NotifyChanged();
                Refresh();
            }
        }

        private void EquipBest()
        {
            showingTeams = false;
            CampaignState state = CampaignSession.Current;
            if (state == null)
            {
                return;
            }
            int changed = CampaignSquadSetup.EquipBest(state, settings.ArmoryRules, IsArmoryActive(state), out int borrowed);
            ShowQuickResult(changed > 0, CampaignSquadSetup.FormatGear(changed, borrowed));
        }

        private void ShowQuickResult(bool changed, string message)
        {
            choosing = false;
            lastMessage = changed ? $"<color={SuccessColor}>{message}</color>" : string.Empty;
            if (changed)
            {
                NotifyChanged();
            }
            Refresh();
        }
    }
}
