using System.Text;
using DoorToHeaven.Core;
using DoorToHeaven.Skills;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Interface des compétences actives, placée sur le Canvas "TacticalHud" :
    /// - bouton de la compétence de la classe du soldat sélectionné, à la fin de la ligne d'actions (« SOINS ×2 (6) »,
    ///   « REPOS 2 » pendant le repos, « ANNULER (Échap) » pendant le choix) ; caché si le soldat n'a pas de compétence ;
    /// - bouton de la compétence de sa spécialisation (étape 37, touche 8), caché s'il n'en a pas ;
    /// - bouton de son pouvoir des Anciens (étape 91, touche F), créé au lancement ;
    /// - panneau d'aide au-dessus de la ligne pendant l'Assaut éclair et le choix d'un allié.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SkillHud : MonoBehaviour
    {
        private const string CancelButtonLabel = "ANNULER\n<size=16>(Échap)</size>";

        [Tooltip("Compétences actives. Si vide, celles de la scène sont recherchées.")]
        [SerializeField] private SkillController skills;

        [Header("Panneau d'aide")]
        [SerializeField] private GameObject panel;
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text detailsLabel;
        [SerializeField] private Text hintLabel;

        [Header("Bouton")]
        [SerializeField] private Button skillButton;
        [SerializeField] private Text skillButtonText;

        [Header("Bouton de la spécialisation (étape 37)")]
        [SerializeField] private Button specialButton;
        [SerializeField] private Text specialButtonText;

        // Bouton du pouvoir des Anciens (étape 91), copie du précédent.
        private Button ancientButton;
        private Text ancientButtonText;
        private static readonly Color AncientColor = new Color(0.13f, 0.36f, 0.47f, 0.95f);

        private readonly StringBuilder builder = new StringBuilder();
        // Dernier texte écrit sur chaque bouton : il n'est réécrit que si quelque chose change.
        private readonly SkillData[] shownSkills = new SkillData[UnitSkills.SlotCount];
        private readonly int[] shownUses = { int.MinValue, int.MinValue, int.MinValue };
        private readonly int[] shownRests = { -1, -1, -1 };
        private readonly bool[] shownChoosing = new bool[UnitSkills.SlotCount];

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(SkillController controller, GameObject panelRoot, Text title, Text details, Text hint,
            Button button, Text buttonText)
        {
            skills = controller;
            panel = panelRoot;
            titleLabel = title;
            detailsLabel = details;
            hintLabel = hint;
            skillButton = button;
            skillButtonText = buttonText;
        }

        /// <summary>Réglages appliqués par les outils d'éditeur : bouton de la compétence de spécialisation (touche 8).</summary>
        public void ConfigureSpecial(Button button, Text buttonText)
        {
            specialButton = button;
            specialButtonText = buttonText;
        }

        /// <summary>Barre qui contient les boutons d'action (null si la scène n'en a pas).</summary>
        internal RectTransform ActionBar => skillButton != null ? skillButton.transform.parent as RectTransform : null;

        /// <summary>Touche affichée sur le bouton d'un emplacement.</summary>
        public static string GetSlotKey(int slot)
        {
            return ControlsCatalog.GetKeys(slot == UnitSkills.AncientSlot ? "Tactical/Ancient"
                : slot == UnitSkills.SpecialSlot ? "Tactical/Skill2" : "Tactical/Skill");
        }

        /// <summary>
        /// Texte du bouton (public pour les tests) : nom de la compétence, nombre d'utilisations s'il est limité,
        /// puis la touche, ou le repos restant.
        /// </summary>
        public static string FormatButtonLabel(string skillName, int usesLeft, int restTurnsLeft)
        {
            return FormatButtonLabel(skillName, usesLeft, restTurnsLeft, GetSlotKey(UnitSkills.ClassSlot));
        }

        /// <summary>Texte du bouton, avec la touche de l'emplacement (« 6 » ou « 8 » au départ).</summary>
        public static string FormatButtonLabel(string skillName, int usesLeft, int restTurnsLeft, string key)
        {
            string name = string.IsNullOrEmpty(skillName) ? "COMPÉTENCE" : skillName.ToUpperInvariant();
            if (usesLeft >= 0)
            {
                name += " ×" + usesLeft;
            }
            string second = restTurnsLeft > 0 ? "REPOS " + restTurnsLeft : "(" + key + ")";
            return name + "\n<size=16>" + second + "</size>";
        }

        private void Awake()
        {
            if (skills == null)
            {
                skills = FindAnyObjectByType<SkillController>();
            }
            if (skills == null)
            {
                Debug.LogError("[SkillHud] Aucun SkillController trouvé : l'interface des compétences est désactivée.", this);
                enabled = false;
            }
            if (specialButton != null)
            {
                ancientButton = RuntimeUi.CloneButton(specialButton, specialButton.transform.parent, "AncientSkillButton", string.Empty);
                ancientButton.transform.SetSiblingIndex(specialButton.transform.GetSiblingIndex() + 1);
                ancientButtonText = ancientButton.GetComponentInChildren<Text>(true);
                if (ancientButton.TryGetComponent(out Image image))
                {
                    image.color = AncientColor;
                }
                ancientButton.onClick.AddListener(OnAncientButtonClicked);
            }
        }

        private void OnEnable()
        {
            skills.ChoiceStarted += RefreshPanel;
            skills.ChoiceEnded += RefreshPanel;
            skills.CandidatesChanged += RefreshPanel;
            KeyBindings.Changed += ForgetShownLabels;
            if (skillButton != null)
            {
                skillButton.onClick.AddListener(OnSkillButtonClicked);
            }
            if (specialButton != null)
            {
                specialButton.onClick.AddListener(OnSpecialButtonClicked);
            }
            RefreshPanel();
        }

        private void OnDisable()
        {
            skills.ChoiceStarted -= RefreshPanel;
            skills.ChoiceEnded -= RefreshPanel;
            skills.CandidatesChanged -= RefreshPanel;
            KeyBindings.Changed -= ForgetShownLabels;
            if (skillButton != null)
            {
                skillButton.onClick.RemoveListener(OnSkillButtonClicked);
            }
            if (specialButton != null)
            {
                specialButton.onClick.RemoveListener(OnSpecialButtonClicked);
            }
        }

        private void Update()
        {
            UnitSkills unitSkills = skills.SelectedUnitSkills;
            int choosingSlot = skills.IsChoosing ? skills.ChoosingSlot : -1;
            RefreshButton(skillButton, skillButtonText, UnitSkills.ClassSlot, unitSkills, choosingSlot);
            RefreshButton(specialButton, specialButtonText, UnitSkills.SpecialSlot, unitSkills, choosingSlot);
            RefreshButton(ancientButton, ancientButtonText, UnitSkills.AncientSlot, unitSkills, choosingSlot);
        }

        /// <summary>
        /// Bouton d'un emplacement : visible si le soldat a cette compétence (ou si elle est en cours de choix),
        /// « ANNULER » pendant son choix, grisé pendant le choix de l'autre compétence.
        /// </summary>
        private void RefreshButton(Button button, Text label, int slot, UnitSkills unitSkills, int choosingSlot)
        {
            if (button == null)
            {
                return;
            }

            SkillData skill = unitSkills != null ? unitSkills.GetSkill(slot) : null;
            bool choosing = choosingSlot == slot;
            bool visible = skill != null || choosing;
            if (button.gameObject.activeSelf != visible)
            {
                button.gameObject.SetActive(visible);
            }
            if (!visible)
            {
                return;
            }

            bool interactable = choosing || (choosingSlot < 0 && skills.CanUseSkillAt(slot));
            if (button.interactable != interactable)
            {
                button.interactable = interactable;
            }

            // Le texte n'est réécrit que si la compétence, ses utilisations, son repos ou le choix changent.
            int uses = unitSkills != null ? unitSkills.GetUsesLeft(slot) : -1;
            int rest = unitSkills != null ? unitSkills.GetRestTurnsLeft(slot, skills.CurrentTurn) : 0;
            if (skill != shownSkills[slot] || uses != shownUses[slot] || rest != shownRests[slot] || choosing != shownChoosing[slot])
            {
                shownSkills[slot] = skill;
                shownUses[slot] = uses;
                shownRests[slot] = rest;
                shownChoosing[slot] = choosing;
                if (label != null)
                {
                    label.text = choosing
                        ? CancelButtonLabel
                        : FormatButtonLabel(skill != null ? skill.DisplayName : null, uses, rest, GetSlotKey(slot));
                }
            }
        }

        /// <summary>Touche changée dans les options : les textes des boutons seront réécrits à la prochaine image.</summary>
        private void ForgetShownLabels()
        {
            for (int slot = 0; slot < UnitSkills.SlotCount; slot++)
            {
                shownUses[slot] = int.MinValue;
            }
        }

        private void OnSkillButtonClicked()
        {
            OnSlotButtonClicked(UnitSkills.ClassSlot);
        }

        private void OnSpecialButtonClicked()
        {
            OnSlotButtonClicked(UnitSkills.SpecialSlot);
        }

        private void OnAncientButtonClicked()
        {
            OnSlotButtonClicked(UnitSkills.AncientSlot);
        }

        private void OnSlotButtonClicked(int slot)
        {
            if (skills.IsChoosing)
            {
                skills.CancelSkill();
            }
            else
            {
                skills.TryStartSkill(slot);
            }

            // Sinon la touche Entrée (« Submit » de l'interface) cliquerait à nouveau sur le bouton.
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        /// <summary>Panneau d'aide : visible pendant l'Assaut éclair et le choix d'un allié (les compétences de visée utilisent la visée).</summary>
        private void RefreshPanel()
        {
            SkillData skill = skills.ChoosingSkill;
            bool show = skills.User != null && skill != null;
            if (panel != null)
            {
                panel.SetActive(show);
            }
            if (!show)
            {
                return;
            }

            builder.Clear();
            if (!string.IsNullOrEmpty(skill.Description))
            {
                builder.Append(skill.Description).Append('\n');
            }
            switch (skill.Kind)
            {
                case SkillKind.AssaultMove:
                    builder.Append("Clic droit sur une case bleue : déplacement, puis visée pour un tir sans coût supplémentaire.");
                    break;
                case SkillKind.Heal:
                    if (skills.IsSkillMoveInProgress)
                    {
                        builder.Append("Déplacement en cours…");
                    }
                    else
                    {
                        builder.Append(skills.Candidates.Count > 0
                            ? "Cliquez sur un soldat blessé entouré en vert (lui-même ou un voisin)."
                            : "Aucun blessé à côté.");
                        if (skills.CanMoveBeforeSkill)
                        {
                            builder.Append(" Clic droit sur une case bleue : s'approcher d'abord (1 point de plus, 2 au total).");
                        }
                    }
                    break;
                case SkillKind.Coordination:
                    builder.Append("Cliquez sur un allié entouré en vert (en vue, à ")
                        .Append(Mathf.RoundToInt(GetRange(skill))).Append(" cases ou moins).");
                    break;
                case SkillKind.AncientHealing:
                    builder.Append("Cliquez sur un soldat entouré en vert, blessé ou à terre : lui-même, ou un allié en vue à ")
                        .Append(Mathf.RoundToInt(GetRange(skill))).Append(" cases ou moins.");
                    break;
                case SkillKind.Shield:
                case SkillKind.AncientShield:
                    builder.Append("Cliquez sur un soldat entouré en vert : lui-même, ou un allié en vue à ")
                        .Append(Mathf.RoundToInt(GetRange(skill))).Append(" cases ou moins.");
                    break;
            }

            builder.Append("\nCoût : ");
            if (skill.ActionPointCost > 0)
            {
                builder.Append(skill.ActionPointCost).Append(skill.ActionPointCost > 1 ? " points" : " point");
            }
            else
            {
                builder.Append("gratuit");
            }
            int cooldown = GetCooldown(skill);
            if (cooldown > 0)
            {
                builder.Append("   ·   Repos : ").Append(cooldown).Append(cooldown > 1 ? " tours" : " tour");
            }

            string key = GetSlotKey(skills.ChoosingSlot);
            SetText(titleLabel, skill.DisplayName.ToUpperInvariant());
            SetText(detailsLabel, builder.ToString());
            SetText(hintLabel, skill.Kind == SkillKind.AssaultMove
                ? "Clic droit : se déplacer   ·   Échap ou touche " + key + " : annuler"
                : skills.CanMoveBeforeSkill || skills.IsSkillMoveInProgress
                    ? "Clic gauche : soigner   ·   Clic droit : se déplacer   ·   Échap ou touche " + key + " : annuler"
                    : "Clic gauche : choisir   ·   Échap ou clic droit : annuler");
        }

        /// <summary>Compétences du soldat en cours de choix et emplacement de la compétence (-1 si introuvable).</summary>
        private int FindUserSlot(SkillData skill, out UnitSkills unitSkills)
        {
            unitSkills = skills.User != null ? skills.User.GetComponent<UnitSkills>() : null;
            return unitSkills != null ? unitSkills.FindSlot(skill) : -1;
        }

        /// <summary>Portée de la compétence en cours de choix, compétences de l'arbre comprises.</summary>
        private float GetRange(SkillData skill)
        {
            int slot = FindUserSlot(skill, out UnitSkills unitSkills);
            return slot >= 0 ? unitSkills.GetRange(slot) : skill.RangeInCells;
        }

        /// <summary>Repos de la compétence en cours de choix, compétences de l'arbre comprises.</summary>
        private int GetCooldown(SkillData skill)
        {
            int slot = FindUserSlot(skill, out UnitSkills unitSkills);
            return slot >= 0 ? unitSkills.GetCooldown(slot) : skill.CooldownTurns;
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
