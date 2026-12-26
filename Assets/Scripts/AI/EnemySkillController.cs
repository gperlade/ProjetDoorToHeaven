using System;
using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Compétences des ennemis (étape 42), placé sur "EnemyForces" à côté d'EnemyTurnController, qui lui demande à chaque
    /// action s'il vaut mieux utiliser une compétence que tirer (TryChoose), puis la fait jouer (Play).
    /// - Désignation (officier) : les tirs contre un soldat ont un bonus jusqu'à la fin du tour ennemi ;
    /// - Tir de suppression (garde d'élite) : un soldat bien protégé ne peut plus bouger et vise mal à son prochain tour ;
    /// - Onde de choc (Goa'uld) : dégâts et étourdissement à tous les soldats proches et en vue, couvertures ignorées ;
    /// - Nish'ta (prêtre goa'uld, étape 119) : un soldat humain joue pour l'ennemi pendant quelques tours (NishtaRules, UnitNishta).
    /// Les conditions sont dans EnemySkillRules, les valeurs dans les fichiers SkillData du type d'ennemi.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EnemySkillController : MonoBehaviour
    {
        private const string LogPrefix = "[EnemySkillController] ";

        [Tooltip("Gestionnaire des tours (temps de repos). Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;
        [Tooltip("Calques qui arrêtent la vue (relief et obstacles), pour l'onde de choc.")]
        [SerializeField] private LayerMask sightBlockingLayers;

        private EnemyAwareness awareness;
        private readonly List<Unit> victims = new List<Unit>();
        private IRandomSource random;

        /// <summary>Prévient qu'un ennemi va utiliser une compétence (lui, sa cible ou null, la compétence), juste avant l'effet.</summary>
        public event Action<Unit, Unit, SkillData> SkillAnnounced;

        /// <summary>Prévient de l'effet sur chaque soldat touché (ennemi, soldat, compétence, dégâts ou malus ; Nish'ta : 0 s'il a résisté).</summary>
        public event Action<Unit, Unit, SkillData, int> SkillUsed;

        private int CurrentTurn => turnManager != null ? turnManager.TurnNumber : 1;

        /// <summary>Hasard partagé avec le tour ennemi : une mission reprise donne le même résultat.</summary>
        internal void SetRandomSource(IRandomSource source)
        {
            random = source;
        }

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(TurnManager turns, LayerMask sightBlockers)
        {
            turnManager = turns;
            sightBlockingLayers = sightBlockers;
        }

        private void Awake()
        {
            awareness = GetComponent<EnemyAwareness>();
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }
        }

        /// <summary>
        /// Compétence que cet ennemi a intérêt à utiliser maintenant au lieu de tirer.
        /// onlyIfDecisive : il allait frapper au contact ou se mettre à couvert ; seule une onde de choc sur au moins 2 soldats
        /// vaut mieux. bestShot : son meilleur tir possible, ou null. alliesStillToPlay : ennemis armés qui jouent après lui.
        /// </summary>
        public bool TryChoose(TacticalGrid grid, Unit enemy, int actionPoints, int alliesStillToPlay, ShotPrediction bestShot,
            bool onlyIfDecisive, EnemyBehaviorData behavior, out SkillData skill, out Unit target)
        {
            target = null;
            int bestHitChance = bestShot != null ? bestShot.HitChance : 0;
            if (EnemySkills.TryGetReady(enemy, SkillKind.Nishta, CurrentTurn, actionPoints, out skill))
            {
                target = FindNishtaVictim(grid, enemy, skill.RangeInCells); // avant de tirer comme avant de se couvrir : c'est pour cela qu'il est là
                if (target != null)
                {
                    return true;
                }
            }
            if (EnemySkills.TryGetReady(enemy, SkillKind.Shockwave, CurrentTurn, actionPoints, out skill))
            {
                CollectShockwaveVictims(grid, enemy, skill.RangeInCells, victims);
                int hitChance = onlyIfDecisive ? 100 : bestHitChance;
                if (EnemySkillRules.ShouldShockwave(victims.Count, hitChance, behavior.ShockwaveLowHitChance))
                {
                    return true;
                }
            }
            if (onlyIfDecisive || bestShot == null)
            {
                skill = null;
                return false;
            }

            target = bestShot.Target;
            if (EnemySkills.TryGetReady(enemy, SkillKind.Mark, CurrentTurn, actionPoints, out skill)
                && EnemySkillRules.ShouldMark(actionPoints, alliesStillToPlay, UnitBuffs.GetTotal(target, BuffType.Marked) > 0))
            {
                return true;
            }
            if (EnemySkills.TryGetReady(enemy, SkillKind.Suppression, CurrentTurn, actionPoints, out skill)
                && target.TryGetComponent(out UnitSuppression suppression)
                && EnemySkillRules.ShouldSuppress(bestHitChance, suppression.IsActive, behavior.SuppressionMaxHitChance))
            {
                return true;
            }
            skill = null;
            target = null;
            return false;
        }

        /// <summary>
        /// Joue la compétence : annonce, points dépensés, effet. À utiliser avec « yield return ».
        /// canContinue : faux dès que le tour ennemi s'est arrêté (mission terminée pendant l'annonce).
        /// </summary>
        public IEnumerator Play(TacticalGrid grid, Unit enemy, UnitActionPoints points, SkillData skill, Unit target,
            EnemyBehaviorData behavior, Func<bool> canContinue)
        {
            SkillAnnounced?.Invoke(enemy, target, skill);
            yield return GameSpeedRules.WaitAfterAnnouncement(behavior.DelayAfterAnnouncement);
            if (!canContinue() || !TargetFinder.IsInPlay(enemy) || !points.TrySpend(skill.ActionPointCost))
            {
                yield break;
            }

            EnemySkills.MarkUsed(enemy, skill, CurrentTurn);
            Apply(grid, enemy, skill, target);
            yield return new WaitForSeconds(behavior.DelayAfterShot);
        }

        /// <summary>Effet immédiat de la compétence (séparé de Play pour les tests).</summary>
        internal void Apply(TacticalGrid grid, Unit enemy, SkillData skill, Unit target)
        {
            switch (skill.Kind)
            {
                case SkillKind.Mark:
                    UnitBuffs.GetOrAdd(target).Apply(BuffType.Marked, skill.Power, skill.SecondaryPower, skill.DurationTurns, skill.DisplayName);
                    Debug.Log(LogPrefix + $"{enemy.DisplayName} désigne {target.DisplayName} : +{skill.Power} pour toucher contre lui.", enemy);
                    SkillUsed?.Invoke(enemy, target, skill, skill.Power);
                    break;

                case SkillKind.Suppression:
                    if (target.TryGetComponent(out UnitSuppression suppression))
                    {
                        suppression.Apply(skill.Power, enemy);
                        Debug.Log(LogPrefix + $"{enemy.DisplayName} met {target.DisplayName} sous suppression (−{skill.Power} pour toucher).", enemy);
                        SkillUsed?.Invoke(enemy, target, skill, skill.Power);
                    }
                    break;

                case SkillKind.Shockwave:
                    ApplyShockwave(grid, enemy, skill);
                    break;

                case SkillKind.Nishta:
                    ApplyNishta(enemy, skill, target);
                    break;

                default:
                    Debug.LogWarning(LogPrefix + $"Compétence {skill.Kind} non prévue pour un ennemi.", enemy);
                    break;
            }
        }

        private void ApplyShockwave(TacticalGrid grid, Unit enemy, SkillData skill)
        {
            CollectShockwaveVictims(grid, enemy, skill.RangeInCells, victims);
            for (int i = 0; i < victims.Count; i++)
            {
                Unit victim = victims[i];
                ArmorHit hit = DamageRules.ApplyDamage(victim, skill.Power, false, false, enemy);
                if (TargetFinder.IsInPlay(victim) && skill.SecondaryPower > 0)
                {
                    UnitBuffs.GetOrAdd(victim).Apply(BuffType.Aim, -skill.SecondaryPower, 0, skill.DurationTurns, skill.DisplayName);
                }
                Debug.Log(LogPrefix + $"{enemy.DisplayName} : {skill.DisplayName} sur {victim.DisplayName}, −{hit.HealthDamage} PV, "
                    + $"−{skill.SecondaryPower} pour toucher à son prochain tour.", enemy);
                SkillUsed?.Invoke(enemy, victim, skill, hit.HealthDamage);
            }
        }

        /// <summary>Soldat que ce prêtre peut prendre d'où il est (null : aucun).</summary>
        private Unit FindNishtaVictim(TacticalGrid grid, Unit enemy, float rangeInCells)
        {
            return awareness == null || grid == null ? null : NishtaRules.ChooseVictim(awareness.Soldiers,
                soldier => TargetFinder.CanSee(grid, enemy, soldier, rangeInCells, sightBlockingLayers));
        }

        private void ApplyNishta(Unit enemy, SkillData skill, Unit target)
        {
            if (!NishtaRules.CanAffect(target))
            {
                return;
            }
            random ??= new CombatRandomSource();
            int chance = NishtaRules.GetChance(target);
            bool succumbs = random.Range(0, 100) < chance;
            Debug.Log(LogPrefix + $"{enemy.DisplayName} : {skill.DisplayName} sur {target.DisplayName} ({chance} %) : {(succumbs ? "il succombe" : "il résiste")}.", enemy);
            if (succumbs)
            {
                UnitNishta.Take(target, enemy, skill.DurationTurns);
            }
            SkillUsed?.Invoke(enemy, target, skill, succumbs ? 1 : 0);
        }

        /// <summary>Soldats en jeu à rangeInCells cases ou moins (diagonales comprises) et en vue de l'ennemi.</summary>
        private void CollectShockwaveVictims(TacticalGrid grid, Unit enemy, float rangeInCells, List<Unit> results)
        {
            results.Clear();
            if (awareness == null || grid == null)
            {
                return;
            }
            IReadOnlyList<Unit> soldiers = awareness.Soldiers;
            for (int i = 0; i < soldiers.Count; i++)
            {
                Unit soldier = soldiers[i];
                if (TargetFinder.IsInPlay(soldier) && SkillRules.IsWithinArea(enemy.GridPosition, soldier.GridPosition, rangeInCells)
                    && LineOfSight.HasLineOfSight(grid.GridToWorld(enemy.GridPosition), grid.GridToWorld(soldier.GridPosition), sightBlockingLayers))
                {
                    results.Add(soldier);
                }
            }
        }
    }
}
