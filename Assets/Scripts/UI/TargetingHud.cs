using System.Text;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Interface de la visée, placée sur le Canvas "TacticalHud" :
    /// - bouton "TIRER (1)", 1er de la ligne d'actions en bas au centre (il devient "ANNULER (Échap)" en mode visée) ;
    /// - panneau de visée en bas au centre : cible, chance de toucher, détail des bonus et malus, dégâts, critique.
    /// Les textes ne sont mis à jour que lorsque la visée change.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TargetingHud : MonoBehaviour
    {
        private const string AimButtonLabel = "TIRER\n<size=16>(1)</size>";
        private const string CancelButtonLabel = "ANNULER\n<size=16>(Échap)</size>";

        [Tooltip("Contrôleur de visée. Si vide, celui de la scène est recherché.")]
        [SerializeField] private TargetingController targeting;

        [Header("Panneau de visée")]
        [SerializeField] private GameObject panel;
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text hitChanceLabel;
        [SerializeField] private Text detailsLabel;
        [SerializeField] private Text hintLabel;

        [Header("Bouton")]
        [SerializeField] private Button aimButton;
        [SerializeField] private Text aimButtonText;

        private readonly StringBuilder builder = new StringBuilder();

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(TargetingController targetingController, GameObject panelRoot, Text title, Text hitChance,
            Text details, Text hint, Button button, Text buttonText)
        {
            targeting = targetingController;
            panel = panelRoot;
            titleLabel = title;
            hitChanceLabel = hitChance;
            detailsLabel = details;
            hintLabel = hint;
            aimButton = button;
            aimButtonText = buttonText;
        }

        private void Awake()
        {
            if (targeting == null)
            {
                targeting = FindAnyObjectByType<TargetingController>();
            }
            if (targeting == null)
            {
                Debug.LogError("[TargetingHud] Aucun TargetingController trouvé : l'interface de visée est désactivée.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            targeting.AimStarted += Refresh;
            targeting.AimEnded += Refresh;
            targeting.TargetChanged += Refresh;
            if (aimButton != null)
            {
                aimButton.onClick.AddListener(OnAimButtonClicked);
            }
            Refresh();
        }

        private void OnDisable()
        {
            targeting.AimStarted -= Refresh;
            targeting.AimEnded -= Refresh;
            targeting.TargetChanged -= Refresh;
            if (aimButton != null)
            {
                aimButton.onClick.RemoveListener(OnAimButtonClicked);
            }
        }

        private void Update()
        {
            // Simple lecture d'un booléen : le bouton n'est modifié que si son état doit changer.
            // Pendant la visée d'une compétence (suppression, Assaut éclair), c'est le bouton de la compétence qui annule.
            bool interactable = IsAimingShot || targeting.CanStartAiming;
            if (aimButton != null && aimButton.interactable != interactable)
            {
                aimButton.interactable = interactable;
            }
        }

        /// <summary>Vrai pendant la visée d'un tir normal (touche 1) : seul cas où le bouton TIRER devient ANNULER.</summary>
        private bool IsAimingShot => targeting.IsAiming && targeting.Purpose == AimPurpose.Shot;

        private void OnAimButtonClicked()
        {
            if (IsAimingShot)
            {
                targeting.CancelAiming();
            }
            else
            {
                targeting.TryStartAiming();
            }

            // Sinon la touche Entrée (« Submit » de l'interface) cliquerait à nouveau sur le bouton.
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        private void Refresh()
        {
            if (aimButtonText != null)
            {
                aimButtonText.text = IsAimingShot ? CancelButtonLabel : AimButtonLabel;
            }

            if (panel != null)
            {
                panel.SetActive(targeting.IsAiming);
            }
            if (!targeting.IsAiming)
            {
                return;
            }

            ShotPrediction prediction = targeting.Prediction;
            builder.Clear();

            AimPurpose purpose = targeting.Purpose;
            if (prediction == null)
            {
                SetText(titleLabel, FormatAimTitle(purpose));
                SetText(hitChanceLabel, string.Empty);
                int count = targeting.VisibleTargets.Count;
                if (count == 0)
                {
                    builder.Append("Aucun ennemi en vue.\n(portée : ").Append(Mathf.RoundToInt(targeting.WeaponRange)).Append(" cases)");
                    if (purpose == AimPurpose.AssaultShot)
                    {
                        builder.Append("\nLe tir de l'Assaut éclair est perdu.");
                    }
                }
                else
                {
                    builder.Append(count).Append(count > 1 ? " ennemis en vue.\n" : " ennemi en vue.\n")
                        .Append("Cliquez sur un ennemi marqué en rouge.");
                }
                SetText(detailsLabel, builder.ToString());
                SetText(hintLabel, "Échap ou clic droit : annuler");
                return;
            }

            if (purpose == AimPurpose.Suppression)
            {
                ShowSuppressionDetails(prediction);
                return;
            }

            SetText(titleLabel, prediction.Target.DisplayName.ToUpperInvariant());
            SetText(hitChanceLabel, prediction.HitChance + " %");

            for (int i = 0; i < prediction.Modifiers.Count; i++)
            {
                HitModifier modifier = prediction.Modifiers[i];
                builder.Append(modifier.Label).Append(" : ");
                if (i > 0)
                {
                    builder.Append(modifier.Value > 0 ? "+" : "−").Append(Mathf.Abs(modifier.Value));
                }
                else
                {
                    builder.Append(modifier.Value); // la précision de base n'a pas de signe
                }
                builder.Append(" %\n");
            }
            if (prediction.TargetCover == CoverLevel.None)
            {
                builder.Append(prediction.IsTargetFlanked ? "Pris de flanc\n" : "À découvert\n");
            }
            builder.Append("Dégâts : ").Append(prediction.MinDamage).Append(" à ").Append(prediction.MaxDamage);
            if (prediction.CriticalChance > 0)
            {
                builder.Append("\nCritique : ").Append(prediction.CriticalChance).Append(" % (+")
                    .Append(prediction.CriticalBonusDamage).Append(" dégâts)");
            }
            SetText(detailsLabel, builder.ToString());
            SetText(hintLabel, purpose == AimPurpose.AssaultShot
                ? "Tir déjà payé par l'Assaut éclair   ·   Clic sur la cible ou Entrée : tirer   ·   Échap : renoncer"
                : "Clic sur la cible ou Entrée : tirer   ·   Échap ou clic droit : annuler");
        }

        /// <summary>Titre du panneau avant le choix d'une cible (public pour les tests).</summary>
        public static string FormatAimTitle(AimPurpose purpose)
        {
            switch (purpose)
            {
                case AimPurpose.AssaultShot: return "ASSAUT ÉCLAIR — TIR";
                case AimPurpose.Suppression: return "TIR DE SUPPRESSION";
                default: return "VISÉE";
            }
        }

        /// <summary>Tir de suppression : pas de jet ni de dégâts, seulement l'effet sur la cible.</summary>
        private void ShowSuppressionDetails(ShotPrediction prediction)
        {
            Unit shooter = prediction.Shooter;
            SkillData skill = shooter != null && shooter.TryGetComponent(out UnitSkills skills) ? skills.Skill : null;
            int penalty = skill != null ? skill.Power : 0;

            SetText(titleLabel, prediction.Target.DisplayName.ToUpperInvariant());
            SetText(hitChanceLabel, "−" + penalty + " %");
            builder.Append("Tir de suppression : ses tirs ont −").Append(penalty)
                .Append(" % pour toucher jusqu'à la fin de son prochain tour.\n")
                .Append("Effet assuré, sans dégâts.");
            if (skill != null)
            {
                builder.Append("\nCoût : ").Append(skill.ActionPointCost).Append(skill.ActionPointCost > 1 ? " points" : " point")
                    .Append("   ·   Repos : ").Append(skill.CooldownTurns).Append(skill.CooldownTurns > 1 ? " tours" : " tour");
            }
            SetText(detailsLabel, builder.ToString());
            SetText(hintLabel, "Clic sur la cible ou Entrée : appliquer   ·   Échap ou clic droit : annuler");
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
