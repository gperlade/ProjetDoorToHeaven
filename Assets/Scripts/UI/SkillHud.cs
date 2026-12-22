using System.Text;
using DoorToHeaven.Skills;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Interface des compétences actives, placée sur le Canvas "TacticalHud" :
    /// - bouton de la compétence du soldat sélectionné, à la fin de la ligne d'actions (« SOINS ×2 (6) »,
    ///   « REPOS 2 » pendant le repos, « ANNULER (Échap) » pendant le choix) ; caché si le soldat n'a pas de compétence ;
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

        private readonly StringBuilder builder = new StringBuilder();
        private SkillData shownSkill;
        private int shownUses = int.MinValue;
        private int shownRest = -1;
        private bool shownChoosing;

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

        /// <summary>
        /// Texte du bouton (public pour les tests) : nom de la compétence, nombre d'utilisations s'il est limité,
        /// puis la touche, ou le repos restant.
        /// </summary>
        public static string FormatButtonLabel(string skillName, int usesLeft, int restTurnsLeft)
        {
            string name = string.IsNullOrEmpty(skillName) ? "COMPÉTENCE" : skillName.ToUpperInvariant();
            if (usesLeft >= 0)
            {
                name += " ×" + usesLeft;
            }
            string second = restTurnsLeft > 0 ? "REPOS " + restTurnsLeft : "(6)";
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
        }

        private void OnEnable()
        {
            skills.ChoiceStarted += RefreshPanel;
            skills.ChoiceEnded += RefreshPanel;
            skills.CandidatesChanged += RefreshPanel;
            if (skillButton != null)
            {
                skillButton.onClick.AddListener(OnSkillButtonClicked);
            }
            RefreshPanel();
        }

        private void OnDisable()
        {
            skills.ChoiceStarted -= RefreshPanel;
            skills.ChoiceEnded -= RefreshPanel;
            skills.CandidatesChanged -= RefreshPanel;
            if (skillButton != null)
            {
                skillButton.onClick.RemoveListener(OnSkillButtonClicked);
            }
        }

        private void Update()
        {
            if (skillButton == null)
            {
                return;
            }

            UnitSkills unitSkills = skills.SelectedUnitSkills;
            bool choosing = skills.IsChoosing;
            bool visible = unitSkills != null || choosing;
            if (skillButton.gameObject.activeSelf != visible)
            {
                skillButton.gameObject.SetActive(visible);
            }
            if (!visible)
            {
                return;
            }

            bool interactable = choosing || skills.CanUseSkill;
            if (skillButton.interactable != interactable)
            {
                skillButton.interactable = interactable;
            }

            // Le texte n'est réécrit que si la compétence, ses utilisations, son repos ou le choix changent.
            SkillData skill = unitSkills != null ? unitSkills.Skill : null;
            int uses = unitSkills != null ? unitSkills.UsesLeft : -1;
            int rest = unitSkills != null ? unitSkills.GetRestTurnsLeft(skills.CurrentTurn) : 0;
            if (skill != shownSkill || uses != shownUses || rest != shownRest || choosing != shownChoosing)
            {
                shownSkill = skill;
                shownUses = uses;
                shownRest = rest;
                shownChoosing = choosing;
                if (skillButtonText != null)
                {
                    skillButtonText.text = choosing ? CancelButtonLabel : FormatButtonLabel(skill != null ? skill.DisplayName : null, uses, rest);
                }
            }
        }

        private void OnSkillButtonClicked()
        {
            if (skills.IsChoosing)
            {
                skills.CancelSkill();
            }
            else
            {
                skills.TryStartSkill();
            }

            // Sinon la touche Entrée (« Submit » de l'interface) cliquerait à nouveau sur le bouton.
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        /// <summary>Panneau d'aide : visible pendant l'Assaut éclair et le choix d'un allié (la suppression utilise la visée).</summary>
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
                        .Append(Mathf.RoundToInt(skill.RangeInCells)).Append(" cases ou moins).");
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
            if (skill.CooldownTurns > 0)
            {
                builder.Append("   ·   Repos : ").Append(skill.CooldownTurns).Append(skill.CooldownTurns > 1 ? " tours" : " tour");
            }

            SetText(titleLabel, skill.DisplayName.ToUpperInvariant());
            SetText(detailsLabel, builder.ToString());
            SetText(hintLabel, skill.Kind == SkillKind.AssaultMove
                ? "Clic droit : se déplacer   ·   Échap ou touche 6 : annuler"
                : skills.CanMoveBeforeSkill || skills.IsSkillMoveInProgress
                    ? "Clic gauche : soigner   ·   Clic droit : se déplacer   ·   Échap ou touche 6 : annuler"
                    : "Clic gauche : choisir   ·   Échap ou clic droit : annuler");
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
