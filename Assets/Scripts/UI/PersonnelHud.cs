using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Fenêtre PERSONNEL de la base (étape 30, validé le 2026-12-22), ouverte par le bouton « PERSONNEL ».
    /// Onglet SOLDATS : soldats de la base (grade, expérience, compétences ; renommer, renvoyer), recrues en route.
    /// PROMOTION (étape 34) : choix définitif de la compétence d'une promotion parmi deux (étape 37 : choix de l'arbre de la classe).
    /// FICHE (étape 37) : fiche du soldat avec son arbre de compétences complet (SoldierSheetHud).
    /// Onglet RECRUTEMENT : candidats du mois (nom et classe imposés), bouton RECRUTER.
    /// Onglet HISTORIQUE (étape 61) : chiffres de la campagne, mémorial et missions passées.
    /// Le temps est en pause tant que la fenêtre est ouverte ; il reprend à sa vitesse d'avant à la fermeture.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class PersonnelHud : MonoBehaviour
    {
        private const string LogPrefix = "[PersonnelHud] ";
        private const string HeadingColor = "#E0B45A";
        private const string MemorialColor = "#9A9A9A";
        private const string SuccessColor = "#8CFF8C";
        private const string ErrorColor = "#FF7F6E";

        private enum Tab
        {
            Soldiers,
            Recruit,
            History
        }

        private enum DialogMode
        {
            None,
            Rename,
            Dismiss
        }

        [SerializeField] private CampaignSettings settings;
        [SerializeField] private BaseClock clock;
        [SerializeField] private Button openButton;
        [SerializeField] private GameObject panel;
        [SerializeField] private Button closeButton;

        [Header("Onglets")]
        [SerializeField] private Button soldiersTab;
        [SerializeField] private Button recruitTab;
        [SerializeField] private Button historyTab;
        [SerializeField] private Color tabColor = new Color(0.22f, 0.24f, 0.27f, 0.95f);
        [SerializeField] private Color activeTabColor = new Color(0.85f, 0.62f, 0.18f, 0.95f);
        [SerializeField] private GameObject soldiersPage;
        [SerializeField] private GameObject recruitPage;
        [SerializeField] private GameObject historyPage;

        [Header("Onglet SOLDATS")]
        [SerializeField] private Text soldiersHeader;
        [SerializeField] private RectTransform soldiersContent;
        [SerializeField] private PersonnelRow soldierTemplate;
        [SerializeField] private Text soldiersLineTemplate;

        [Header("Onglet RECRUTEMENT")]
        [SerializeField] private Text recruitHeader;
        [SerializeField] private RectTransform candidatesContent;
        [SerializeField] private PersonnelRow candidateTemplate;
        [SerializeField] private Text candidatesLineTemplate;
        [SerializeField] private Text recruitMessage;

        [Header("Onglet HISTORIQUE (étape 61)")]
        [SerializeField] private Text historyHeader;
        [SerializeField] private RectTransform historyContent;
        [SerializeField] private Text historyTitleTemplate;
        [Tooltip("Ligne d'une mission ou d'un soldat mort (deux lignes de texte).")]
        [SerializeField] private Text historyLineTemplate;

        [Header("Fenêtre de validation (renommer, renvoyer)")]
        [SerializeField] private GameObject dialogPanel;
        [SerializeField] private Text dialogMessage;
        [SerializeField] private InputField nameInput;
        [SerializeField] private Button dialogConfirm;
        [SerializeField] private Button dialogCancel;

        [Header("Fenêtre de promotion (étape 34)")]
        [SerializeField] private GameObject promotionPanel;
        [SerializeField] private Text promotionMessage;
        [SerializeField] private Button activeChoiceButton;
        [SerializeField] private Button passiveChoiceButton;
        [SerializeField] private Button promotionLaterButton;

        [Header("Fiche du soldat (étape 37)")]
        [SerializeField] private SoldierSheetHud sheet;

        private int promotionSoldierId;
        private readonly List<Skills.SkillTreeNode> promotionOptions = new List<Skills.SkillTreeNode>();
        private readonly List<GameObject> soldierLines = new List<GameObject>();
        private readonly List<GameObject> candidateLines = new List<GameObject>();
        private readonly List<GameObject> historyLines = new List<GameObject>();
        private readonly List<BaseRoomRecord> disabledRooms = new List<BaseRoomRecord>();
        private Button sortButton;
        private int resumeSpeed = -1;
        private Tab currentTab;
        private DialogMode dialogMode;
        private int dialogSoldierId;
        private string lastMessage = string.Empty;

        /// <summary>Prévient que le personnel a changé (recrutement, renvoi, nouveau nom) : budget, lits et équipe à mettre à jour.</summary>
        public event Action Changed;

        public bool IsOpen => panel != null && panel.activeSelf;

        /// <summary>Réglages appliqués par les outils d'éditeur : fenêtre et onglets.</summary>
        public void Configure(CampaignSettings campaignSettings, BaseClock baseClock, Button open, GameObject panelRoot, Button close,
            Button soldiersTabButton, Button recruitTabButton, Color inactiveTab, Color activeTab, GameObject soldiersPageRoot, GameObject recruitPageRoot)
        {
            settings = campaignSettings;
            clock = baseClock;
            openButton = open;
            panel = panelRoot;
            closeButton = close;
            soldiersTab = soldiersTabButton;
            recruitTab = recruitTabButton;
            tabColor = inactiveTab;
            activeTabColor = activeTab;
            soldiersPage = soldiersPageRoot;
            recruitPage = recruitPageRoot;
        }

        /// <summary>Réglages appliqués par les outils d'éditeur : contenu des deux onglets.</summary>
        public void ConfigureLists(Text soldiersHeaderText, RectTransform soldiersParent, PersonnelRow soldierRow, Text soldiersLine,
            Text recruitHeaderText, RectTransform candidatesParent, PersonnelRow candidateRow, Text candidatesLine, Text message)
        {
            soldiersHeader = soldiersHeaderText;
            soldiersContent = soldiersParent;
            soldierTemplate = soldierRow;
            soldiersLineTemplate = soldiersLine;
            recruitHeader = recruitHeaderText;
            candidatesContent = candidatesParent;
            candidateTemplate = candidateRow;
            candidatesLineTemplate = candidatesLine;
            recruitMessage = message;
        }

        /// <summary>Réglages appliqués par les outils d'éditeur : onglet HISTORIQUE.</summary>
        public void ConfigureHistory(Button tab, GameObject page, Text header, RectTransform content, Text titleLine, Text line)
        {
            historyTab = tab;
            historyPage = page;
            historyHeader = header;
            historyContent = content;
            historyTitleTemplate = titleLine;
            historyLineTemplate = line;
        }

        /// <summary>Réglages appliqués par les outils d'éditeur : fenêtre de validation.</summary>
        public void ConfigureDialog(GameObject dialogRoot, Text message, InputField input, Button confirm, Button cancel)
        {
            dialogPanel = dialogRoot;
            dialogMessage = message;
            nameInput = input;
            dialogConfirm = confirm;
            dialogCancel = cancel;
        }

        /// <summary>Réglages appliqués par les outils d'éditeur : fenêtre de promotion.</summary>
        public void ConfigurePromotion(GameObject promotionRoot, Text message, Button activeChoice, Button passiveChoice, Button later)
        {
            promotionPanel = promotionRoot;
            promotionMessage = message;
            activeChoiceButton = activeChoice;
            passiveChoiceButton = passiveChoice;
            promotionLaterButton = later;
        }

        /// <summary>Réglage appliqué par les outils d'éditeur : fiche du soldat.</summary>
        public void ConfigureSheet(SoldierSheetHud soldierSheet)
        {
            sheet = soldierSheet;
        }

        private void Awake()
        {
            panel?.SetActive(false);
            dialogPanel?.SetActive(false);
            promotionPanel?.SetActive(false);
            soldierTemplate?.gameObject.SetActive(false);
            candidateTemplate?.gameObject.SetActive(false);
            soldiersLineTemplate?.gameObject.SetActive(false);
            candidatesLineTemplate?.gameObject.SetActive(false);
            historyTitleTemplate?.gameObject.SetActive(false);
            historyLineTemplate?.gameObject.SetActive(false);
            if (nameInput != null)
            {
                nameInput.characterLimit = CampaignRecruitment.MaxNameLength + SoldierNicknames.MaxLength + 3; // surnom entre guillemets
            }
        }

        private void OnEnable()
        {
            openButton?.onClick.AddListener(Open);
            closeButton?.onClick.AddListener(Close);
            soldiersTab?.onClick.AddListener(ShowSoldiersTab);
            recruitTab?.onClick.AddListener(ShowRecruitTab);
            historyTab?.onClick.AddListener(ShowHistoryTab);
            dialogConfirm?.onClick.AddListener(ConfirmDialog);
            dialogCancel?.onClick.AddListener(CloseDialog);
            activeChoiceButton?.onClick.AddListener(ChooseActiveSkill);
            passiveChoiceButton?.onClick.AddListener(ChoosePassiveSkill);
            promotionLaterButton?.onClick.AddListener(ClosePromotion);
            if (sheet != null)
            {
                sheet.SoldierChanged += OnSheetSoldierChanged;
                sheet.StoryAsked += OpenStory;
            }
            if (clock != null)
            {
                clock.RecruitsArrived += OnRecruitsArrived;
                clock.SoldiersHealed += OnRecruitsArrived;
                clock.TimeAdvanced += OnTimeAdvanced;
            }
        }

        private void OnDisable()
        {
            openButton?.onClick.RemoveListener(Open);
            closeButton?.onClick.RemoveListener(Close);
            soldiersTab?.onClick.RemoveListener(ShowSoldiersTab);
            recruitTab?.onClick.RemoveListener(ShowRecruitTab);
            historyTab?.onClick.RemoveListener(ShowHistoryTab);
            dialogConfirm?.onClick.RemoveListener(ConfirmDialog);
            dialogCancel?.onClick.RemoveListener(CloseDialog);
            activeChoiceButton?.onClick.RemoveListener(ChooseActiveSkill);
            passiveChoiceButton?.onClick.RemoveListener(ChoosePassiveSkill);
            promotionLaterButton?.onClick.RemoveListener(ClosePromotion);
            if (sheet != null)
            {
                sheet.SoldierChanged -= OnSheetSoldierChanged;
                sheet.StoryAsked -= OpenStory;
            }
            if (clock != null)
            {
                clock.RecruitsArrived -= OnRecruitsArrived;
                clock.SoldiersHealed -= OnRecruitsArrived;
                clock.TimeAdvanced -= OnTimeAdvanced;
            }
        }

        private void Update()
        {
            if (!IsOpen || Keyboard.current == null)
            {
                return;
            }
            bool dialogOpen = dialogPanel != null && dialogPanel.activeSelf;
            if (dialogOpen && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame))
            {
                ConfirmDialog();
            }
            else if (Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                DoorToHeaven.Core.UiEscape.Consume(); // Échap a servi : le menu pause ne s'ouvre pas
                if (IsStoryOpen)
                {
                    story.Close(); // étape 166 : ouverte par-dessus tout le reste
                }
                else if (promotionPanel != null && promotionPanel.activeSelf)
                {
                    ClosePromotion();
                }
                else if (sheet != null && sheet.IsOpen)
                {
                    sheet.Close();
                }
                else if (dialogOpen)
                {
                    CloseDialog();
                }
                else
                {
                    Close();
                }
            }
        }

        public void Open()
        {
            CampaignState state = CampaignSession.Current;
            if (state == null || settings == null || panel == null || BaseClock.IsBlocked(state))
            {
                return;
            }
            // Le temps s'arrête pendant la gestion du personnel ; il reprendra à sa vitesse d'avant.
            if (clock != null)
            {
                resumeSpeed = clock.SpeedIndex;
                clock.Pause();
            }
            lastMessage = string.Empty;
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
            dialogPanel?.SetActive(false);
            ShowTab(currentTab);
        }

        public void Close()
        {
            dialogPanel?.SetActive(false);
            promotionPanel?.SetActive(false);
            sheet?.Close();
            story?.Close();
            dialogMode = DialogMode.None;
            panel?.SetActive(false);
            if (clock != null && resumeSpeed > 0)
            {
                clock.SetSpeed(resumeSpeed);
            }
            resumeSpeed = -1;
        }

        private void ShowSoldiersTab()
        {
            ShowTab(Tab.Soldiers);
        }

        private void ShowRecruitTab()
        {
            lastMessage = string.Empty;
            ShowTab(Tab.Recruit);
        }

        private void ShowHistoryTab()
        {
            ShowTab(Tab.History);
        }

        private void ShowTab(Tab tab)
        {
            currentTab = tab;
            soldiersPage?.SetActive(tab == Tab.Soldiers);
            recruitPage?.SetActive(tab == Tab.Recruit);
            historyPage?.SetActive(tab == Tab.History);
            SetTabColor(soldiersTab, tab == Tab.Soldiers);
            SetTabColor(recruitTab, tab == Tab.Recruit);
            SetTabColor(historyTab, tab == Tab.History);
            Refresh();
        }

        private void SetTabColor(Button tab, bool active)
        {
            if (tab != null && tab.targetGraphic != null)
            {
                tab.targetGraphic.color = active ? activeTabColor : tabColor;
            }
        }

        /// <summary>Durées des soins et des arrivées mises à jour quand le temps passe, fenêtre ouverte.</summary>
        private void OnTimeAdvanced()
        {
            if (IsOpen)
            {
                Refresh();
            }
        }

        /// <summary>Recrues arrivées ou soldats guéris : la liste change.</summary>
        private void OnRecruitsArrived(IReadOnlyList<SoldierRecord> arrived)
        {
            if (IsOpen)
            {
                Refresh();
            }
        }

        private void Refresh()
        {
            CampaignState state = CampaignSession.Current;
            if (state == null || settings == null || !IsOpen)
            {
                return;
            }
            CampaignRecruitment.EnsureCandidates(state, settings.RecruitmentRules);
            int beds = GetActiveBeds(state);
            if (currentTab == Tab.Recruit)
            {
                RefreshCandidates(state, beds);
            }
            else if (currentTab == Tab.History)
            {
                RefreshHistory(state);
            }
            else
            {
                RefreshSoldiers(state, beds);
            }
        }

        private int GetActiveBeds(CampaignState state)
        {
            BaseRules.GetDisabledRooms(state.facility.rooms, settings.FindRoom, disabledRooms);
            return BaseRules.GetActiveCapacity(state.facility.rooms, RoomType.Barracks, settings.FindRoom, disabledRooms);
        }

        // ------------------------------------------------------------------
        // Onglet SOLDATS
        // ------------------------------------------------------------------

        private void RefreshSoldiers(CampaignState state, int beds)
        {
            UiList.Clear(soldierLines);
            SetText(soldiersHeader, CampaignRecruitment.FormatBeds(state, beds)
                + $"\nSolde : {CampaignRules.FormatBudget(settings.FundingRules.SoldierPay)} par soldat et par mois");

            int living = 0;
            ProgressionRules progression = settings.ProgressionRules;
            MedicalRules medical = settings.MedicalRules;
            int infirmaryBeds = CampaignMedical.GetBeds(state, medical);
            RefreshSortButton(state); // étape 148
            foreach (SoldierRecord soldier in SoldierSorting.Sort(state.soldiers, state.soldierSort, GetClassName))
            {
                if (!soldier.IsAlive)
                {
                    continue;
                }
                living++;
                int id = soldier.id;
                string wound = soldier.status == SoldierStatus.Wounded
                    ? CampaignMedical.FormatWound(soldier, CampaignMedical.HasBed(state, soldier, infirmaryBeds), medical, CampaignMedical.GetBedSpeed(state, medical))
                    : null;
                bool promotion = soldier.IsInService && CampaignProgression.GetPendingChoices(soldier) > 0;
                string tired = soldier.IsAvailable ? CampaignFatigue.Format(soldier, medical.Fatigue) : string.Empty; // étape 86
                string gene = CampaignAncients.FormatMark(soldier); // étape 91
                string trauma = CampaignTrauma.FormatMark(soldier); // étape 96
                string text = CampaignRecruitment.FormatSoldier(soldier, GetClassName, wound, CampaignProgression.GetRankAbbreviation(soldier, progression))
                    + JoinMarks(CampaignTeams.FormatMark(state, id), CampaignMedals.FormatMark(soldier), CampaignHosts.FormatMark(soldier), tired, gene, trauma)
                    + "\n" + FormatProgressLine(soldier, progression);
                UiList.AddRow(soldierLines, soldierTemplate, soldiersContent, text,
                    () => RequestRename(id), () => RequestDismiss(id), promotion ? () => OpenPromotion(id) : null,
                    sheet != null ? () => OpenSheet(id) : null);
            }
            if (living == 0)
            {
                UiList.AddLine(soldierLines, soldiersLineTemplate, soldiersContent, "Aucun soldat à la base.");
            }

            if (state.incomingRecruits != null && state.incomingRecruits.Count > 0)
            {
                UiList.AddLine(soldierLines, soldiersLineTemplate, soldiersContent, $"<b><color={HeadingColor}>EN ROUTE</color></b>");
                foreach (IncomingRecruit recruit in state.incomingRecruits)
                {
                    UiList.AddLine(soldierLines, soldiersLineTemplate, soldiersContent, CampaignRecruitment.FormatIncoming(recruit, GetClassName));
                }
            }
        }

        /// <summary>Bouton TRI, à droite des lits et des soldes (étape 148) : chaque clic passe à l'ordre suivant. Créé à la première ouverture.</summary>
        private void RefreshSortButton(CampaignState state)
        {
            if (sortButton == null && closeButton != null && soldiersPage != null)
            {
                sortButton = RuntimeUi.CloneButton(closeButton, soldiersPage.transform, "SoldierSortButton", string.Empty);
                var rect = (RectTransform)sortButton.transform;
                rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = new Vector2(230f, 56f);
                sortButton.onClick.AddListener(ChangeSort);
            }
            if (sortButton != null)
            {
                sortButton.GetComponentInChildren<Text>(true).text = "TRI : " + SoldierSorting.GetName(state.soldierSort);
            }
        }

        private void ChangeSort()
        {
            CampaignState state = CampaignSession.Current;
            if (state != null)
            {
                state.soldierSort = SoldierSorting.GetNext(state.soldierSort); // gardé avec la prochaine sauvegarde
                Refresh();
            }
        }

        // ------------------------------------------------------------------
        // Onglet HISTORIQUE (étape 61)
        // ------------------------------------------------------------------

        private void RefreshHistory(CampaignState state)
        {
            UiList.Clear(historyLines);
            ProgressionRules progression = settings.ProgressionRules;
            SetText(historyHeader, CampaignHistory.FormatSummary(state, progression));

            AddHistoryTitle("MÉMORIAL");
            int fallen = 0;
            foreach (SoldierRecord soldier in state.soldiers)
            {
                if (soldier.IsAlive)
                {
                    continue;
                }
                fallen++;
                AddMemorialLine(soldier.id, $"{CampaignRecruitment.FormatMemorial(state, soldier, GetClassName, CampaignProgression.GetRankAbbreviation(soldier, progression))}"
                    + $"\n<size=18><color={MemorialColor}>{MissionReportText.FormatKills(soldier.kills)}</color></size>");
            }
            if (fallen == 0)
            {
                AddHistoryLine("Personne n'est tombé au combat.");
            }

            AddHistoryTitle("MISSIONS");
            int count = state.missionLog != null ? state.missionLog.Count : 0;
            for (int i = count - 1; i >= 0; i--) // la plus récente en premier
            {
                AddHistoryLine(CampaignHistory.FormatMission(state, state.missionLog[i], progression));
            }
            if (count == 0)
            {
                AddHistoryLine("Aucune mission notée pour l'instant.");
            }
        }

        private void AddHistoryTitle(string title)
        {
            UiList.AddLine(historyLines, historyTitleTemplate, historyContent, $"<b><color={HeadingColor}>{title}</color></b>");
        }

        private void AddHistoryLine(string text)
        {
            UiList.AddLine(historyLines, historyLineTemplate, historyContent, text);
        }

        /// <summary>Ligne des états d'un soldat (équipe, décorations, fatigue, gène, séquelle), sous son nom ; vide s'il n'en a aucun.</summary>
        private static string JoinMarks(params string[] marks)
        {
            string line = string.Join(" — ", System.Array.FindAll(marks, mark => mark.Length > 0));
            return line.Length > 0 ? $"\n<size=18>{line}</size>" : string.Empty;
        }

        /// <summary>
        /// Deuxième ligne d'un soldat : « Sergent — XP 75 / 120 — 4 ennemis éliminés — Compétences : … ».
        /// Une compétence à choisir n'y est pas répétée : le bouton PROMOTION de la ligne le dit déjà.
        /// </summary>
        private static string FormatProgressLine(SoldierRecord soldier, ProgressionRules progression)
        {
            string line = $"<size=18>{CampaignProgression.FormatProgress(soldier, progression)} — {MissionReportText.FormatKills(soldier.kills)}";
            string specialization = CampaignProgression.GetSpecializationName(soldier, progression);
            int skillCount = (soldier.skills != null ? soldier.skills.Count : 0) + (soldier.extraSkills != null ? soldier.extraSkills.Count : 0);
            // Avec un arbre, le détail est dans la fiche : la ligne ne donne que la spécialisation et le nombre de compétences.
            string skills = CampaignProgression.HasSkillTree(soldier, progression)
                ? (skillCount == 0 ? string.Empty
                    : (specialization.Length > 0 ? $"Spécialisation : {specialization} — " : string.Empty)
                        + $"{skillCount} compétence{(skillCount > 1 ? "s" : string.Empty)}")
                : CampaignProgression.FormatSkills(soldier);
            if (skills.Length > 0)
            {
                line += " — " + skills;
            }
            return line + "</size>";
        }

        // ------------------------------------------------------------------
        // Promotion (étape 34)
        // ------------------------------------------------------------------

        private void OpenPromotion(int soldierId)
        {
            SoldierRecord soldier = CampaignSession.Current?.FindSoldier(soldierId);
            ProgressionRules progression = settings.ProgressionRules;
            if (soldier == null || promotionPanel == null || !CampaignProgression.TryGetNextChoice(soldier, progression, out PromotionStep step))
            {
                return;
            }
            promotionSoldierId = soldierId;
            SetText(promotionMessage, CampaignProgression.FormatPromotionChoice(soldier, progression));
            if (CampaignProgression.TryGetChoiceOptions(soldier, progression, promotionOptions))
            {
                // Arbre de compétences (étape 37) : les deux boutons portent les noms des deux choix proposés.
                SetButtonText(activeChoiceButton, promotionOptions[0].displayName.ToUpperInvariant());
                bool second = promotionOptions.Count > 1;
                passiveChoiceButton?.gameObject.SetActive(second);
                if (second)
                {
                    SetButtonText(passiveChoiceButton, promotionOptions[1].displayName.ToUpperInvariant());
                }
            }
            else
            {
                passiveChoiceButton?.gameObject.SetActive(true);
                SetButtonText(activeChoiceButton, $"ACTIVE\n<size=18>{step.activeChoice}</size>");
                SetButtonText(passiveChoiceButton, $"PASSIVE\n<size=18>{step.passiveChoice}</size>");
            }
            promotionPanel.SetActive(true);
            promotionPanel.transform.SetAsLastSibling();
        }

        private void ChooseActiveSkill()
        {
            ChooseSkill(true);
        }

        private void ChoosePassiveSkill()
        {
            ChooseSkill(false);
        }

        private void ChooseSkill(bool active)
        {
            SoldierRecord soldier = CampaignSession.Current?.FindSoldier(promotionSoldierId);
            if (soldier == null || !CampaignProgression.TryChooseSkill(soldier, active, settings.ProgressionRules))
            {
                ClosePromotion();
                return;
            }
            ClosePromotion();
            SaveAndNotify();
            // Plusieurs promotions en attente (deux grades d'un coup) : la suivante s'ouvre tout de suite.
            if (CampaignProgression.GetPendingChoices(soldier) > 0)
            {
                OpenPromotion(soldier.id);
            }
        }

        private void ClosePromotion()
        {
            promotionPanel?.SetActive(false);
        }

        // ------------------------------------------------------------------
        // Fiche du soldat (étape 37)
        // ------------------------------------------------------------------

        private void OpenSheet(int soldierId)
        {
            sheet?.Open(soldierId);
        }

        /// <summary>Soldat changé depuis la fiche (compétence choisie, XP de test ; déjà sauvegardé par la fiche) : la liste et l'équipe sont mises à jour.</summary>
        private void OnSheetSoldierChanged()
        {
            Changed?.Invoke();
            Refresh();
        }

        private static void SetButtonText(Button button, string text)
        {
            Text label = button != null ? button.GetComponentInChildren<Text>(true) : null;
            if (label != null)
            {
                label.text = text;
            }
        }

        private void RequestRename(int soldierId)
        {
            SoldierRecord soldier = CampaignSession.Current?.FindSoldier(soldierId);
            if (soldier == null || dialogPanel == null)
            {
                return;
            }
            OpenDialog(DialogMode.Rename, soldierId, $"Nouveau nom pour {soldier.FullName} :\n<size=20>Surnom facultatif, entre guillemets : Ren \"Faucon\" Nakamura</size>", true);
            if (nameInput != null)
            {
                nameInput.text = SoldierNicknames.FormatForInput(soldier.name, soldier.nickname);
                nameInput.Select();
                nameInput.ActivateInputField();
            }
        }

        private void RequestDismiss(int soldierId)
        {
            SoldierRecord soldier = CampaignSession.Current?.FindSoldier(soldierId);
            if (soldier == null || dialogPanel == null)
            {
                return;
            }
            OpenDialog(DialogMode.Dismiss, soldierId, CampaignBaseAttack.IsUnderAttack(CampaignSession.Current)
                ? "La base est attaquée : personne ne peut la quitter maintenant."
                : soldier.status == SoldierStatus.Away ? $"{soldier.name} est en expédition : attendez son retour."
                : soldier.status == SoldierStatus.Captured ? $"{soldier.name} est aux mains de l'ennemi : allez d'abord le libérer."
                : $"Renvoyer {soldier.name} ?\nCe soldat quitte définitivement la base : son lit est libéré et sa solde n'est plus payée.", false);
        }

        private void OpenDialog(DialogMode mode, int soldierId, string message, bool showInput)
        {
            dialogMode = mode;
            dialogSoldierId = soldierId;
            SetText(dialogMessage, message);
            nameInput?.gameObject.SetActive(showInput);
            dialogPanel.SetActive(true);
            dialogPanel.transform.SetAsLastSibling();
        }

        private void ConfirmDialog()
        {
            CampaignState state = CampaignSession.Current;
            if (state == null)
            {
                CloseDialog();
                return;
            }
            bool changed = false;
            if (dialogMode == DialogMode.Rename)
            {
                if (!CampaignRecruitment.TryRename(state, dialogSoldierId, nameInput != null ? nameInput.text : string.Empty))
                {
                    // Nom vide : la fenêtre reste ouverte.
                    SetText(dialogMessage, $"<color={ErrorColor}>Le nom ne peut pas être vide.</color>");
                    return;
                }
                changed = true;
            }
            else if (dialogMode == DialogMode.Dismiss)
            {
                changed = CampaignRecruitment.Dismiss(state, dialogSoldierId);
            }
            CloseDialog();
            if (changed)
            {
                SaveAndNotify();
            }
        }

        private void CloseDialog()
        {
            dialogMode = DialogMode.None;
            dialogPanel?.SetActive(false);
        }

        // ------------------------------------------------------------------
        // Onglet RECRUTEMENT
        // ------------------------------------------------------------------

        private void RefreshCandidates(CampaignState state, int beds)
        {
            UiList.Clear(candidateLines);
            RecruitmentRules rules = settings.RecruitmentRules;
            SetText(recruitHeader, CampaignRecruitment.FormatBeds(state, beds) + "  —  Budget : " + CampaignRules.FormatBudget(state.budget)
                + "\n" + CampaignRecruitment.FormatRecruitmentInfo(state, rules));

            RecruitCheck refusal = RecruitCheck.Ok;
            for (int i = 0; i < state.candidates.Count; i++)
            {
                int index = i;
                RecruitCheck check = CampaignRecruitment.CheckRecruit(state, i, rules, beds);
                if (refusal == RecruitCheck.Ok)
                {
                    refusal = check;
                }
                PersonnelRow row = UiList.AddRow(candidateLines, candidateTemplate, candidatesContent,
                    CampaignRecruitment.FormatCandidate(state.candidates[i], GetClassName), () => Recruit(index), null);
                if (row != null && row.PrimaryButton != null)
                {
                    row.PrimaryButton.interactable = check == RecruitCheck.Ok;
                }
            }
            if (state.candidates.Count == 0)
            {
                UiList.AddLine(candidateLines, candidatesLineTemplate, candidatesContent, "Plus de candidat ce mois-ci.");
            }

            // Message : résultat du dernier recrutement, sinon la raison pour laquelle on ne peut pas recruter.
            string message = lastMessage;
            if (string.IsNullOrEmpty(message) && refusal != RecruitCheck.Ok)
            {
                message = $"<color={ErrorColor}>{CampaignRecruitment.FormatCheck(refusal)}</color>";
            }
            SetText(recruitMessage, message);
        }

        private void Recruit(int index)
        {
            CampaignState state = CampaignSession.Current;
            if (state == null || index < 0 || index >= state.candidates.Count)
            {
                return;
            }
            string name = state.candidates[index].name;
            RecruitmentRules rules = settings.RecruitmentRules;
            RecruitCheck check = CampaignRecruitment.TryRecruit(state, index, rules, GetActiveBeds(state));
            if (check != RecruitCheck.Ok)
            {
                lastMessage = $"<color={ErrorColor}>{CampaignRecruitment.FormatCheck(check)}</color>";
                Refresh();
                return;
            }
            lastMessage = rules.ArrivalHours > 0
                ? $"<color={SuccessColor}>{name} arrivera à la base dans {BaseConstruction.FormatDuration(rules.ArrivalHours)}.</color>"
                : $"<color={SuccessColor}>{name} a rejoint la base.</color>";
            SaveAndNotify();
        }

        // ------------------------------------------------------------------
        // Outils
        // ------------------------------------------------------------------

        private void SaveAndNotify()
        {
            if (!CampaignSession.Checkpoint(SaveTrigger.Change, settings))
            {
                Debug.LogWarning(LogPrefix + "La sauvegarde automatique a échoué.", this);
            }
            Changed?.Invoke();
            Refresh();
        }

        private string GetClassName(string classId) => settings.GetClassName(classId);

        private static void SetText(Text label, string value)
        {
            if (label != null)
            {
                label.text = value;
            }
        }
    }
}
