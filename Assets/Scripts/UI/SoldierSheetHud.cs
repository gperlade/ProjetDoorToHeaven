using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Fiche d'un soldat (étape 37), ouverte par le bouton FICHE de la fenêtre PERSONNEL :
    /// - à gauche : identité, état, expérience, caractéristiques, équipement, compétences de la classe ;
    /// - à droite : l'arbre de compétences complet de sa classe, une ligne par promotion. Les compétences acquises sont
    ///   en or, celles à choisir en bleu, celles d'un grade pas encore atteint en gris, celles qui ne sont plus accessibles
    ///   (autre choix du même rang, autre spécialisation) assombries ;
    /// - en bas : le détail de la compétence cliquée, et le bouton CHOISIR quand elle est proposée à une promotion en attente.
    /// Les cases de l'arbre sont créées à l'ouverture, d'après le modèle nodeTemplate.
    /// OUTIL DE TEST PROVISOIRE : le bouton « +10 XP (TEST) » donne de l'expérience au soldat pour essayer les promotions
    /// sans jouer de missions. Pour le retirer : supprimer debugXpButton, ConfigureDebugXp, GiveDebugXp et le bouton
    /// « DebugXpButton » de CampaignScenesBuilder.BuildSoldierSheet.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class SoldierSheetHud : MonoBehaviour
    {
        private const string LogPrefix = "[SoldierSheetHud] ";
        private const string HeadingColor = "#E0B45A";
        private const string NoteColor = "#B8C0C8";
        private const float RankColumnWidth = 170f;
        private const float CellGap = 8f;
        private const int DebugXpAmount = 10;

        [SerializeField] private CampaignSettings settings;
        [SerializeField] private GameObject panel;
        [SerializeField] private Button closeButton;
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text infoLabel;

        [Header("Arbre")]
        [SerializeField] private RectTransform treeArea;
        [Tooltip("Modèle d'une case de l'arbre : bouton avec une image et un texte.")]
        [SerializeField] private Button nodeTemplate;
        [Tooltip("Modèle du nom de grade, à gauche de chaque ligne.")]
        [SerializeField] private Text rankLabelTemplate;
        [SerializeField] private Text detailsLabel;
        [SerializeField] private Button chooseButton;
        [Tooltip("Outil de test provisoire : donne 10 XP au soldat.")]
        [SerializeField] private Button debugXpButton;

        [Header("Couleurs des cases")]
        [SerializeField] private Color acquiredColor = new Color(0.72f, 0.55f, 0.18f, 1f);
        [SerializeField] private Color availableColor = new Color(0.18f, 0.42f, 0.66f, 1f);
        [SerializeField] private Color lockedColor = new Color(0.22f, 0.23f, 0.26f, 1f);
        [SerializeField] private Color notChosenColor = new Color(0.12f, 0.12f, 0.14f, 1f);

        private readonly List<GameObject> spawned = new List<GameObject>();
        private readonly List<SkillTreeNode> scratchNodes = new List<SkillTreeNode>();
        private readonly List<SkillModifier> scratchModifiers = new List<SkillModifier>();
        private int soldierId = -1;
        private string selectedNodeId;

        /// <summary>Prévient que le soldat a changé depuis la fiche (compétence choisie, XP de test) : la liste du personnel est à mettre à jour.</summary>
        public event Action SoldierChanged;

        public bool IsOpen => panel != null && panel.activeSelf;

        /// <summary>Réglages appliqués par les outils d'éditeur.</summary>
        public void Configure(CampaignSettings campaignSettings, GameObject panelRoot, Button close, Text title, Text info,
            RectTransform tree, Button node, Text rankLabel, Text details, Button choose)
        {
            settings = campaignSettings;
            panel = panelRoot;
            closeButton = close;
            titleLabel = title;
            infoLabel = info;
            treeArea = tree;
            nodeTemplate = node;
            rankLabelTemplate = rankLabel;
            detailsLabel = details;
            chooseButton = choose;
        }

        /// <summary>Outil de test provisoire : bouton « +10 XP (TEST) ».</summary>
        public void ConfigureDebugXp(Button button)
        {
            debugXpButton = button;
        }

        private void Awake()
        {
            panel?.SetActive(false);
            nodeTemplate?.gameObject.SetActive(false);
            rankLabelTemplate?.gameObject.SetActive(false);
        }

        private void OnEnable()
        {
            closeButton?.onClick.AddListener(Close);
            chooseButton?.onClick.AddListener(ChooseSelected);
            debugXpButton?.onClick.AddListener(GiveDebugXp);
        }

        private void OnDisable()
        {
            closeButton?.onClick.RemoveListener(Close);
            chooseButton?.onClick.RemoveListener(ChooseSelected);
            debugXpButton?.onClick.RemoveListener(GiveDebugXp);
        }

        /// <summary>Ouvre la fiche d'un soldat de la campagne en cours.</summary>
        public void Open(int id)
        {
            SoldierRecord soldier = CampaignSession.Current?.FindSoldier(id);
            if (soldier == null || panel == null || settings == null)
            {
                return;
            }
            soldierId = id;
            selectedNodeId = null;
            selectedPower = null;
            showsAncients = false;
            confirmsRetraining = false;
            CreateStoryButton(); // étape 166
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
            Refresh();
        }

        public void Close()
        {
            Clear();
            soldierId = -1;
            panel?.SetActive(false);
        }

        private void Refresh()
        {
            SoldierRecord soldier = CampaignSession.Current?.FindSoldier(soldierId);
            if (soldier == null)
            {
                Close();
                return;
            }
            ProgressionRules rules = settings.ProgressionRules;
            IReadOnlyList<SkillTreeNode> tree = CampaignProgression.GetSkillTree(soldier, rules);

            // Compétence montrée en bas : celle cliquée, sinon la première à choisir.
            if (selectedNodeId == null && tree != null && CampaignProgression.TryGetChoiceOptions(soldier, rules, scratchNodes))
            {
                selectedNodeId = scratchNodes[0].id;
            }

            SetText(titleLabel, "FICHE — " + CampaignProgression.FormatRankedName(soldier, rules).ToUpperInvariant());
            SetText(infoLabel, FormatInfo(soldier));
            RefreshTreatment(soldier); // étape 96
            RefreshSarcophagus(soldier); // étape 115
            if (!RefreshAncients(soldier)) // étape 91
            {
                BuildTree(soldier, tree, rules);
                RefreshDetails(soldier, tree, rules);
            }
            if (debugXpButton != null)
            {
                // Grisé au grade maximal : l'expérience n'y sert plus.
                debugXpButton.interactable = soldier.IsAlive && soldier.rank < rules.MaxRank;
            }
        }

        // ------------------------------------------------------------------
        // Colonne de gauche
        // ------------------------------------------------------------------

        private string FormatInfo(SoldierRecord soldier)
        {
            ProgressionRules rules = settings.ProgressionRules;
            SoldierClassData classData = settings.FindClass(soldier.classId);
            var text = new StringBuilder();
            text.Append("<b>").Append(soldier.FullName).Append("</b>\n");
            text.Append(classData != null ? classData.DisplayName : soldier.classId).Append(" — ")
                .Append(CampaignProgression.GetRankTitle(soldier, soldier.rank, rules).name).Append('\n');
            if (!string.IsNullOrEmpty(soldier.formerGod))
            {
                text.Append("Ancien maître : ").Append(soldier.formerGod).Append('\n');
            }
            else if (!string.IsNullOrEmpty(soldier.nationality))
            {
                text.Append("Nationalité : ").Append(soldier.nationality).Append('\n');
            }
            text.Append("État : ").Append(FormatStatus(soldier)).Append('\n');
            text.Append(CampaignRecruitment.FormatMissions(soldier.missions)).Append(" — ").Append(MissionReportText.FormatKills(soldier.kills)).Append('\n');
            string career = Combat.CombatHonours.FormatCareer(soldier.combat); // étape 156
            if (career.Length > 0)
            {
                text.Append(career).Append('\n');
            }
            text.Append(CampaignProgression.FormatProgress(soldier, rules)).Append('\n');
            string trauma = CampaignTrauma.FormatSheet(soldier); // étape 96
            if (trauma.Length > 0)
            {
                text.Append(trauma).Append('\n');
            }
            string medals = CampaignMedals.FormatSheet(soldier); // étape 144
            if (medals.Length > 0)
            {
                text.Append(medals).Append('\n');
            }
            string host = CampaignHosts.FormatSheet(soldier); // étape 162
            if (host.Length > 0)
            {
                text.Append(host).Append('\n');
            }
            string bond = CampaignBonds.FormatSheet(CampaignSession.Current, soldier.id, settings.StoryRules?.Bonds); // étape 64
            if (bond.Length > 0)
            {
                text.Append(bond).Append('\n');
            }

            AppendSection(text, "CARACTÉRISTIQUES");
            int health = (classData != null ? classData.MaxHealth : 0) + CampaignProgression.GetHealthBonus(soldier, rules) + soldier.talent.health;
            CampaignProgression.CollectModifiers(soldier, rules, scratchModifiers);
            CampaignMedals.CollectModifiers(soldier, scratchModifiers); // étape 144
            CampaignHosts.CollectModifiers(soldier, scratchModifiers); // étape 162
            health += SkillTreeRules.Sum(scratchModifiers, PerkType.Health);
            int aim = CampaignProgression.GetAimBonus(soldier, rules) + SkillTreeRules.Sum(scratchModifiers, PerkType.Aim) + soldier.talent.aim;
            CampaignOption options = CampaignSession.Current != null ? CampaignSession.Current.options : CampaignOption.None; // étape 113
            text.Append("Points de vie : ").Append(CampaignOptionRules.ScaleHealth(options, Mathf.Max(1, health))).Append('\n');
            text.Append("Précision : ").Append(aim >= 0 ? "+" : "−").Append(Mathf.Abs(aim)).Append(" % (grade, compétences, décorations)\n");
            string talent = CampaignTalents.Format(soldier.talent);
            if (talent.Length > 0)
            {
                text.Append("De nature : ").Append(talent).Append('\n');
            }
            string summary = SkillTreeText.FormatSummary(scratchModifiers);
            if (summary.Length > 0)
            {
                text.Append("<color=").Append(NoteColor).Append(">En tout : ").Append(summary).Append("</color>\n");
            }

            AppendSection(text, "ÉQUIPEMENT");
            ArmoryCatalog catalog = settings.ArmoryCatalog;
            if (catalog != null)
            {
                WeaponData weapon = catalog.FindWeapon(soldier.weaponId);
                ArmorData armor = catalog.FindArmor(soldier.armorId);
                ItemData item = catalog.FindItem(soldier.itemId);
                text.Append("Arme : ").Append(weapon != null ? weapon.DisplayName : classData?.Weapon != null ? classData.Weapon.DisplayName : "—").Append('\n');
                ItemData module = catalog.FindItem(soldier.moduleId); // étape 100
                if (module != null)
                {
                    text.Append("Pièce d'arme : ").Append($"{module.DisplayName} ({module.FormatStats()})").Append('\n');
                }
                WeaponData sidearm = catalog.FindWeapon(soldier.sidearmId);
                text.Append("Seconde arme : ").Append(sidearm != null ? sidearm.DisplayName : "aucune").Append('\n');
                text.Append("Armure : ").Append(armor == null ? "aucune" : armor.IsSpecial ? $"{armor.DisplayName} ({armor.FormatStats()})" : armor.DisplayName).Append('\n');
                text.Append("Objet : ").Append(item != null ? $"{item.DisplayName} ({item.FormatStats()})" : "aucun").Append('\n');
            }

            AppendSection(text, "COMPÉTENCES");
            if (classData?.ActiveSkill != null)
            {
                text.Append("<b>").Append(classData.ActiveSkill.DisplayName).Append("</b> (touche ").Append(SkillHud.GetSlotKey(UnitSkills.ClassSlot)).Append(")\n");
            }
            SkillData special = CampaignProgression.GetSpecialSkill(soldier, rules);
            if (special != null)
            {
                text.Append("<b>").Append(special.DisplayName).Append("</b> (touche ").Append(SkillHud.GetSlotKey(UnitSkills.SpecialSlot)).Append(") — ")
                    .Append(CampaignProgression.GetSpecializationName(soldier, rules)).Append('\n');
            }
            if (soldier.gene == AncientGeneStatus.Carrier && Ancients != null)
            {
                text.Append("<color=#7FD8E8><b>Gène des Anciens</b></color> — ").Append(CampaignAncients.FormatProgress(soldier, Ancients)).Append('\n');
            }
            if (classData?.Passive != null)
            {
                text.Append("Passif : <b>").Append(classData.Passive.DisplayName).Append("</b>\n");
            }
            return text.ToString().TrimEnd('\n');
        }

        private string FormatStatus(SoldierRecord soldier)
        {
            switch (soldier.status)
            {
                case SoldierStatus.Wounded:
                    CampaignState state = CampaignSession.Current;
                    MedicalRules medical = settings.MedicalRules;
                    int beds = CampaignMedical.GetBeds(state, medical);
                    return CampaignMedical.FormatWound(soldier, CampaignMedical.HasBed(state, soldier, beds), medical, CampaignMedical.GetBedSpeed(state, medical));
                case SoldierStatus.Dead:
                    return "mort";
                case SoldierStatus.Away:
                    return "en expédition";
                case SoldierStatus.Captured:
                    return "aux mains de l'ennemi";
                default:
                    string tired = CampaignFatigue.Format(soldier, settings.MedicalRules.Fatigue); // étape 86
                    return tired.Length > 0 ? "disponible — " + tired : "disponible";
            }
        }

        // ------------------------------------------------------------------
        // Arbre
        // ------------------------------------------------------------------

        private void Clear()
        {
            foreach (GameObject item in spawned)
            {
                if (item != null)
                {
                    // DestroyImmediate seulement hors jeu (outils d'éditeur) : en jeu, Destroy.
                    if (Application.isPlaying)
                    {
                        Destroy(item);
                    }
                    else
                    {
                        DestroyImmediate(item);
                    }
                }
            }
            spawned.Clear();
        }

        /// <summary>
        /// Une ligne par rang : le nom du grade à gauche, puis les compétences. Avant la spécialisation, les choix se partagent
        /// toute la largeur ; ensuite, la spécialisation 1 occupe la moitié gauche et la 2 la moitié droite.
        /// </summary>
        private void BuildTree(SoldierRecord soldier, IReadOnlyList<SkillTreeNode> tree, ProgressionRules rules)
        {
            Clear();
            if (treeArea == null || nodeTemplate == null)
            {
                return;
            }
            if (tree == null)
            {
                Text message = AddLabel("Cette classe n'a pas encore d'arbre de compétences.\n"
                    + CampaignProgression.FormatSkills(soldier, rules), 0f, 0f, treeArea.rect.width, 120f, TextAnchor.UpperLeft);
                message.fontStyle = FontStyle.Normal;
                return;
            }

            int maxRank = rules.MaxRank;
            int specializationRank = GetSpecializationRank(tree);
            float width = treeArea.rect.width;
            float rowHeight = (treeArea.rect.height - CellGap * (maxRank - 1)) / Mathf.Max(1, maxRank);
            float nodesLeft = RankColumnWidth + CellGap;
            float nodesWidth = width - nodesLeft;
            float half = (nodesWidth - CellGap) / 2f;

            for (int rank = 1; rank <= maxRank; rank++)
            {
                float y = (rank - 1) * (rowHeight + CellGap);
                RankTitle title = CampaignProgression.GetRankTitle(soldier, rank, rules);
                string rankText = $"<b>{title.name}</b>";
                if (rank == specializationRank)
                {
                    rankText += "\n<size=15>Spécialisation</size>";
                }
                AddLabel(rankText, 0f, y, RankColumnWidth, rowHeight, TextAnchor.MiddleLeft);

                scratchNodes.Clear();
                bool branched = false;
                foreach (SkillTreeNode node in tree)
                {
                    if (node != null && node.rank == rank)
                    {
                        scratchNodes.Add(node);
                        branched |= node.branch > 0;
                    }
                }
                if (!branched)
                {
                    PlaceNodes(soldier, tree, scratchNodes, -1, nodesLeft, nodesWidth, y, rowHeight);
                }
                else
                {
                    PlaceNodes(soldier, tree, scratchNodes, 1, nodesLeft, half, y, rowHeight);
                    PlaceNodes(soldier, tree, scratchNodes, 2, nodesLeft + half + CellGap, half, y, rowHeight);
                }
            }
        }

        /// <summary>Place côte à côte les compétences de la branche demandée (-1 : toutes ; 1 : branches 0 et 1 ; 2 : branche 2).</summary>
        private void PlaceNodes(SoldierRecord soldier, IReadOnlyList<SkillTreeNode> tree, List<SkillTreeNode> nodes, int branch,
            float left, float width, float y, float height)
        {
            int count = 0;
            foreach (SkillTreeNode node in nodes)
            {
                if (IsInColumn(node, branch))
                {
                    count++;
                }
            }
            if (count == 0)
            {
                return;
            }
            float cellWidth = (width - CellGap * (count - 1)) / count;
            int index = 0;
            foreach (SkillTreeNode node in nodes)
            {
                if (!IsInColumn(node, branch))
                {
                    continue;
                }
                AddNode(soldier, tree, node, left + index * (cellWidth + CellGap), y, cellWidth, height);
                index++;
            }
        }

        private static bool IsInColumn(SkillTreeNode node, int branch)
        {
            return branch < 0 || (branch == 1 ? node.branch <= 1 : node.branch == branch);
        }

        private void AddNode(SoldierRecord soldier, IReadOnlyList<SkillTreeNode> tree, SkillTreeNode node, float x, float y, float width, float height)
        {
            Button cell = Instantiate(nodeTemplate, treeArea);
            cell.gameObject.SetActive(true);
            cell.name = "Node_" + node.id;
            Place((RectTransform)cell.transform, x, y, width, height);
            SkillNodeState state = CampaignProgression.GetNodeState(soldier, tree, node);
            bool offered = CampaignTactics.IsOffered(soldier, node, settings.ProgressionRules); // étape 114
            if (cell.targetGraphic != null)
            {
                cell.targetGraphic.color = offered ? OfferColor : GetStateColor(state);
            }
            Text label = cell.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                label.text = offered ? FormatOffer(node) : FormatNodeLabel(node, state);
                label.color = state == SkillNodeState.NotChosen && !offered ? new Color(0.55f, 0.55f, 0.58f) : Color.white;
            }
            // Case choisie dans l'arbre : cadre clair.
            if (cell.TryGetComponent(out Outline outline))
            {
                outline.enabled = node.id == selectedNodeId;
            }
            string id = node.id;
            cell.onClick.AddListener(() => SelectNode(id));
            spawned.Add(cell.gameObject);
        }

        private Text AddLabel(string text, float x, float y, float width, float height, TextAnchor alignment)
        {
            if (rankLabelTemplate == null)
            {
                return null;
            }
            Text label = Instantiate(rankLabelTemplate, treeArea);
            label.gameObject.SetActive(true);
            label.alignment = alignment;
            label.text = text;
            Place(label.rectTransform, x, y, width, height);
            spawned.Add(label.gameObject);
            return label;
        }

        /// <summary>Place un élément dans la zone de l'arbre, en partant du coin haut gauche.</summary>
        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private Color GetStateColor(SkillNodeState state)
        {
            switch (state)
            {
                case SkillNodeState.Acquired: return acquiredColor;
                case SkillNodeState.Available: return availableColor;
                case SkillNodeState.NotChosen: return notChosenColor;
                default: return lockedColor;
            }
        }

        /// <summary>Rang de la spécialisation : celui des compétences qui donnent une compétence active dans une branche (3 par défaut).</summary>
        private static int GetSpecializationRank(IReadOnlyList<SkillTreeNode> tree)
        {
            foreach (SkillTreeNode node in tree)
            {
                if (node != null && node.branch > 0 && node.activeSkill != null)
                {
                    return node.rank;
                }
            }
            return 3;
        }

        /// <summary>Texte d'une case (public pour les tests) : nom, puis l'état en petit (« ACQUISE », « À CHOISIR »…).</summary>
        public static string FormatNodeLabel(SkillTreeNode node, SkillNodeState state)
        {
            if (node == null)
            {
                return string.Empty;
            }
            string name = "<b>" + node.displayName + "</b>";
            if (node.activeSkill != null)
            {
                name += "\n<size=14>" + node.activeSkill.DisplayName + " (" + SkillHud.GetSlotKey(UnitSkills.SpecialSlot) + ")</size>";
            }
            return name + "\n<size=14>" + FormatState(state) + "</size>";
        }

        /// <summary>État affiché d'une compétence de l'arbre.</summary>
        public static string FormatState(SkillNodeState state)
        {
            switch (state)
            {
                case SkillNodeState.Acquired: return "ACQUISE";
                case SkillNodeState.Available: return "À CHOISIR";
                case SkillNodeState.NotChosen: return "NON RETENUE";
                default: return "VERROUILLÉE";
            }
        }

        // ------------------------------------------------------------------
        // Détail et choix
        // ------------------------------------------------------------------

        private void SelectNode(string id)
        {
            selectedNodeId = id;
            confirmsRetraining = false;
            Refresh();
        }

        private void RefreshDetails(SoldierRecord soldier, IReadOnlyList<SkillTreeNode> tree, ProgressionRules rules)
        {
            SkillTreeNode node = SkillTreeRules.FindNode(tree, selectedNodeId);
            SkillNodeState state = node != null ? CampaignProgression.GetNodeState(soldier, tree, node) : SkillNodeState.Locked;
            if (chooseButton != null)
            {
                chooseButton.gameObject.SetActive(node != null && state == SkillNodeState.Available);
            }
            string offer = RefreshLearning(soldier, node) + RefreshRetraining(soldier, node, state); // étapes 114 et 148
            if (node == null)
            {
                SetText(detailsLabel, tree == null
                    ? string.Empty
                    : "Cliquez sur une compétence de l'arbre pour voir son effet.\n"
                        + $"<color={NoteColor}>Or : acquise · Bleu : à choisir · Gris : grade pas encore atteint · Vert : à apprendre · Sombre : non retenue.</color>\n" + FormatPool() + offer);
                return;
            }
            SetText(detailsLabel, FormatNodeDetails(node, state, CampaignProgression.GetRankTitle(soldier, node.rank, rules).name) + offer);
        }

        /// <summary>Détail d'une compétence (public pour les tests) : nom, grade, état, effet et compétence active donnée.</summary>
        public static string FormatNodeDetails(SkillTreeNode node, SkillNodeState state, string rankName)
        {
            if (node == null)
            {
                return string.Empty;
            }
            var text = new StringBuilder();
            text.Append("<b><color=").Append(HeadingColor).Append('>').Append(node.displayName.ToUpperInvariant()).Append("</color></b>  ")
                .Append("<size=18>").Append(rankName).Append(node.branch > 0 ? " · spécialisation " + node.branch : string.Empty)
                .Append(" · ").Append(FormatState(state).ToLowerInvariant()).Append("</size>\n");
            text.Append(node.description);
            SkillData skill = node.activeSkill;
            if (skill != null)
            {
                text.Append("\n<color=").Append(NoteColor).Append(">Compétence active (touche ").Append(SkillHud.GetSlotKey(UnitSkills.SpecialSlot)).Append(") : <b>").Append(skill.DisplayName).Append("</b> — coût ")
                    .Append(skill.ActionPointCost == 0 ? "gratuit" : skill.ActionPointCost + (skill.ActionPointCost > 1 ? " points" : " point"));
                if (skill.CooldownTurns > 0)
                {
                    text.Append(", repos ").Append(skill.CooldownTurns).Append(skill.CooldownTurns > 1 ? " tours" : " tour");
                }
                if (skill.HasLimitedUses)
                {
                    text.Append(", ").Append(skill.UsesPerMission).Append(skill.UsesPerMission > 1 ? " fois" : " fois").Append(" par mission");
                }
                text.Append(".\n").Append(skill.Description).Append("</color>");
            }
            if (state == SkillNodeState.Available)
            {
                text.Append("\n<color=").Append(HeadingColor).Append(">Choix définitif.</color>");
            }
            return text.ToString();
        }

        private void ChooseSelected()
        {
            CampaignState state = CampaignSession.Current;
            SoldierRecord soldier = state?.FindSoldier(soldierId);
            if (soldier == null || string.IsNullOrEmpty(selectedNodeId))
            {
                return;
            }
            if (!CampaignProgression.TryChooseNode(soldier, selectedNodeId, settings.ProgressionRules))
            {
                Debug.LogWarning(LogPrefix + $"La compétence « {selectedNodeId} » ne peut pas être choisie maintenant.", this);
                return;
            }
            if (!CampaignSession.Checkpoint(SaveTrigger.Change, settings))
            {
                Debug.LogWarning(LogPrefix + "La sauvegarde automatique a échoué.", this);
            }
            selectedNodeId = null; // la prochaine promotion en attente, s'il y en a une, est montrée
            SoldierChanged?.Invoke();
            Refresh();
        }

        /// <summary>Outil de test provisoire : +10 XP, avec promotion si un seuil est franchi (la compétence se choisit ensuite dans l'arbre).</summary>
        private void GiveDebugXp()
        {
            SoldierRecord soldier = CampaignSession.Current?.FindSoldier(soldierId);
            if (soldier == null)
            {
                return;
            }
            int ranks = CampaignProgression.GrantExperience(soldier, DebugXpAmount, settings.ProgressionRules);
            Debug.Log(LogPrefix + $"Test : +{DebugXpAmount} XP pour {soldier.name} ({soldier.xp} XP" + (ranks > 0 ? $", +{ranks} grade(s))." : ")."), this);
            if (!CampaignSession.Checkpoint(SaveTrigger.Change, settings))
            {
                Debug.LogWarning(LogPrefix + "La sauvegarde automatique a échoué.", this);
            }
            if (ranks > 0)
            {
                selectedNodeId = null; // la compétence à choisir est montrée en bas
            }
            SoldierChanged?.Invoke();
            Refresh();
        }

        private static void AppendSection(StringBuilder text, string title)
        {
            text.Append("\n<color=").Append(HeadingColor).Append("><b>").Append(title).Append("</b></color>\n");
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
