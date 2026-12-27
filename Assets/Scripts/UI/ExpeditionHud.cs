using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Fenêtre EXPÉDITIONS (étape 59), ouverte par le bouton EXPÉDITIONS de la base. À gauche, l'équipe déjà partie et les propositions ;
    /// à droite, la fiche de l'expédition choisie (durée, récompense, risque) et les soldats disponibles pour former l'équipe.
    /// Le temps est en pause tant que la fenêtre est ouverte.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ExpeditionHud : MonoBehaviour
    {
        private const string LogPrefix = "[ExpeditionHud] ";
        private const string MutedColor = "#8A8A8A";
        private const string HighlightColor = "#E0B45A";
        private const string SuccessColor = "#8CFF8C";
        private const string ErrorColor = "#FF7F6E";

        [SerializeField] private CampaignSettings settings;
        [SerializeField] private BaseClock clock;
        [SerializeField] private Button openButton;
        [SerializeField] private GameObject panel;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text infoLabel;

        [Header("Expéditions")]
        [SerializeField] private RectTransform listContent;
        [SerializeField] private PersonnelRow rowTemplate;
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text detailsLabel;
        [SerializeField] private Text messageLabel;
        [SerializeField] private Button launchButton;

        [Header("Équipe")]
        [SerializeField] private Text teamTitle;
        [SerializeField] private RectTransform teamContent;
        [SerializeField] private PersonnelRow teamTemplate;

        private readonly List<GameObject> lines = new List<GameObject>();
        private readonly List<GameObject> teamLines = new List<GameObject>();
        private readonly List<int> team = new List<int>();
        private readonly List<int> squad = new List<int>();
        private readonly List<BaseRoomRecord> disabledRooms = new List<BaseRoomRecord>();
        private ExpeditionOffer selected;
        /// <summary>La fiche du Site Alpha est affichée à la place d'une expédition (étape 123).</summary>
        private bool showsAlphaSite;
        private string launchText;
        private int resumeSpeed = -1;
        private string lastMessage = string.Empty;

        /// <summary>Prévient qu'une équipe est partie (soldats disponibles changés).</summary>
        public event Action Changed;

        public bool IsOpen => panel != null && panel.activeSelf;

        /// <summary>Bouton EXPÉDITIONS, le dernier de la rangée construite dans la scène : modèle du bouton ALLIANCES (étape 83).</summary>
        internal Button OpenButton => openButton;

        /// <summary>Réglages appliqués par les outils d'éditeur : fenêtre.</summary>
        public void Configure(CampaignSettings campaignSettings, BaseClock baseClock, Button open, GameObject panelRoot, Button close, Text info)
        {
            settings = campaignSettings;
            clock = baseClock;
            openButton = open;
            panel = panelRoot;
            closeButton = close;
            infoLabel = info;
        }

        /// <summary>Réglages appliqués par les outils d'éditeur : liste et fiche.</summary>
        public void ConfigureDetails(RectTransform content, PersonnelRow row, Text title, Text details, Text message, Button launch)
        {
            listContent = content;
            rowTemplate = row;
            titleLabel = title;
            detailsLabel = details;
            messageLabel = message;
            launchButton = launch;
        }

        /// <summary>Réglages appliqués par les outils d'éditeur : choix de l'équipe.</summary>
        public void ConfigureTeam(Text title, RectTransform content, PersonnelRow row)
        {
            teamTitle = title;
            teamContent = content;
            teamTemplate = row;
        }

        private ExpeditionRules Rules => settings != null ? settings.StoryRules.Expedition : null;

        private void Awake()
        {
            panel?.SetActive(false);
            rowTemplate?.gameObject.SetActive(false);
            teamTemplate?.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            openButton?.onClick.AddListener(Open);
            closeButton?.onClick.AddListener(Close);
            launchButton?.onClick.AddListener(Launch);
            if (clock != null)
            {
                clock.TimeAdvanced += RefreshButton;
            }
        }

        private void OnDisable()
        {
            openButton?.onClick.RemoveListener(Open);
            closeButton?.onClick.RemoveListener(Close);
            launchButton?.onClick.RemoveListener(Launch);
            if (clock != null)
            {
                clock.TimeAdvanced -= RefreshButton;
            }
        }

        private void Start()
        {
            RefreshButton();
        }

        private void Update()
        {
            if (IsOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                UiEscape.Consume(); // Échap a servi : le menu pause ne s'ouvre pas
                Close();
            }
        }

        /// <summary>Le bouton reste gris tant que les expéditions ne sont pas autorisées.</summary>
        private void RefreshButton()
        {
            if (openButton != null)
            {
                openButton.interactable = Rules != null && CampaignExpedition.IsOpen(CampaignSession.Current);
            }
        }

        public void Open()
        {
            CampaignState state = CampaignSession.Current;
            if (state == null || Rules == null || panel == null || !CampaignExpedition.IsOpen(state) || BaseClock.IsBlocked(state) || IsOpen)
            {
                return;
            }
            if (clock != null)
            {
                resumeSpeed = clock.SpeedIndex;
                clock.Pause();
            }
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
            lastMessage = string.Empty;
            team.Clear();
            showsAlphaSite = false;
            selected = GetFirstOffer(state);
            Refresh();
        }

        /// <summary>Ferme la fenêtre et rend au temps sa vitesse d'avant.</summary>
        public void Close()
        {
            panel?.SetActive(false);
            if (clock != null && resumeSpeed > 0)
            {
                clock.SetSpeed(resumeSpeed);
            }
            resumeSpeed = -1;
        }

        private static ExpeditionOffer GetFirstOffer(CampaignState state)
        {
            return CampaignExpedition.IsActive(state) ? state.expedition.active : state.expedition.offers.Count > 0 ? state.expedition.offers[0] : null;
        }

        /// <summary>Montre une expédition (bouton VOIR ; public pour les tests).</summary>
        public void Select(ExpeditionOffer offer)
        {
            selected = offer;
            showsAlphaSite = false;
            lastMessage = string.Empty;
            Refresh();
        }

        /// <summary>Montre la fiche du Site Alpha (étape 123 ; public pour les tests).</summary>
        public void SelectAlphaSite()
        {
            showsAlphaSite = true;
            lastMessage = string.Empty;
            Refresh();
        }

        private AlphaSiteRules AlphaSite => settings != null ? settings.StoryRules.AlphaSite : null;

        private void FoundAlphaSite()
        {
            AlphaSiteCheck check = CampaignAlphaSite.TryFound(CampaignSession.Current, AlphaSite);
            if (check != AlphaSiteCheck.Ok)
            {
                lastMessage = $"<color={ErrorColor}>{CampaignAlphaSite.FormatCheck(check)}</color>";
                Refresh();
                return;
            }
            lastMessage = $"<color={SuccessColor}>Les travaux du Site Alpha commencent.</color>";
            SaveAndRefresh();
        }

        /// <summary>Ajoute un soldat à l'équipe ou l'en retire (public pour les tests).</summary>
        public void ToggleSoldier(int soldierId)
        {
            if (!team.Remove(soldierId) && Rules != null && team.Count < Rules.TeamSize)
            {
                team.Add(soldierId);
            }
            lastMessage = string.Empty;
            Refresh();
        }

        private void Launch()
        {
            if (showsAlphaSite)
            {
                FoundAlphaSite();
                return;
            }
            CampaignState state = CampaignSession.Current;
            ExpeditionCheck check = CampaignExpedition.TryLaunch(state, selected, team, Rules, IsGateActive(state));
            if (check != ExpeditionCheck.Ok)
            {
                lastMessage = $"<color={ErrorColor}>{CampaignExpedition.FormatCheck(check, Rules)}</color>";
                Refresh();
                return;
            }
            team.Clear();
            lastMessage = $"<color={SuccessColor}>L'équipe a passé la porte.</color>";
            SaveAndRefresh();
        }

        private void SaveAndRefresh()
        {
            CampaignSession.MarkDirty();
            if (!CampaignSession.Checkpoint(SaveTrigger.Change, settings))
            {
                Debug.LogWarning(LogPrefix + "La sauvegarde automatique a échoué.", this);
            }
            Refresh();
            Changed?.Invoke();
        }

        /// <summary>Vrai si la salle de la porte a de l'énergie.</summary>
        private bool IsGateActive(CampaignState state)
        {
            BaseRules.GetDisabledRooms(state.facility.rooms, settings.FindRoom, disabledRooms);
            return BaseRules.HasActiveRoom(state.facility.rooms, RoomType.GateRoom, disabledRooms);
        }

        // ------------------------------------------------------------------
        // Affichage
        // ------------------------------------------------------------------

        private void Refresh()
        {
            CampaignState state = CampaignSession.Current;
            ExpeditionRules rules = Rules;
            if (state == null || rules == null || !IsOpen)
            {
                return;
            }
            bool isAway = CampaignExpedition.IsActive(state);
            RefreshList(state, rules, isAway);
            RefreshDetails(state, rules);
            RefreshTeam(state, rules, isAway);
            SetText(infoLabel, "Les propositions changent le 1er de chaque mois, et après chaque retour.");

            Text launchLabel = launchButton != null ? launchButton.GetComponentInChildren<Text>(true) : null;
            launchText ??= launchLabel != null ? launchLabel.text : string.Empty;
            SetText(launchLabel, showsAlphaSite ? "FONDER LE SITE" : launchText);
            if (showsAlphaSite)
            {
                AlphaSiteCheck site = CampaignAlphaSite.Check(state, AlphaSite);
                if (launchButton != null)
                {
                    launchButton.interactable = site == AlphaSiteCheck.Ok;
                }
                SetText(messageLabel, lastMessage.Length > 0 ? lastMessage : $"<color={HighlightColor}>{CampaignAlphaSite.FormatCheck(site)}</color>");
                return;
            }
            ExpeditionCheck check = CampaignExpedition.Check(state, selected, team, rules, IsGateActive(state));
            if (launchButton != null)
            {
                launchButton.interactable = check == ExpeditionCheck.Ok;
            }
            SetText(messageLabel, lastMessage.Length > 0 ? lastMessage
                : check == ExpeditionCheck.Ok ? string.Empty : $"<color={HighlightColor}>{CampaignExpedition.FormatCheck(check, rules)}</color>");
        }

        private void RefreshList(CampaignState state, ExpeditionRules rules, bool isAway)
        {
            UiList.Clear(lines);
            if (isAway)
            {
                AddOffer(state.expedition.active, rules, $"\n<color={SuccessColor}>En cours — retour dans {CampaignMedical.FormatDuration(state.expedition.hoursLeft)}</color>");
            }
            foreach (ExpeditionOffer offer in state.expedition.offers)
            {
                AddOffer(offer, rules, string.Empty);
            }
            if (lines.Count == 0)
            {
                UiList.AddRow(lines, rowTemplate, listContent, $"<color={MutedColor}>Aucune proposition pour l'instant.</color>", null, null);
            }
            if (CampaignAlphaSite.Check(state, AlphaSite) != AlphaSiteCheck.Closed)
            {
                string text = CampaignAlphaSite.FormatOffer(state, AlphaSite); // étape 123
                PersonnelRow row = UiList.AddRow(lines, rowTemplate, listContent, showsAlphaSite ? $"<color={HighlightColor}>{text}</color>" : text,
                    showsAlphaSite ? null : SelectAlphaSite, null);
                row?.SetButtonTexts("VOIR", null);
            }
        }

        private void AddOffer(ExpeditionOffer offer, ExpeditionRules rules, string suffix)
        {
            string text = CampaignExpedition.FormatOffer(CampaignSession.Current, offer, rules) + suffix;
            bool isSelected = offer == selected && !showsAlphaSite;
            PersonnelRow row = UiList.AddRow(lines, rowTemplate, listContent, isSelected ? $"<color={HighlightColor}>{text}</color>" : text,
                isSelected ? null : () => Select(offer), null);
            row?.SetButtonTexts("VOIR", null);
        }

        private void RefreshDetails(CampaignState state, ExpeditionRules rules)
        {
            if (showsAlphaSite)
            {
                SetText(titleLabel, "Site Alpha — base de repli");
                SetText(detailsLabel, CampaignAlphaSite.FormatDetails(state, AlphaSite));
                return;
            }
            ExpeditionTemplate template = selected != null ? rules.Find(selected.type) : null;
            bool isActive = CampaignExpedition.IsActive(state) && selected == state.expedition.active;
            SetText(titleLabel, template == null ? "Aucune expédition" : $"{template.title} — {selected.world}");
            SetText(detailsLabel, template == null ? string.Empty
                : CampaignExpedition.FormatDetails(state, selected, isActive ? state.expedition.team : team, rules, settings.GetClassName));
        }

        /// <summary>L'équipe partie, ou les soldats disponibles : ceux de l'équipe de mission sont signalés.</summary>
        private void RefreshTeam(CampaignState state, ExpeditionRules rules, bool isAway)
        {
            UiList.Clear(teamLines);
            SetText(teamTitle, isAway ? "ÉQUIPE PARTIE" : $"ÉQUIPE : {team.Count} / {rules.TeamSize}");
            CampaignArmory.GetSquad(state, squad);
            // Les soldats libres d'abord : envoyer un membre de l'équipe de mission l'en retire.
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (SoldierRecord soldier in state.soldiers)
                {
                    if (squad.Contains(soldier.id) == (pass == 1) && (isAway ? soldier.status == SoldierStatus.Away : soldier.IsAvailable))
                    {
                        AddSoldier(soldier, rules, isAway, pass == 1);
                    }
                }
            }
            if (teamLines.Count == 0)
            {
                UiList.AddRow(teamLines, teamTemplate, teamContent, $"<color={MutedColor}>Aucun soldat disponible.</color>", null, null);
            }
        }

        private void AddSoldier(SoldierRecord soldier, ExpeditionRules rules, bool isAway, bool isInSquad)
        {
            int id = soldier.id;
            bool isChosen = team.Contains(id);
            string text = $"{CampaignProgression.FormatRankedName(soldier, settings.ProgressionRules)} — {settings.GetClassName(soldier.classId)}";
            if (!isAway && isInSquad)
            {
                text += $"\n<color={MutedColor}>dans l'équipe de mission</color>";
            }
            PersonnelRow row = UiList.AddRow(teamLines, teamTemplate, teamContent, isChosen ? $"<color={HighlightColor}>{text}</color>" : text,
                isAway ? null : () => ToggleSoldier(id), null);
            row?.SetButtonTexts(isChosen ? "RETIRER" : "CHOISIR", null);
            if (row != null && !isAway)
            {
                row.PrimaryButton.interactable = isChosen || team.Count < rules.TeamSize;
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
