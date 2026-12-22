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
    /// liste des soldats, bilan de la dernière mission, bouton « Composer la porte » (départ en mission) et retour au menu.
    /// La partie est sauvegardée automatiquement (nouvelle partie, construction, fin de chantier, départ en mission, retour au menu) :
    /// il n'y a pas de bouton « Sauvegarder ».
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BaseScreenView : MonoBehaviour
    {
        private const string LogPrefix = "[BaseScreenView] ";
        private const string DeadColor = "#8A8A8A";
        private const string SquadColor = "#7FD7FF";

        [SerializeField] private CampaignSettings settings;
        [SerializeField] private Text dateLabel;
        [SerializeField] private Text budgetLabel;
        [Tooltip("Énergie et lits de la base.")]
        [SerializeField] private Text baseStatsLabel;
        [SerializeField] private Text soldiersLabel;
        [SerializeField] private Text reportLabel;
        [SerializeField] private Text squadLabel;
        [SerializeField] private Text saveLabel;
        [SerializeField] private Button launchButton;
        [SerializeField] private Button menuButton;
        [SerializeField] private BaseClock clock;
        [SerializeField] private BaseConstructionController construction;

        private readonly List<int> nextSquad = new List<int>();
        private readonly List<BaseRoomRecord> disabledRooms = new List<BaseRoomRecord>();
        private bool gateOperational = true;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(CampaignSettings campaignSettings, Text date, Text budget, Text baseStats, Text soldiers, Text report, Text squad, Text save,
            Button launch, Button menu, BaseClock baseClock, BaseConstructionController constructionController)
        {
            clock = baseClock;
            construction = constructionController;
            settings = campaignSettings;
            dateLabel = date;
            budgetLabel = budget;
            baseStatsLabel = baseStats;
            soldiersLabel = soldiers;
            reportLabel = report;
            squadLabel = squad;
            saveLabel = save;
            launchButton = launch;
            menuButton = menu;
        }

        /// <summary>
        /// Liste des soldats, un par ligne : « Alpha — Soldat — 2 missions ». Les morts sont grisés,
        /// les soldats de la prochaine équipe sont en bleu.
        /// </summary>
        public static string FormatSoldierList(CampaignState state, Func<string, string> className, ICollection<int> squad)
        {
            if (state == null || state.soldiers.Count == 0)
            {
                return "Aucun soldat.";
            }

            var builder = new StringBuilder();
            foreach (SoldierRecord soldier in state.soldiers)
            {
                string classLabel = className != null ? className(soldier.classId) : soldier.classId;
                string line = soldier.IsAlive
                    ? $"{soldier.name} — {classLabel} — {soldier.missions} mission{(soldier.missions > 1 ? "s" : string.Empty)}"
                    : $"{soldier.name} — {classLabel} — Mort au combat";
                string color = !soldier.IsAlive ? DeadColor : squad != null && squad.Contains(soldier.id) ? SquadColor : null;
                if (builder.Length > 0)
                {
                    builder.Append('\n');
                }
                builder.Append(color != null ? $"<color={color}>{line}</color>" : line);
            }
            return builder.ToString();
        }

        /// <summary>« Équipe : Alpha, Bravo, Charlie, Delta » ou un message si plus aucun soldat ne peut partir.</summary>
        public static string FormatSquad(CampaignState state, IReadOnlyList<int> squad)
        {
            if (squad == null || squad.Count == 0)
            {
                return "Aucun soldat disponible : impossible de partir en mission.";
            }

            var builder = new StringBuilder("Équipe : ");
            for (int i = 0; i < squad.Count; i++)
            {
                SoldierRecord soldier = state.FindSoldier(squad[i]);
                builder.Append(i > 0 ? ", " : string.Empty).Append(soldier != null ? soldier.name : "?");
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
        }

        private void OnEnable()
        {
            launchButton?.onClick.AddListener(LaunchMission);
            menuButton?.onClick.AddListener(BackToMenu);
            if (clock != null)
            {
                clock.TimeAdvanced += Refresh;
            }
            if (construction != null)
            {
                construction.Changed += Refresh;
            }
        }

        private void OnDisable()
        {
            launchButton?.onClick.RemoveListener(LaunchMission);
            menuButton?.onClick.RemoveListener(BackToMenu);
            if (clock != null)
            {
                clock.TimeAdvanced -= Refresh;
            }
            if (construction != null)
            {
                construction.Changed -= Refresh;
            }
        }

        private void Start()
        {
            Refresh();
        }

        private void Refresh()
        {
            CampaignState state = CampaignSession.Current;
            nextSquad.Clear();
            nextSquad.AddRange(CampaignRules.ChooseMissionSquad(state, settings.MissionSquadSize));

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
            SetText(baseStatsLabel, energy + "\n" + BaseRules.FormatBeds(state.LivingSoldierCount, beds) + "\n" + CampaignFunding.FormatFundingLine(state));
            SetText(soldiersLabel, FormatSoldierList(state, GetClassName, nextSquad));
            SetText(reportLabel, "Dernière mission : " + CampaignRules.FormatMissionReport(state, state.lastMission));
            SetText(squadLabel, gateOperational
                ? FormatSquad(state, nextSquad)
                : "Salle de la porte désactivée : énergie insuffisante.");
            SetText(saveLabel, CampaignSession.ActiveSlot > 0
                ? $"Sauvegarde automatique : emplacement {CampaignSession.ActiveSlot}"
                : "Partie d'essai : non sauvegardée");
            if (launchButton != null)
            {
                launchButton.interactable = nextSquad.Count > 0 && gateOperational;
            }
        }

        private string GetClassName(string classId)
        {
            SoldierClassData classData = settings.FindClass(classId);
            return classData != null ? classData.DisplayName : classId;
        }

        private void LaunchMission()
        {
            if (nextSquad.Count == 0 || !gateOperational)
            {
                return;
            }
            SaveNow();
            CampaignSession.BeginMission(nextSquad);
            SceneManager.LoadScene(settings.MissionScene);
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
