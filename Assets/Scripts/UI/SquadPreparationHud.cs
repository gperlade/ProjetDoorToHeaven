using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Fenêtre PRÉPARATION DE L'ÉQUIPE (étape 31, validé le 2026-12-22), ouverte depuis la fenêtre de la porte (étape 32),
    /// une fois la destination choisie.
    /// En haut, les emplacements de l'équipe (4 soldats, 5 puis 6 avec le centre d'entraînement, étape 46) : on en choisit un, puis un soldat dans la liste de gauche.
    /// À droite, l'équipement du soldat choisi : arme (catégorie autorisée par sa classe), armure, objet ; on change un objet
    /// en le prenant dans le stock de l'armurerie, ou on l'achète. « LANCER LA MISSION » part vers la scène de la destination.
    /// Le temps est en pause tant que la fenêtre est ouverte.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class SquadPreparationHud : MonoBehaviour
    {
        private const string LogPrefix = "[SquadPreparationHud] ";
        private const string MutedColor = "#8A8A8A";
        private const string AdviceColor = "#9CC9FF";
        private const string HighlightColor = "#E0B45A";
        private const string SuccessColor = "#8CFF8C";
        private const string ErrorColor = "#FF7F6E";

        [SerializeField] private CampaignSettings settings;
        [SerializeField] private BaseClock clock;
        [SerializeField] private Button openButton;
        [SerializeField] private GameObject panel;
        [SerializeField] private Button cancelButton;
        [SerializeField] private Button launchButton;
        [SerializeField] private Text infoLabel;
        [Tooltip("Composition de la porte au départ (étape 53). Si vide, la mission s'ouvre directement.")]
        [SerializeField] private GateDialingHud dialing;

        [Header("Emplacements de l'équipe")]
        [SerializeField] private Button[] slotButtons = Array.Empty<Button>();
        [SerializeField] private Text[] slotLabels = Array.Empty<Text>();
        [SerializeField] private Color slotColor = new Color(0.15f, 0.16f, 0.19f, 0.95f);
        [SerializeField] private Color selectedSlotColor = new Color(0.40f, 0.29f, 0.08f, 0.95f);

        [Header("Soldats")]
        [SerializeField] private RectTransform soldiersContent;
        [SerializeField] private PersonnelRow soldierTemplate;
        [SerializeField] private Text soldiersLineTemplate;

        [Header("Équipement")]
        [SerializeField] private Text equipmentHeader;
        [SerializeField] private RectTransform equipmentContent;
        [SerializeField] private PersonnelRow equipmentTemplate;
        [SerializeField] private Text equipmentLineTemplate;
        [SerializeField] private Text messageLabel;
        [SerializeField] private Button backButton;
        [SerializeField] private Text backLabel;

        private readonly List<GameObject> soldierLines = new List<GameObject>();
        private readonly List<GameObject> equipmentLines = new List<GameObject>();
        private readonly List<BaseRoomRecord> disabledRooms = new List<BaseRoomRecord>();
        private readonly List<int> squad = new List<int>();
        private int resumeSpeed = -1;
        private int selectedSlot;
        private bool choosing;
        private EquipmentSlot choosingSlot;
        private string lastMessage = string.Empty;
        private IGateDestination destination;

        /// <summary>Prévient que l'équipe, l'équipement ou le budget ont changé.</summary>
        private const string BondColor = "#8CFF8C";

        public event Action Changed;

        public bool IsOpen => panel != null && panel.activeSelf;

        /// <summary>Réglages appliqués par les outils d'éditeur : fenêtre et emplacements.</summary>
        public void Configure(CampaignSettings campaignSettings, BaseClock baseClock, Button open, GameObject panelRoot, Button cancel, Button launch,
            Text info, Button[] slots, Text[] slotTexts, Color normalSlot, Color selectedSlot)
        {
            settings = campaignSettings;
            clock = baseClock;
            openButton = open;
            panel = panelRoot;
            cancelButton = cancel;
            launchButton = launch;
            infoLabel = info;
            slotButtons = slots ?? Array.Empty<Button>();
            slotLabels = slotTexts ?? Array.Empty<Text>();
            slotColor = normalSlot;
            selectedSlotColor = selectedSlot;
        }

        /// <summary>Réglages appliqués par les outils d'éditeur : listes des soldats et de l'équipement.</summary>
        public void ConfigureLists(RectTransform soldiersParent, PersonnelRow soldierRow, Text soldiersLine, Text equipmentTitle,
            RectTransform equipmentParent, PersonnelRow equipmentRow, Text equipmentLine, Text message, Button back, Text backText)
        {
            soldiersContent = soldiersParent;
            soldierTemplate = soldierRow;
            soldiersLineTemplate = soldiersLine;
            equipmentHeader = equipmentTitle;
            equipmentContent = equipmentParent;
            equipmentTemplate = equipmentRow;
            equipmentLineTemplate = equipmentLine;
            messageLabel = message;
            backButton = back;
            backLabel = backText;
        }

        /// <summary>Animation de la porte au départ (étape 53).</summary>
        public void ConfigureDialing(GateDialingHud gateDialing)
        {
            dialing = gateDialing;
        }

        private void Awake()
        {
            panel?.SetActive(false);
            soldierTemplate?.gameObject.SetActive(false);
            soldiersLineTemplate?.gameObject.SetActive(false);
            equipmentTemplate?.gameObject.SetActive(false);
            equipmentLineTemplate?.gameObject.SetActive(false);
            RuntimeUi.ShrinkToFit(infoLabel, 14); // étape 169 : la sonde, les conseils et un avertissement ensemble
            foreach (Text label in slotLabels)
            {
                RuntimeUi.ShrinkToFit(label, 13); // soldat épuisé avec une séquelle : une ligne de plus, qui dépassait de la carte
            }
        }

        private void OnEnable()
        {
            openButton?.onClick.AddListener(Open);
            cancelButton?.onClick.AddListener(Close);
            launchButton?.onClick.AddListener(Launch);
            backButton?.onClick.AddListener(OnBack);
            for (int i = 0; i < slotButtons.Length; i++)
            {
                int slot = i;
                slotButtons[i]?.onClick.AddListener(() => SelectSlot(slot));
            }
        }

        private void OnDisable()
        {
            openButton?.onClick.RemoveListener(Open);
            cancelButton?.onClick.RemoveListener(Close);
            launchButton?.onClick.RemoveListener(Launch);
            backButton?.onClick.RemoveListener(OnBack);
            foreach (Button slot in slotButtons)
            {
                slot?.onClick.RemoveAllListeners();
            }
        }

        private void Update()
        {
            if (IsOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                DoorToHeaven.Core.UiEscape.Consume(); // Échap a servi : le menu pause ne s'ouvre pas
                if (choosing)
                {
                    OnBack();
                }
                else
                {
                    Close();
                }
            }
        }

        public void Open()
        {
            Open(null, -1);
        }

        /// <summary>
        /// Ouvre la fenêtre pour partir vers cette destination. speedToResume : vitesse du temps à rendre à la fermeture
        /// (celle d'avant la fenêtre de la porte, qui a déjà mis le temps en pause) ; −1 pour lire la vitesse actuelle.
        /// </summary>
        public void Open(IGateDestination target, int speedToResume)
        {
            CampaignState state = CampaignSession.Current;
            if (state == null || settings == null || panel == null || BaseClock.IsBlocked(state))
            {
                return;
            }
            destination = target;
            if (clock != null)
            {
                resumeSpeed = speedToResume >= 0 ? speedToResume : clock.SpeedIndex;
                clock.Pause();
            }
            CampaignArmory.EnsureArmory(state, settings.ArmoryRules);
            CampaignArmory.EnsureSquad(state, settings.GetSquadSize(state));
            int freeSlot = state.squadSlots.IndexOf(0);
            selectedSlot = freeSlot >= 0 ? freeSlot : 0; // premier emplacement libre, sinon le premier
            choosing = false;
            showingTeams = false;
            lastMessage = string.Empty;
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
            Refresh();
        }

        public void Close()
        {
            panel?.SetActive(false);
            Save();
            if (clock != null && resumeSpeed > 0)
            {
                clock.SetSpeed(resumeSpeed);
            }
            resumeSpeed = -1;
            Changed?.Invoke();
        }

        private void Launch()
        {
            CampaignState state = CampaignSession.Current;
            if (state == null)
            {
                return;
            }
            CampaignArmory.GetSquad(state, squad);
            if (squad.Count == 0 || !CanLeave(state))
            {
                return;
            }
            CampaignTeams.NameFirstTeam(state, squad); // étape 126
            // Départ : la partie est sauvegardée avec la mission en cours (charger cette sauvegarde relance la mission).
            string designation = destination != null ? destination.Designation : string.Empty;
            string scene = settings.GetMissionScene(destination);
            // La mission vue par la sonde (étape 51), ou une nouvelle carte (étape 40).
            MissionPlan plan = CampaignProbe.TakePlan(state, designation) ?? MissionPlanner.CreateCampaignPlan(state, settings, destination);
            CampaignAlliances.PreparePlan(state, settings.StoryRules, plan); // étape 83 : une sonde a pu partir avant que nos alliés soient prêts
            CampaignVehicles.PreparePlan(state, plan); // étape 106
            CampaignPrometheus.PreparePlan(state, plan); // étape 164
            CampaignFinale.PreparePlan(state, settings.StoryRules, destination, plan); // étape 165
            CampaignAshrak.PreparePlan(state, settings.StoryRules, squad, plan); // étape 89 : décidé au départ, une sonde ne le voit pas
            plan = Campaign.Testing.TestMission.Apply(state, settings, destination, squad, plan); // OUTIL DE TEST (étape 117)
            CampaignSession.BeginMission(squad, designation, scene, plan);
            if (!CampaignSession.Checkpoint(SaveTrigger.MissionStart, settings, designation))
            {
                Debug.LogWarning(LogPrefix + "La sauvegarde du départ en mission a échoué.", this);
            }
            // Étape 53 : la porte est composée à l'écran pendant que la mission se charge.
            if (dialing != null && dialing.TryPlay(designation, destination?.Address, scene))
            {
                panel?.SetActive(false); // le temps de la base reste en pause
                return;
            }
            SceneManager.LoadScene(scene);
        }

        private void SelectSlot(int slot)
        {
            selectedSlot = slot;
            choosing = false;
            showingTeams = false;
            lastMessage = string.Empty;
            Refresh();
        }

        /// <summary>RETOUR (liste d'objets → résumé) ou RETIRER DE L'ÉQUIPE (résumé).</summary>
        private void OnBack()
        {
            CampaignState state = CampaignSession.Current;
            if (state == null)
            {
                return;
            }
            if (showingTeams)
            {
                showingTeams = false;
            }
            else if (choosing)
            {
                choosing = false;
            }
            else
            {
                CampaignArmory.ClearSlot(state, selectedSlot);
                NotifyChanged();
            }
            lastMessage = string.Empty;
            Refresh();
        }

        // ------------------------------------------------------------------
        // Affichage
        // ------------------------------------------------------------------

        private void Refresh()
        {
            CampaignState state = CampaignSession.Current;
            if (state == null || settings == null || !IsOpen)
            {
                return;
            }
            ArmoryRules rules = settings.ArmoryRules;
            bool armoryActive = IsArmoryActive(state);
            RefreshSlots(state, rules);
            RefreshSoldiers(state);
            if (showingTeams)
            {
                RefreshTeams(state); // étape 126
            }
            else
            {
                RefreshEquipment(state, rules, armoryActive);
            }
            RefreshQuickButtons(state, rules, armoryActive); // étape 92

            CampaignArmory.GetSquad(state, squad);
            bool gate = CanLeave(state);
            string target = destination == null ? string.Empty
                : IsBaseDefense ? $"<color={ErrorColor}><b>{(destination is BaseRecaptureDestination ? "RECONQUÊTE DE LA BASE" : "DÉFENSE DE LA BASE")}</b></color>     " // étapes 56 et 123
                : $"Destination : <color={HighlightColor}>{destination.Designation}</color> ({Maps.MissionTypeRules.GetName(MissionAssignment.GetType(state, destination))})     "; // étape 168
            ProbeData probe = destination != null ? CampaignProbe.Get(state, destination.Designation) : null;
            string scouted = probe != null
                ? $"\n<color={HighlightColor}>Sonde : {CampaignProbe.FormatEnemies(probe, settings.ProbeRules, out _, out _)}</color>{FormatCondition(probe)}" : string.Empty; // étape 51
            string ally = CampaignAlliances.IsWarriorReady(state, settings.StoryRules.Alliances) && (!CampaignBaseAttack.IsUnderAttack(state) || CampaignAlphaSite.IsBaseLost(state))
                ? $" <color={HighlightColor}>+ un guerrier des Jaffas libres</color>" : string.Empty; // étape 83
            ally += CampaignVehicles.GetStatus(state) == VehicleStatus.Ready ? $" <color={HighlightColor}>+ M.A.L.P. armé</color>" : string.Empty; // étape 106
            SetText(infoLabel, $"{target}Budget : {CampaignRules.FormatBudget(state.budget)}     Équipe : {squad.Count} / {state.squadSlots.Count}{ally}{scouted}"
                + FormatAdvice(state, rules, probe)
                + (armoryActive ? string.Empty : $"\n<color={ErrorColor}>Armurerie absente ou désactivée : équipement et achats impossibles.</color>")
                + (gate ? string.Empty : $"\n<color={ErrorColor}>Salle de la porte désactivée : départ impossible.</color>"));
            if (launchButton != null)
            {
                launchButton.interactable = squad.Count > 0 && gate;
            }
        }

        /// <summary>Conseils avant le départ (étape 169), sur leur propre ligne ; vide quand il ne manque rien.</summary>
        private string FormatAdvice(CampaignState state, ArmoryRules rules, ProbeData probe)
        {
            if (destination == null || MissionPlanner.UsesTestMap(destination))
            {
                return string.Empty;
            }
            bool waiting = CampaignSquadSetup.GetHelp(state, settings.MedicalRules.Fatigue, IsBaseDefense) == SquadHelp.Complete;
            List<string> enemies = probe != null ? CampaignProbe.GetEnemies(probe, settings.ProbeRules) : null;
            string text = SquadAdvice.Format(SquadAdvice.Collect(state, MissionAssignment.GetType(state, destination), rules, waiting, enemies));
            return text.Length > 0 ? $"\n<color={AdviceColor}>{text}</color>" : string.Empty;
        }

        /// <summary>Condition vue par la sonde (étape 93) : « — Blizzard », assez court pour rester sur la ligne.</summary>
        private static string FormatCondition(ProbeData probe)
        {
            return probe.plan.condition == Maps.MissionCondition.None ? string.Empty
                : $" <color={CampaignProbe.ConditionColor}>— {Maps.MissionConditionRules.GetName(probe.plan.condition)}</color>";
        }

        /// <summary>Espace entre deux emplacements de l'équipe, en pixels.</summary>
        private const float SlotSpacing = 16f;

        /// <summary>Les emplacements se partagent toute la largeur : 4 larges, ou 6 plus étroits.</summary>
        private void LayoutSlots(int count)
        {
            if (slotButtons.Length == 0 || slotButtons[0] == null || count <= 0)
            {
                return;
            }
            var first = (RectTransform)slotButtons[0].transform;
            float margin = first.anchoredPosition.x;
            float width = (((RectTransform)first.parent).rect.width - 2f * margin - (count - 1) * SlotSpacing) / count;
            for (int i = 0; i < slotButtons.Length && i < count; i++)
            {
                if (slotButtons[i] != null)
                {
                    var rect = (RectTransform)slotButtons[i].transform;
                    rect.anchoredPosition = new Vector2(margin + i * (width + SlotSpacing), rect.anchoredPosition.y);
                    rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
                }
            }
        }

        private void RefreshSlots(CampaignState state, ArmoryRules rules)
        {
            LayoutSlots(Mathf.Min(slotButtons.Length, state.squadSlots.Count));
            for (int i = 0; i < slotButtons.Length; i++)
            {
                bool exists = i < state.squadSlots.Count;
                slotButtons[i]?.gameObject.SetActive(exists);
                if (!exists)
                {
                    continue;
                }
                SoldierRecord soldier = state.squadSlots[i] != 0 ? state.FindSoldier(state.squadSlots[i]) : null;
                string tired = CampaignFatigue.FormatPenalty(soldier, settings.MedicalRules.Fatigue); // étape 86
                string trauma = CampaignTrauma.FormatMark(soldier); // étape 96
                string text = soldier != null
                    ? $"<b>{i + 1}. {CampaignProgression.WithRank(CampaignProgression.GetRankAbbreviation(soldier, settings.ProgressionRules), soldier.FullName)}</b>\n{GetClassName(soldier.classId)}{(tired.Length > 0 ? " — " + tired : string.Empty)}{(trauma.Length > 0 ? " — " + trauma : string.Empty)}\n{CampaignArmory.FormatEquipment(soldier, rules)}"
                    : $"<b>{i + 1}. Emplacement libre</b>\n<color={MutedColor}>Choisissez un soldat dans la liste.</color>";
                if (i < slotLabels.Length)
                {
                    SetText(slotLabels[i], text);
                }
                if (slotButtons[i] != null && slotButtons[i].targetGraphic != null)
                {
                    slotButtons[i].targetGraphic.color = i == selectedSlot ? selectedSlotColor : slotColor;
                }
            }
        }

        private void RefreshSoldiers(CampaignState state)
        {
            UiList.Clear(soldierLines);
            foreach (SoldierRecord soldier in SoldierSorting.Sort(state.soldiers, state.soldierSort, GetClassName)) // étape 148 : le tri choisi dans PERSONNEL
            {
                if (!soldier.IsAlive)
                {
                    continue;
                }
                string line = $"{CampaignProgression.WithRank(CampaignProgression.GetRankAbbreviation(soldier, settings.ProgressionRules), CampaignRecruitment.FormatName(soldier.FullName, soldier.nationality, soldier.formerGod))} — {GetClassName(soldier.classId)}";
                SoldierRecord partner = settings.StoryRules?.Bonds != null ? CampaignBonds.FindPartner(state, soldier.id) : null; // étape 64
                if (partner != null)
                {
                    line += $" — <color={BondColor}>binôme de {partner.ShortName}</color>";
                }
                string tired = CampaignFatigue.Format(soldier, settings.MedicalRules.Fatigue); // étape 86
                if (tired.Length > 0 && soldier.IsAvailable)
                {
                    line += " — " + tired;
                }
                string trauma = CampaignTrauma.FormatMark(soldier); // étape 96
                if (trauma.Length > 0 && soldier.IsAvailable)
                {
                    line += " — " + trauma;
                }
                string team = CampaignTeams.FormatMark(state, soldier.id); // étape 126
                if (team.Length > 0)
                {
                    line = team + " — " + line;
                }
                int slot = CampaignArmory.FindSlot(state, soldier.id);
                if (!soldier.IsAvailable)
                {
                    UiList.AddRow(soldierLines, soldierTemplate, soldiersContent, $"<color={MutedColor}>{line} — {CampaignTeams.FormatAbsence(soldier)}</color>", null, null);
                }
                else if (slot >= 0)
                {
                    UiList.AddRow(soldierLines, soldierTemplate, soldiersContent, $"<color={HighlightColor}>{line} — emplacement {slot + 1}</color>", null, null);
                }
                else
                {
                    int id = soldier.id;
                    PersonnelRow row = UiList.AddRow(soldierLines, soldierTemplate, soldiersContent, line, () => ChooseSoldier(id), null);
                    row?.SetButtonTexts("CHOISIR", null);
                }
            }
            if (soldierLines.Count == 0)
            {
                UiList.AddLine(soldierLines, soldiersLineTemplate, soldiersContent, "Aucun soldat à la base.");
            }
        }

        private void RefreshEquipment(CampaignState state, ArmoryRules rules, bool armoryActive)
        {
            UiList.Clear(equipmentLines);
            int soldierId = selectedSlot < state.squadSlots.Count ? state.squadSlots[selectedSlot] : 0;
            SoldierRecord soldier = soldierId != 0 ? state.FindSoldier(soldierId) : null;
            if (soldier == null)
            {
                choosing = false;
                SetText(equipmentHeader, $"Emplacement {selectedSlot + 1} libre");
                UiList.AddLine(equipmentLines, equipmentLineTemplate, equipmentContent, "Choisissez un soldat dans la liste de gauche.");
                backButton?.gameObject.SetActive(false);
                SetText(messageLabel, lastMessage);
                return;
            }

            string name = CampaignProgression.WithRank(CampaignProgression.GetRankAbbreviation(soldier, settings.ProgressionRules), CampaignRecruitment.FormatName(soldier.FullName, soldier.nationality, soldier.formerGod));
            backButton?.gameObject.SetActive(true);
            if (!choosing)
            {
                SetText(equipmentHeader, $"{name} — {GetClassName(soldier.classId)}\n<color={MutedColor}>{CampaignArmory.FormatAllowedCategories(rules, soldier.classId)}</color>");
                SetText(backLabel, "RETIRER DE L'ÉQUIPE");
                AddSlotRow(state, soldier, EquipmentSlot.Weapon, rules);
                AddSlotRow(state, soldier, EquipmentSlot.Module, rules); // étape 100
                AddSlotRow(state, soldier, EquipmentSlot.Sidearm, rules);
                AddSlotRow(state, soldier, EquipmentSlot.Armor, rules);
                AddSlotRow(state, soldier, EquipmentSlot.Item, rules);
            }
            else
            {
                SetText(equipmentHeader, $"{CampaignArmory.GetSlotName(choosingSlot)} pour {name}"
                    + (choosingSlot == EquipmentSlot.Weapon ? $"\n<color={MutedColor}>{CampaignArmory.FormatAllowedCategories(rules, soldier.classId)}</color>"
                        : choosingSlot == EquipmentSlot.Sidearm ? $"\n<color={MutedColor}>Une arme de poing, un seul chargeur par mission. En mission : touche {ControlsCatalog.GetKeys("Tactical/SwapWeapon")}.</color>"
                        : choosingSlot == EquipmentSlot.Module ? $"\n<color={MutedColor}>Montée sur l'arme principale. Se trouve en mission, sur un officier ou dans une cache.</color>"
                        : string.Empty));
                SetText(backLabel, "RETOUR");
                AddChoices(state, soldier, rules, armoryActive);
            }
            SetText(messageLabel, lastMessage);
        }

        private void AddSlotRow(CampaignState state, SoldierRecord soldier, EquipmentSlot slot, ArmoryRules rules)
        {
            PersonnelRow row = UiList.AddRow(equipmentLines, equipmentTemplate, equipmentContent,
                CampaignArmory.FormatSlotLine(soldier, slot, rules), () => StartChoosing(slot), null);
            row?.SetButtonTexts("CHANGER", null);
        }

        private const float ComparedRowHeight = 92f;

        /// <summary>Ce que cet équipement change par rapport à celui que le soldat porte (étape 159) ; vide pour un objet ou une pièce d'arme.</summary>
        private string FormatComparison(string currentId, string offeredId)
        {
            ArmoryCatalog catalog = settings.ArmoryCatalog;
            if (catalog == null || string.IsNullOrEmpty(currentId))
            {
                return string.Empty;
            }
            return choosingSlot == EquipmentSlot.Armor ? EquipmentComparison.FormatArmor(catalog.FindArmor(currentId), catalog.FindArmor(offeredId))
                : choosingSlot == EquipmentSlot.Weapon || choosingSlot == EquipmentSlot.Sidearm
                    ? EquipmentComparison.FormatWeapon(catalog.FindWeapon(currentId), catalog.FindWeapon(offeredId)) : string.Empty;
        }

        private void AddChoices(CampaignState state, SoldierRecord soldier, ArmoryRules rules, bool armoryActive)
        {
            string current = CampaignArmory.GetEquipped(soldier, choosingSlot);
            int id = soldier.id;
            if (rules.CanBeEmpty(choosingSlot, soldier.classId))
            {
                string none = choosingSlot == EquipmentSlot.Armor ? "Aucune armure" : choosingSlot == EquipmentSlot.Item ? "Aucun objet"
                    : choosingSlot == EquipmentSlot.Module ? "Aucune pièce" : "Aucune seconde arme";
                PersonnelRow noneRow = UiList.AddRow(equipmentLines, equipmentTemplate, equipmentContent,
                    string.IsNullOrEmpty(current) ? $"<color={HighlightColor}>{none} — équipé</color>" : none, () => Equip(id, string.Empty), null);
                noneRow?.SetButtonTexts("ÉQUIPER", null);
                SetInteractable(noneRow?.PrimaryButton, CampaignArmory.CheckEquip(state, id, choosingSlot, string.Empty, rules, armoryActive) == EquipCheck.Ok);
            }

            int shown = 0;
            foreach (ArmoryOffer offer in rules.Offers)
            {
                if (!ArmoryRules.Fits(choosingSlot, offer) || (choosingSlot == EquipmentSlot.Weapon && !rules.IsWeaponAllowed(soldier.classId, offer))
                    || !CampaignArmory.IsListed(state, offer, current))
                {
                    continue;
                }
                shown++;
                string itemId = offer.Id;
                string text = CampaignArmory.FormatOffer(state, offer);
                string comparison = string.Empty;
                if (itemId == current)
                {
                    text = $"<color={HighlightColor}>{text} — équipé</color>";
                }
                else
                {
                    comparison = FormatComparison(current, itemId); // étape 159
                    text += comparison.Length > 0 ? "\n" + comparison : string.Empty;
                }
                PersonnelRow row = UiList.AddRow(equipmentLines, equipmentTemplate, equipmentContent, text,
                    () => Equip(id, itemId), offer.ForSale ? () => Buy(itemId) : (UnityEngine.Events.UnityAction)null);
                row?.SetButtonTexts("ÉQUIPER", "ACHETER");
                if (comparison.Length > 0 && row != null && row.TryGetComponent(out LayoutElement layout))
                {
                    layout.preferredHeight = ComparedRowHeight; // une ligne de texte de plus
                }
                SetInteractable(row?.PrimaryButton, CampaignArmory.CheckEquip(state, id, choosingSlot, itemId, rules, armoryActive) == EquipCheck.Ok);
                SetInteractable(row?.SecondaryButton, CampaignArmory.CheckBuy(state, itemId, rules, armoryActive) == BuyCheck.Ok);
            }
            if (shown == 0)
            {
                UiList.AddLine(equipmentLines, equipmentLineTemplate, equipmentContent, "Rien de disponible dans cette catégorie.");
            }
        }

        // ------------------------------------------------------------------
        // Actions
        // ------------------------------------------------------------------

        private void ChooseSoldier(int soldierId)
        {
            CampaignState state = CampaignSession.Current;
            if (state != null && CampaignArmory.AssignToSlot(state, selectedSlot, soldierId))
            {
                choosing = false;
                showingTeams = false;
                lastMessage = string.Empty;
                NotifyChanged();
            }
            Refresh();
        }

        private void StartChoosing(EquipmentSlot slot)
        {
            choosing = true;
            choosingSlot = slot;
            lastMessage = string.Empty;
            Refresh();
        }

        private void Equip(int soldierId, string itemId)
        {
            CampaignState state = CampaignSession.Current;
            if (state == null)
            {
                return;
            }
            EquipCheck check = CampaignArmory.TryEquip(state, soldierId, choosingSlot, itemId, settings.ArmoryRules, IsArmoryActive(state));
            if (check == EquipCheck.Ok)
            {
                string name = string.IsNullOrEmpty(itemId) ? "Emplacement vidé" : CampaignArmory.GetItemName(settings.ArmoryRules, itemId) + " équipé";
                lastMessage = $"<color={SuccessColor}>{name}.</color>";
                choosing = false;
                NotifyChanged();
            }
            else
            {
                lastMessage = $"<color={ErrorColor}>{CampaignArmory.FormatCheck(check)}</color>";
            }
            Refresh();
        }

        private void Buy(string itemId)
        {
            CampaignState state = CampaignSession.Current;
            if (state == null)
            {
                return;
            }
            BuyCheck check = CampaignArmory.TryBuy(state, itemId, settings.ArmoryRules, IsArmoryActive(state));
            if (check == BuyCheck.Ok)
            {
                ArmoryOffer offer = settings.ArmoryRules.Find(itemId);
                lastMessage = $"<color={SuccessColor}>Acheté : {offer.DisplayName} (−{CampaignRules.FormatBudget(offer.Price)}).</color>";
                NotifyChanged();
            }
            else
            {
                lastMessage = $"<color={ErrorColor}>{CampaignArmory.FormatCheck(check)}</color>";
            }
            Refresh();
        }

        // ------------------------------------------------------------------
        // Outils
        // ------------------------------------------------------------------

        private void NotifyChanged()
        {
            Save();
            Changed?.Invoke();
        }

        private void Save()
        {
            if (!CampaignSession.Checkpoint(SaveTrigger.Change, settings))
            {
                Debug.LogWarning(LogPrefix + "La sauvegarde automatique a échoué.", this);
            }
        }

        private bool IsArmoryActive(CampaignState state)
        {
            BaseRules.GetDisabledRooms(state.facility.rooms, settings.FindRoom, disabledRooms);
            return BaseRules.HasActiveRoom(state.facility.rooms, RoomType.Armory, disabledRooms);
        }

        /// <summary>Vrai quand on se bat dans la base (étape 56), ou pour la reprendre (étape 123) : la porte n'a pas à être composée d'ici.</summary>
        private bool IsBaseDefense => destination is BaseDefenseDestination || destination is BaseRecaptureDestination;

        private bool CanLeave(CampaignState state) => IsBaseDefense || IsGateOperational(state);

        private bool IsGateOperational(CampaignState state)
        {
            BaseRules.GetDisabledRooms(state.facility.rooms, settings.FindRoom, disabledRooms);
            return BaseRules.HasActiveRoom(state.facility.rooms, RoomType.GateRoom, disabledRooms);
        }

        private string GetClassName(string classId) => settings.GetClassName(classId);

        private static void SetInteractable(Button button, bool interactable)
        {
            if (button != null)
            {
                button.interactable = interactable;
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
