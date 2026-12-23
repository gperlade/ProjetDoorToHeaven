using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Panneaux d'information de la base (scène Base), par-dessus la vue 3D : date, budget, énergie et lits,
    /// bilan de la dernière mission, équipe préparée, bouton « Composer la porte » et retour au menu.
    /// « Composer la porte » ouvre la fenêtre de préparation de l'équipe (SquadPreparationHud, étape 31), qui lance la mission.
    /// Les soldats sont gérés dans la fenêtre PERSONNEL (PersonnelHud, étape 30).
    /// La partie est sauvegardée automatiquement (nouvelle partie, construction, fin de chantier, départ en mission, retour au menu) :
    /// il n'y a pas de bouton « Sauvegarder ».
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BaseScreenView : MonoBehaviour
    {
        private const string LogPrefix = "[BaseScreenView] ";

        [SerializeField] private CampaignSettings settings;
        [SerializeField] private Text dateLabel;
        [SerializeField] private Text budgetLabel;
        [Tooltip("Énergie et lits de la base.")]
        [SerializeField] private Text baseStatsLabel;
        [SerializeField] private Text reportLabel;
        [SerializeField] private Text squadLabel;
        [SerializeField] private Text saveLabel;
        [SerializeField] private Button launchButton;
        [SerializeField] private Button menuButton;
        [SerializeField] private BaseClock clock;
        [SerializeField] private BaseConstructionController construction;
        [SerializeField] private PersonnelHud personnel;
        [SerializeField] private SquadPreparationHud preparation;

        private readonly List<int> nextSquad = new List<int>();
        private readonly List<BaseRoomRecord> disabledRooms = new List<BaseRoomRecord>();
        private bool gateOperational = true;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(CampaignSettings campaignSettings, Text date, Text budget, Text baseStats, Text report, Text squad, Text save,
            Button launch, Button menu, BaseClock baseClock, BaseConstructionController constructionController, PersonnelHud personnelHud,
            SquadPreparationHud preparationHud)
        {
            preparation = preparationHud;
            personnel = personnelHud;
            clock = baseClock;
            construction = constructionController;
            settings = campaignSettings;
            dateLabel = date;
            budgetLabel = budget;
            baseStatsLabel = baseStats;
            reportLabel = report;
            squadLabel = squad;
            saveLabel = save;
            launchButton = launch;
            menuButton = menu;
        }

        /// <summary>« Équipe : Alpha, Bravo, Charlie, Delta » ou un message si plus aucun soldat ne peut partir.</summary>
        public static string FormatSquad(CampaignState state, IReadOnlyList<int> squad, ProgressionRules progression = null)
        {
            if (squad == null || squad.Count == 0)
            {
                return "Aucun soldat disponible : impossible de partir en mission.";
            }

            var builder = new StringBuilder("Équipe : ");
            for (int i = 0; i < squad.Count; i++)
            {
                SoldierRecord soldier = state.FindSoldier(squad[i]);
                builder.Append(i > 0 ? ", " : string.Empty).Append(CampaignProgression.FormatRankedName(soldier, progression));
            }
            return builder.ToString();
        }

        private void Awake()
        {
            if (settings == null)
            {
                Debug.LogError(LogPrefix + "Réglages de campagne manquants.", this);
                enabled = false;
                return;
            }

            // Scène lancée directement dans l'éditeur : partie d'essai, jamais sauvegardée.
            if (!CampaignSession.HasCampaign)
            {
                Debug.LogWarning(LogPrefix + "Aucune partie chargée : partie d'essai non sauvegardée (lancez le jeu depuis la scène MainMenu).", this);
                CampaignSession.Begin(CampaignRules.CreateNew(settings), 0);
            }
            // Sauvegarde d'avant l'étape 29 : confiance de départ, premier bilan le mois suivant.
            CampaignFunding.EnsureFunding(CampaignSession.Current, settings.FundingRules);
            // Sauvegarde d'avant l'étape 30 : candidats du mois.
            CampaignRecruitment.EnsureCandidates(CampaignSession.Current, settings.RecruitmentRules);
            // Sauvegarde d'avant l'étape 31 : stock de départ, soldats équipés, équipe remplie.
            CampaignArmory.EnsureArmory(CampaignSession.Current, settings.ArmoryRules);
            CampaignDiscovery.EnsureDiscovery(CampaignSession.Current); // ancienne sauvegarde : super-ordinateur de départ (étape 35)
            CampaignArmory.EnsureSquad(CampaignSession.Current, settings.MissionSquadSize);
        }

        private void OnEnable()
        {
            menuButton?.onClick.AddListener(BackToMenu);
            if (clock != null)
            {
                clock.TimeAdvanced += Refresh;
            }
            if (construction != null)
            {
                construction.Changed += Refresh;
            }
            if (personnel != null)
            {
                personnel.Changed += Refresh;
            }
            if (preparation != null)
            {
                preparation.Changed += Refresh;
            }
        }

        private void OnDisable()
        {
            menuButton?.onClick.RemoveListener(BackToMenu);
            if (clock != null)
            {
                clock.TimeAdvanced -= Refresh;
            }
            if (construction != null)
            {
                construction.Changed -= Refresh;
            }
            if (personnel != null)
            {
                personnel.Changed -= Refresh;
            }
            if (preparation != null)
            {
                preparation.Changed -= Refresh;
            }
        }

        private void Start()
        {
            Refresh();
        }

        private void Refresh()
        {
            CampaignState state = CampaignSession.Current;
            // Recrues arrivées (arme de leur classe), soldats indisponibles retirés de l'équipe.
            CampaignArmory.EnsureArmory(state, settings.ArmoryRules);
            CampaignArmory.EnsureSquad(state, settings.MissionSquadSize);
            CampaignArmory.GetSquad(state, nextSquad);
            bool anyAvailable = CampaignArmory.HasAvailableSoldier(state);

            SetText(dateLabel, CampaignRules.FormatDate(state.CurrentDate) + " — " + CampaignRules.FormatTime(state.CurrentDate));
            string budget = CampaignRules.FormatBudget(state.budget);
            SetText(budgetLabel, "Budget : " + (state.budget < 0 ? $"<color=#FF7F6E>{budget}</color>" : budget));
            BaseRules.GetEnergy(state.facility.rooms, settings.FindRoom, out int produced, out int consumed);
            // Salles arrêtées faute d'énergie : leurs lits ne comptent pas, et sans salle de la porte on ne part pas en mission.
            BaseRules.GetDisabledRooms(state.facility.rooms, settings.FindRoom, disabledRooms);
            int beds = BaseRules.GetActiveCapacity(state.facility.rooms, RoomType.Barracks, settings.FindRoom, disabledRooms);
            gateOperational = BaseRules.HasActiveRoom(state.facility.rooms, RoomType.GateRoom, disabledRooms);
            string energy = BaseRules.FormatEnergy(produced, consumed);
            if (disabledRooms.Count > 0)
            {
                energy += " " + BaseRules.FormatShortage(disabledRooms.Count);
            }
            // Candidats renouvelés au changement de mois. Les recrues en route ont déjà leur lit réservé.
            CampaignRecruitment.EnsureCandidates(state, settings.RecruitmentRules);
            SetText(baseStatsLabel, energy + "\n" + BaseRules.FormatBeds(CampaignRecruitment.GetOccupiedBeds(state), beds) + "\n" + CampaignFunding.FormatFundingLine(state));
            SetText(reportLabel, "Dernière mission : " + CampaignRules.FormatMissionReport(state, state.lastMission));
            SetText(squadLabel, !gateOperational ? "Salle de la porte désactivée : énergie insuffisante."
                : nextSquad.Count == 0 && anyAvailable ? "Équipe vide : composez la porte pour choisir les soldats."
                : FormatSquad(state, nextSquad, settings != null ? settings.ProgressionRules : null));
            SetText(saveLabel, CampaignSession.ActiveSlot > 0
                ? $"Sauvegarde automatique : emplacement {CampaignSession.ActiveSlot}"
                : "Partie d'essai : non sauvegardée");
            if (launchButton != null)
            {
                launchButton.interactable = anyAvailable && gateOperational;
            }
        }

        private void BackToMenu()
        {
            SaveNow();
            CampaignSession.End();
            SceneManager.LoadScene(settings.MainMenuScene);
        }

        private void SaveNow()
        {
            if (CampaignSession.ActiveSlot > 0 && !CampaignSession.Save(settings.SaveSlotCount))
            {
                Debug.LogWarning(LogPrefix + "La sauvegarde automatique a échoué.", this);
            }
        }

        private static void SetText(Text label, string value)
        {
            if (label != null)
            {
                label.text = value;
            }
        }
    }
}
