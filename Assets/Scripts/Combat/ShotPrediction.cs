using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Prévision d'un tir, affichée dans le panneau de visée avant de tirer :
    /// chance de toucher, détail des bonus et malus, couverture de la cible, dégâts possibles et coup critique.
    /// </summary>
    public sealed class ShotPrediction
    {
        /// <summary>Nom du malus de défense dû aux compétences de l'arbre de la cible (étape 37).</summary>
        public const string DefenseLabel = "Défense";

        private readonly List<HitModifier> modifiers = new List<HitModifier>();
        private readonly List<HitModifier> extraModifiers = new List<HitModifier>();
        private readonly List<ActiveBuff> buffScratch = new List<ActiveBuff>();

        // Tir ajusté (étape 37) : bonus du tir en cours de visée.
        private int shotBonusAim;
        private int shotBonusCritical;
        private string shotBonusLabel;

        public Unit Shooter { get; private set; }
        public Unit Target { get; private set; }
        public int HitChance { get; private set; }
        public CoverLevel TargetCover { get; private set; }
        public int MinDamage { get; private set; }
        public int MaxDamage { get; private set; }

        /// <summary>Chance qu'un tir réussi soit critique, en pourcentage (caractéristique de l'arme).</summary>
        public int CriticalChance { get; private set; }

        /// <summary>Dégâts ajoutés par un coup critique.</summary>
        public int CriticalBonusDamage { get; private set; }

        /// <summary>Couverture explosive derrière laquelle la cible se cache (étape 69) : un tir raté peut la faire sauter. Null : aucune.</summary>
        public ExplosiveCover TargetExplosive { get; private set; }

        /// <summary>Vrai si la cible a des couvertures, mais aucune face au tireur.</summary>
        public bool IsTargetFlanked { get; private set; }

        /// <summary>Vrai si la cible s'est mise à l'abri (bonus seulement si elle est couverte face au tireur).</summary>
        public bool IsTargetHunkered { get; private set; }

        /// <summary>Étape 85 : arme à énergie contre un Réplicateur, le tir ne fera rien.</summary>
        public bool IsAbsorbed { get; private set; }

        /// <summary>Détail du calcul de la chance de toucher (précision, couverture, hauteur).</summary>
        public IReadOnlyList<HitModifier> Modifiers => modifiers;

        /// <summary>Bonus d'une compétence de tir (Tir ajusté) : précision et critique en plus, jusqu'à ClearShotBonus.</summary>
        internal void SetShotBonus(int aim, int critical, string label)
        {
            shotBonusAim = aim;
            shotBonusCritical = critical;
            shotBonusLabel = label;
        }

        /// <summary>Vrai pour un aperçu où l'escouade serait repérée avant de tirer (étape 133) : pas de bonus d'embuscade.</summary>
        internal bool IgnoresAmbush { get; set; }

        /// <summary>Retire le bonus de la compétence de tir.</summary>
        internal void ClearShotBonus()
        {
            shotBonusAim = 0;
            shotBonusCritical = 0;
            shotBonusLabel = null;
        }

        /// <summary>Recalcule la prévision pour un tireur et une cible placés sur la grille.</summary>
        internal void Compute(TacticalGrid grid, Unit shooter, Combatant shooterCombat, Unit target)
        {
            ComputeAt(grid, shooter, shooterCombat, target, target.GridPosition, 0);
        }

        /// <summary>Prévision du tir si le tireur se trouvait sur cette case (étape 133 : aperçu d'un déplacement).</summary>
        internal void ComputeFrom(TacticalGrid grid, Unit shooter, GridPosition shooterCell, Combatant shooterCombat, Unit target)
        {
            Compute(grid, shooter, shooterCell, shooterCombat, target, target.GridPosition, 0);
        }

        /// <summary>
        /// Recalcule la prévision pour une cible qui se trouve sur une case donnée (par exemple un garde en plein
        /// déplacement, dont la case réservée est la destination), avec un éventuel malus de tir de réaction.
        /// </summary>
        internal void ComputeAt(TacticalGrid grid, Unit shooter, Combatant shooterCombat, Unit target, GridPosition targetCell, int reactionPenalty)
        {
            Compute(grid, shooter, shooter.GridPosition, shooterCombat, target, targetCell, reactionPenalty);
        }

        private void Compute(TacticalGrid grid, Unit shooter, GridPosition shooterCell, Combatant shooterCombat, Unit target, GridPosition targetCell,
            int reactionPenalty)
        {
            Shooter = shooter;
            Target = target;
            TargetCover = target.IsVehicle ? CoverLevel.None : CoverEvaluator.GetCover(grid, targetCell, shooterCell); // étape 106
            TargetExplosive = ExplosiveCover.FindProtecting(grid, targetCell, shooterCell);
            IsTargetFlanked = !target.IsVehicle && TargetCover == CoverLevel.None && CoverEvaluator.HasAnyCover(grid, targetCell);
            IsTargetHunkered = target.TryGetComponent(out UnitHunker hunker) && hunker.IsActive;
            int hunkerBonus = IsTargetHunkered ? hunker.DefenseBonus : 0;

            float heightAboveTarget = grid.GetCell(shooterCell).SurfaceHeight - grid.GetCell(targetCell).SurfaceHeight;
            WeaponData weapon = shooterCombat.Weapon;
            int weaponAimModifier = 0;
            int closeRangeBonus = 0;
            float distance = 0f;
            if (weapon != null)
            {
                weaponAimModifier = weapon.AimModifier;
                // Distance à vol d'oiseau entre les centres des cases, en nombre de cases.
                Vector3 offset = grid.GetFlatCellCenter(targetCell) - grid.GetFlatCellCenter(shooterCell);
                offset.y = 0f;
                distance = offset.magnitude / grid.CellSize;
                closeRangeBonus = weapon.GetCloseRangeBonus(distance);
            }

            int bonusCritical = CollectSkillModifiers(shooter, shooterCell, target);
            int smoke = FieldDevices.GetSmokePenalty(targetCell); // étape 90
            if (smoke > 0)
            {
                extraModifiers.Add(new HitModifier(FieldDeviceRules.SmokeLabel, -smoke));
            }
            int storm = MissionConditionRules.GetShotPenalty(MissionConditions.Current, distance); // étape 93
            if (storm > 0)
            {
                extraModifiers.Add(new HitModifier(MissionConditionRules.GetName(MissionConditions.Current), -storm));
            }
            int wounds = Health.GetWoundAimPenalty(shooter); // étape 113
            if (wounds > 0)
            {
                extraModifiers.Add(new HitModifier(Campaign.CampaignOptionRules.RedFogLabel, -wounds));
            }
            int trauma = UnitTrauma.GetAimPenalty(shooter, distance, out string traumaLabel); // étape 96
            if (trauma > 0)
            {
                extraModifiers.Add(new HitModifier(traumaLabel, -trauma));
            }
            int scope = UnitWeaponModule.GetAimBonus(shooter, distance, out string scopeLabel); // étape 100
            if (scope > 0)
            {
                extraModifiers.Add(new HitModifier(scopeLabel, scope));
            }
            HitChance = HitChanceCalculator.Calculate(shooterCombat.Aim, TargetCover, heightAboveTarget, modifiers, reactionPenalty,
                hunkerBonus, weaponAimModifier, weapon != null ? weapon.DisplayName : null, closeRangeBonus, UnitSuppression.GetPenalty(shooter),
                extraModifiers);

            // Compétences de l'arbre du tireur (étape 37) : dégâts et critique en plus.
            int bonusDamage = UnitPerks.Get(shooter, PerkType.Damage);
            if (weapon != null && weapon.SuperSoldierBonus > 0 && UnitEnemyType.IsSuperSoldier(target))
            {
                bonusDamage += weapon.SuperSoldierBonus; // perturbateur (étape 47)
            }
            if (weapon != null && !weapon.IsEnergyWeapon && UnitEnemyType.IsMachine(target))
            {
                bonusDamage += UnitPerks.Get(shooter, PerkType.MachineDamage); // munitions à fragmentation (étape 120)
            }
            MinDamage = weapon != null ? weapon.MinDamage + bonusDamage : 0;
            MaxDamage = weapon != null ? weapon.MaxDamage + bonusDamage : 0;
            CriticalChance = weapon != null ? Mathf.Clamp(weapon.CriticalChance + bonusCritical, 0, 100) : 0;
            CriticalBonusDamage = weapon != null ? weapon.CriticalBonusDamage : 0;
            IsAbsorbed = UnitEnemyType.AbsorbsWeapon(target, weapon);
            CriticalChance = IsAbsorbed ? 0 : CriticalChance;
        }

        /// <summary>
        /// Bonus et malus des compétences (étape 37), rangés dans extraModifiers : Tir ajusté, Cri de guerre du tireur,
        /// Analyse tactique sur la cible, défense de la cible (arbre, Bouclier personnel, Kel'no'reem).
        /// Retourne le critique en plus (arbre du tireur, flanc, Tir ajusté, Analyse tactique).
        /// </summary>
        private int CollectSkillModifiers(Unit shooter, GridPosition shooterCell, Unit target)
        {
            extraModifiers.Clear();
            int critical = UnitPerks.Get(shooter, PerkType.CriticalChance) + shotBonusCritical + UnitWeaponModule.Get(shooter, ModuleEffect.Critical);
            if (IsTargetFlanked)
            {
                critical += UnitPerks.Get(shooter, PerkType.FlankCritical);
            }
            if (shotBonusAim != 0)
            {
                extraModifiers.Add(new HitModifier(string.IsNullOrEmpty(shotBonusLabel) ? "Compétence" : shotBonusLabel, shotBonusAim));
            }
            // Officier jaffa (étape 38) : les ennemis proches de lui visent mieux.
            int aura = UnitEnemyType.GetAuraAimBonus(shooter, out string auraLabel);
            if (aura != 0)
            {
                extraModifiers.Add(new HitModifier(auraLabel, aura));
            }
            int shaken = UnitMorale.GetAimPenalty(shooter); // étape 66
            if (shaken != 0)
            {
                extraModifiers.Add(new HitModifier(UnitMorale.Label, -shaken));
            }
            int tired = UnitFatigue.GetAimPenalty(shooter, out string tiredLabel); // étape 86
            if (tired != 0)
            {
                extraModifiers.Add(new HitModifier(tiredLabel, -tired));
            }
            if (!IgnoresAmbush && SquadConcealment.IsAmbush(shooter, target)) // étape 79
            {
                extraModifiers.Add(new HitModifier(ConcealmentRules.AmbushLabel, SquadConcealment.Active.AmbushAim));
                critical += SquadConcealment.Active.AmbushCritical;
            }
            int bondAim = UnitBond.GetAimBonus(shooter, shooterCell, out string bondLabel); // étape 64
            if (bondAim != 0)
            {
                extraModifiers.Add(new HitModifier(bondLabel, bondAim));
            }
            if (shooter != null && shooter.TryGetComponent(out UnitBuffs shooterBuffs))
            {
                shooterBuffs.GetActive(buffScratch);
                for (int i = 0; i < buffScratch.Count; i++)
                {
                    if (buffScratch[i].Type == BuffType.Aim)
                    {
                        extraModifiers.Add(new HitModifier(buffScratch[i].Label, buffScratch[i].Value));
                    }
                }
            }
            int defense = UnitPerks.Get(target, PerkType.Defense);
            if (defense != 0)
            {
                extraModifiers.Add(new HitModifier(DefenseLabel, -defense));
            }
            int bondDefense = UnitBond.GetDefense(target, out bondLabel);
            if (bondDefense != 0)
            {
                extraModifiers.Add(new HitModifier(bondLabel + " de la cible", -bondDefense));
            }
            if (target != null && target.TryGetComponent(out UnitBuffs targetBuffs))
            {
                targetBuffs.GetActive(buffScratch);
                for (int i = 0; i < buffScratch.Count; i++)
                {
                    if (buffScratch[i].Type == BuffType.Defense)
                    {
                        extraModifiers.Add(new HitModifier(buffScratch[i].Label, -buffScratch[i].Value));
                    }
                    else if (buffScratch[i].Type == BuffType.Marked)
                    {
                        extraModifiers.Add(new HitModifier(buffScratch[i].Label, buffScratch[i].Value));
                        critical += buffScratch[i].Secondary;
                    }
                }
            }
            return critical;
        }
    }
}
