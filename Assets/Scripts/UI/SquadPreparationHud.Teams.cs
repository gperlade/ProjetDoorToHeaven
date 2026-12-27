using System.Collections.Generic;
using DoorToHeaven.Campaign;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Équipes SG (étape 126) : un bouton au-dessus de la liste des soldats montre SG-1 à SG-4 à la place de l'équipement. Une équipe se rappelle en un
    /// clic, ou se redéfinit avec les soldats choisis.
    /// </summary>
    public sealed partial class SquadPreparationHud
    {
        private const float TeamsButtonWidth = 220f;
        private const float TeamsButtonHeight = 40f;

        private bool showingTeams;
        private Button teamsButton;

        private void CreateTeamsButton()
        {
            var scroll = soldiersContent != null ? soldiersContent.GetComponentInParent<ScrollRect>(true) : null;
            if (scroll == null)
            {
                return;
            }
            teamsButton = RuntimeUi.CloneButton(cancelButton, scroll.transform.parent, "TeamsButton", "ÉQUIPES SG");
            var rect = (RectTransform)teamsButton.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = new Vector2(-8f, -7f);
            rect.sizeDelta = new Vector2(TeamsButtonWidth, TeamsButtonHeight);
            teamsButton.onClick.AddListener(ToggleTeams);
        }

        private void ToggleTeams()
        {
            showingTeams = !showingTeams;
            choosing = false;
            lastMessage = string.Empty;
            Refresh();
        }

        private void RefreshTeams(CampaignState state)
        {
            UiList.Clear(equipmentLines);
            SetText(equipmentHeader, $"Équipes SG\n<color={MutedColor}>APPELER : cette équipe part. ENREGISTRER : les soldats choisis en haut deviennent cette équipe.</color>");
            backButton?.gameObject.SetActive(true);
            SetText(backLabel, "RETOUR");
            CampaignArmory.GetSquad(state, squad);
            for (int i = 1; i <= CampaignTeams.Count; i++)
            {
                int number = i;
                SquadTeam team = CampaignTeams.Get(state, number);
                string members = CampaignTeams.FormatMembers(state, number, settings.MedicalRules.Fatigue);
                string record = CampaignTeams.FormatRecord(team);
                string text = $"<b>{CampaignTeams.GetName(number)}</b>{(record.Length > 0 ? $" <color={MutedColor}>— {record}</color>" : string.Empty)}\n"
                    + (members.Length > 0 ? $"<size=18>{members}</size>" : $"<size=18><color={MutedColor}>pas encore formée</color></size>");
                PersonnelRow row = UiList.AddRow(equipmentLines, equipmentTemplate, equipmentContent, text, () => CallTeam(number), () => SaveTeam(number));
                row?.SetButtonTexts("APPELER", "ENREGISTRER");
                SetInteractable(row?.PrimaryButton, team.soldierIds.Exists(id => state.FindSoldier(id).IsAvailable));
                SetInteractable(row?.SecondaryButton, squad.Count > 0);
            }
            SetText(messageLabel, lastMessage);
        }

        private void CallTeam(int number)
        {
            CampaignState state = CampaignSession.Current;
            var absent = new List<SoldierRecord>();
            if (state == null || !CampaignTeams.Call(state, number, absent))
            {
                return;
            }
            selectedSlot = Mathf.Max(0, state.squadSlots.IndexOf(0)); // une place libre à remplir, sinon le premier soldat
            lastMessage = absent.Count == 0 ? $"<color={SuccessColor}>{CampaignTeams.GetName(number)} est prête.</color>"
                : $"<color={HighlightColor}>{CampaignTeams.GetName(number)} : {absent.Count} absent{(absent.Count > 1 ? "s" : string.Empty)}. COMPLÉTER L'ÉQUIPE remplit les places libres.</color>";
            NotifyChanged();
            Refresh();
        }

        private void SaveTeam(int number)
        {
            CampaignState state = CampaignSession.Current;
            if (state == null || !CampaignTeams.Save(state, number))
            {
                return;
            }
            lastMessage = $"<color={SuccessColor}>{CampaignTeams.GetName(number)} est formée.</color>";
            NotifyChanged();
            Refresh();
        }
    }
}
