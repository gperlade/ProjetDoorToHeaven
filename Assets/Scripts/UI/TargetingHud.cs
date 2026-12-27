using System.Collections.Generic;
using System.Text;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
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
        private const string AimButtonLabel = "TIRER\n<size=16>({Tactical/AimMode})</size>";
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
            KeyBindings.Changed += Refresh;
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
            KeyBindings.Changed -= Refresh;
            if (aimButton != null)
            {
                aimButton.onClick.RemoveListener(OnAimButtonClicked);
            }
        }

        private void Start()
        {
            DamageForecastView.Create(this, targeting); // étape 131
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
                aimButtonText.text = IsAimingShot ? CancelButtonLabel : ControlsCatalog.Format(AimButtonLabel);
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
            if (targeting.Explosives.Current != null)
            {
                ShowExplosive(targeting.Explosives);
                return;
            }

            AimPurpose purpose = targeting.Purpose;
            if (prediction == null)
            {
                SetText(titleLabel, FormatAimTitle(purpose));
                SetText(hitChanceLabel, string.Empty);
                int count = targeting.VisibleTargets.Count;
                if (count == 0)
                {
                    builder.Append("Aucun ennemi en vue.\n(portée : ").Append(Mathf.RoundToInt(targeting.WeaponRange))
                        .Append(targeting.IsRangeLimitedBySight
                            ? $" cases : {MissionConditionRules.GetDarkness(MissionConditions.Current)})" : " cases)");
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
                if (targeting.Explosives.Targets.Count > 0)
                {
                    builder.Append("\n").Append(ExplosiveHint);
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
            if (purpose == AimPurpose.Mark)
            {
                ShowMarkDetails(prediction);
                return;
            }
            if (purpose == AimPurpose.AncientWave)
            {
                ShowWaveDetails(prediction);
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
            if (prediction.TargetExplosive != null)
            {
                builder.Append(FormatExplosive(prediction.TargetExplosive)).Append('\n');
            }
            if (prediction.IsAbsorbed)
            {
                builder.Append(ControlsCatalog.Format(AbsorbedText)); // étape 85
            }
            else
            {
                builder.Append("Dégâts : ").Append(prediction.MinDamage).Append(" à ").Append(prediction.MaxDamage)
                    .Append(DamageForecast.ForShot(prediction).FormatShot(prediction.MinDamage, prediction.MaxDamage,
                        prediction.CriticalChance > 0 && !UnitEnergyShield.IsUp(prediction.Target))); // étape 131
            }
            if (!prediction.IsAbsorbed && prediction.CriticalChance > 0)
            {
                builder.Append("\nCritique : ").Append(prediction.CriticalChance).Append(" % (+")
                    .Append(prediction.CriticalBonusDamage).Append(" dégâts)");
            }
            SetText(detailsLabel, builder.ToString());
            SetText(hintLabel, ControlsCatalog.Format(purpose == AimPurpose.AssaultShot
                ? "Tir déjà payé par l'Assaut éclair   ·   Clic sur la cible ou {Tactical/Confirm} : tirer   ·   Échap : renoncer"
                : purpose == AimPurpose.AimedShot
                    ? "Tir payé par la compétence   ·   Clic sur la cible ou {Tactical/Confirm} : tirer   ·   Échap : annuler"
                    : ShotController.GetShotCost(prediction.Shooter) > 1 // étape 132 : fusil de précision
                        ? "Ce tir prend tout le tour   ·   Clic sur la cible ou {Tactical/Confirm} : tirer   ·   Échap : annuler"
                        : "Clic sur la cible ou {Tactical/Confirm} : tirer   ·   Échap ou clic droit : annuler"));
        }

        /// <summary>Arme à énergie contre un Réplicateur (étape 85).</summary>
        public const string AbsorbedText = "<color=#FF8A70>Aucun dégât : il absorbe les armes à énergie.\nTouche {Tactical/SwapWeapon} : changer d'arme</color>";

        /// <summary>Rappel avant le choix d'une cible, quand un fût ou un conteneur est à portée (étape 87).</summary>
        public const string ExplosiveHint = "<color=#FFB040>Clic sur un fût éclairé : le faire exploser.</color>";

        /// <summary>Tir volontaire sur un fût ou un conteneur (étape 87) : ce que fera l'explosion.</summary>
        private void ShowExplosive(ExplosiveTargeting explosives)
        {
            SetText(titleLabel, explosives.Current.DisplayName.ToUpperInvariant());
            SetText(hitChanceLabel, "100 %");
            string villagers = EvacuationObjective.FormatBlastWarning(FindAnyObjectByType<EvacuationObjective>(), explosives.BlastCells) // étape 109
                + InhabitantController.FormatBlastWarning(explosives.BlastCells); // étape 149
            SetText(detailsLabel, FormatExplosion(explosives.Current, explosives.ExplosionCount, explosives.Victims) + (villagers.Length > 0 ? "\n" + villagers : string.Empty));
            SetText(hintLabel, ControlsCatalog.Format("Nouveau clic ou {Tactical/Confirm} : tirer   ·   Échap ou clic droit : annuler"));
        }

        /// <summary>Détail d'une explosion prévue (public pour les tests) : dégâts, zone, réaction en chaîne, personnages touchés.</summary>
        public static string FormatExplosion(ExplosiveCover cover, int explosions, IReadOnlyList<Unit> victims)
        {
            int side = cover.BlastRadius * 2 + 1;
            var text = new StringBuilder();
            text.Append("Le tir touche toujours.\nExplosion : ").Append(cover.Damage).Append(" dégâts, ").Append(side).Append(" × ").Append(side).Append(" cases\n");
            if (explosions > 1)
            {
                text.Append("Réaction en chaîne : ").Append(explosions).Append(" explosions\n");
            }
            string enemies = JoinNames(victims, UnitTeam.Enemy), soldiers = JoinNames(victims, UnitTeam.Player);
            text.Append(enemies.Length > 0 ? "Touchés : " + enemies : "Aucun ennemi dans la zone");
            if (soldiers.Length > 0)
            {
                text.Append("\n<color=#FF8A70>ATTENTION : ").Append(soldiers).Append("</color>");
            }
            return text.ToString();
        }

        private static string JoinNames(IReadOnlyList<Unit> units, UnitTeam team)
        {
            string names = string.Empty;
            int count = 0;
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i] != null && units[i].Team == team)
                {
                    count++;
                    names += (names.Length > 0 ? ", " : string.Empty) + units[i].DisplayName;
                }
            }
            // Plus de deux noms ne tiennent pas sur une ligne du panneau.
            return count <= 2 ? names : count + (team == UnitTeam.Player ? " soldats" : " ennemis");
        }

        /// <summary>La cible se cache derrière un fût ou un conteneur (étape 69).</summary>
        public static string FormatExplosive(ExplosiveCover cover)
        {
            return $"<color=#FFB040>{cover.DisplayName} : {cover.MissChance} % d'exploser si le tir rate</color>";
        }

        /// <summary>Titre du panneau avant le choix d'une cible (public pour les tests).</summary>
        public static string FormatAimTitle(AimPurpose purpose)
        {
            switch (purpose)
            {
                case AimPurpose.AssaultShot: return "ASSAUT ÉCLAIR — TIR";
                case AimPurpose.Suppression: return "TIR DE SUPPRESSION";
                case AimPurpose.AimedShot: return "TIR AJUSTÉ";
                case AimPurpose.Mark: return "ANALYSE TACTIQUE";
                case AimPurpose.AncientWave: return "ONDE DE FORCE";
                default: return "VISÉE";
            }
        }

        /// <summary>Tir de suppression : pas de jet ni de dégâts, seulement l'effet sur la cible.</summary>
        private void ShowSuppressionDetails(ShotPrediction prediction)
        {
            SkillData skill = GetAimSkill(prediction, out int penalty, out int cooldown);

            SetText(titleLabel, prediction.Target.DisplayName.ToUpperInvariant());
            SetText(hitChanceLabel, "−" + penalty + " %");
            builder.Append(skill != null ? skill.DisplayName : "Tir de suppression").Append(" : ses tirs ont −").Append(penalty)
                .Append(" % pour toucher jusqu'à la fin de son prochain tour.\n")
                .Append("Effet assuré, sans dégâts.");
            AppendCost(prediction.Shooter, skill, cooldown);
            SetText(detailsLabel, builder.ToString());
            SetText(hintLabel, ControlsCatalog.Format("Clic sur la cible ou {Tactical/Confirm} : appliquer   ·   Échap ou clic droit : annuler"));
        }

        /// <summary>Analyse tactique (étape 37) : pas de tir, la cible devient plus facile à toucher pour toute l'escouade.</summary>
        private void ShowMarkDetails(ShotPrediction prediction)
        {
            SkillData skill = GetAimSkill(prediction, out int bonus, out int cooldown);
            int critical = targeting.AimSkillSecondary;
            int duration = skill != null ? Mathf.Max(1, skill.DurationTurns) : 1;

            SetText(titleLabel, prediction.Target.DisplayName.ToUpperInvariant());
            SetText(hitChanceLabel, "+" + bonus + " %");
            builder.Append(skill != null ? skill.DisplayName : "Analyse tactique").Append(" : les tirs de l'escouade contre lui ont +")
                .Append(bonus).Append(" % pour toucher");
            if (critical > 0)
            {
                builder.Append(" et +").Append(critical).Append(" % de critique");
            }
            builder.Append(duration > 1 ? $", pendant {duration} tours.\n" : " jusqu'au prochain tour.\n").Append("Effet assuré, sans tir.");
            AppendCost(prediction.Shooter, skill, cooldown);
            SetText(detailsLabel, builder.ToString());
            SetText(hintLabel, ControlsCatalog.Format("Clic sur la cible ou {Tactical/Confirm} : analyser   ·   Échap ou clic droit : annuler"));
        }

        /// <summary>Onde de force (étape 91) : elle touche toujours ; ce qui compte est ce qui l'arrête.</summary>
        private void ShowWaveDetails(ShotPrediction prediction)
        {
            SkillData skill = GetAimSkill(prediction, out int damage, out int cooldown);
            Unit target = prediction.Target;
            SetText(titleLabel, target.DisplayName.ToUpperInvariant());
            SetText(hitChanceLabel, "100 %");
            builder.Append("Dégâts : ").Append(damage).Append(", à travers la couverture et l'armure\n");
            builder.Append(UnitEnergyShield.IsUp(target) ? "<color=#FF8A70>Son bouclier l'arrête : pas assommé.</color>"
                : UnitStun.IsImmune(target) ? "<color=#FF8A70>Il ne peut pas être assommé.</color>"
                : "Assommé : il perd son prochain tour.");
            AppendCost(prediction.Shooter, skill, cooldown);
            SetText(detailsLabel, builder.ToString());
            SetText(hintLabel, ControlsCatalog.Format("Clic sur la cible ou {Tactical/Confirm} : frapper   ·   Échap ou clic droit : annuler"));
        }

        /// <summary>
        /// Compétence qui a ouvert la visée (celle de la classe du tireur en secours), avec sa puissance et son repos
        /// tenant compte des compétences de l'arbre.
        /// </summary>
        private SkillData GetAimSkill(ShotPrediction prediction, out int power, out int cooldown)
        {
            Unit shooter = prediction.Shooter;
            UnitSkills skills = shooter != null ? shooter.GetComponent<UnitSkills>() : null;
            SkillData skill = targeting.AimSkill != null ? targeting.AimSkill : skills != null ? skills.Skill : null;
            int slot = skills != null ? skills.FindSlot(skill) : -1;
            power = targeting.AimSkill != null ? targeting.AimSkillPower : slot >= 0 ? skills.GetPower(slot) : skill != null ? skill.Power : 0;
            cooldown = slot >= 0 ? skills.GetCooldown(slot) : skill != null ? skill.CooldownTurns : 0;
            return skill;
        }

        private void AppendCost(Unit shooter, SkillData skill, int cooldown)
        {
            if (skill == null)
            {
                return;
            }
            int cost = SkillController.GetActionCost(shooter, skill);
            builder.Append("\nCoût : ").Append(cost).Append(cost > 1 ? " points" : " point")
                .Append("   ·   Repos : ").Append(cooldown).Append(cooldown > 1 ? " tours" : " tour");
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
