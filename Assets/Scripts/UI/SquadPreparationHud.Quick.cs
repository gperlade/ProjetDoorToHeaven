using System.Collections.Generic;
using DoorToHeaven.Campaign;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Préparation rapide (étape 92) : deux boutons à côté du titre, créés au lancement. Le premier complète l'équipe, ou relève les
    /// soldats fatigués quand elle est pleine ; le second donne à l'équipe le meilleur équipement que la base possède.
    /// </summary>
    public sealed partial class SquadPreparationHud
    {
        private const float QuickButtonSpacing = 16f;

        private Button squadHelpButton;
        private Text squadHelpLabel;
        private Button bestGearButton;

        /// <summary>Crée les deux boutons à gauche d'ANNULER, à la première ouverture.</summary>
        private void EnsureQuickButtons()
        {
            if (squadHelpButton != null || cancelButton == null)
            {
                return;
            }
            var cancel = (RectTransform)cancelButton.transform;
            float right = cancel.anchoredPosition.x - cancel.sizeDelta.x - QuickButtonSpacing;
            bestGearButton = CreateQuickButton("BestGearButton", "MEILLEUR ÉQUIPEMENT", right, 330f);
            squadHelpButton = CreateQuickButton("SquadHelpButton", string.Empty, right - 330f - QuickButtonSpacing, 370f);
            squadHelpLabel = squadHelpButton.GetComponentInChildren<Text>(true);
            bestGearButton.onClick.AddListener(EquipBest);
            squadHelpButton.onClick.AddListener(HelpSquad);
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
        }

        private void HelpSquad()
        {
            CampaignState state = CampaignSession.Current;
            if (state == null)
            {
                return;
            }
            List<SquadChange> changes = CampaignSquadSetup.Apply(state, settings.MedicalRules.Fatigue, IsBaseDefense);
            ShowQuickResult(changes.Count > 0, CampaignSquadSetup.FormatChanges(changes));
        }

        private void EquipBest()
        {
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
