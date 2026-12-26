using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Tir volontaire d'un ennemi sur un fût ou un conteneur explosif (étape 102). Mêmes conditions que pour une grenade : assez de soldats dans la
    /// zone, ou un seul qu'il toucherait mal à l'arme, et aucun des siens. Au plus un par tour ennemi, pour que le joueur ait le temps de réagir.
    /// </summary>
    public sealed partial class EnemyTurnController
    {
        /// <summary>Un ennemi va tirer sur une couverture explosive (tireur, couverture, soldats touchés).</summary>
        public event System.Action<Unit, ExplosiveCover, int> ExplosiveShotAnnounced;

        private readonly List<GridPosition> blastCells = new List<GridPosition>();
        private readonly List<Unit> blastVictims = new List<Unit>();
        private readonly List<DestructibleCover> blastCovers = new List<DestructibleCover>();
        private readonly List<ExplosiveCover> explosiveCandidates = new List<ExplosiveCover>();
        private bool explosiveShotUsed;
        private bool lastExplosiveShotSucceeded;

        /// <summary>Couverture explosive que cet ennemi a intérêt à viser. Faux : aucune, ou un tir ordinaire vaut mieux.</summary>
        private bool TryChooseExplosive(TacticalGrid grid, Unit enemy, Combatant combatant, out ExplosiveCover cover, out int soldiersHit)
        {
            cover = null;
            soldiersHit = 0;
            if (explosiveShotUsed || grenadeThrower == null || shots == null || behavior.ExplosiveShotChance <= 0 || ExplosiveCover.Active.Count == 0
                || !UnitAmmo.HasAmmo(enemy))
            {
                return false;
            }
            grenadeOptions.Clear();
            explosiveCandidates.Clear();
            foreach (ExplosiveCover candidate in ExplosiveCover.Active)
            {
                if (!ExplosiveTargeting.CanHit(grid, enemy, candidate, combatant.ShotRangeInCells, sightBlockingLayers))
                {
                    continue;
                }
                blastCells.Clear();
                blastVictims.Clear();
                blastCovers.Clear();
                GridPosition center = candidate.GetCell(grid);
                grenadeThrower.PreviewChain(center, candidate.BlastRadius, candidate.Damage, blastCells, blastVictims, blastCovers);
                CountVictims(grid, enemy, combatant, out int soldiers, out int others, out int bestRifleChance);
                if (soldiers > 0)
                {
                    explosiveCandidates.Add(candidate);
                    grenadeOptions.Add(new GrenadeOption(center, soldiers, others, bestRifleChance));
                }
            }
            int choice = EnemyDecisionMaker.ChooseGrenadeTarget(grenadeOptions, behavior.GrenadeMinSoldiers, behavior.GrenadeLowHitChance);
            // Le tirage vient en dernier : sans conteneur utile, la suite des tirages de la mission ne change pas.
            if (choice < 0 || random.Range(0, 100) >= behavior.ExplosiveShotChance)
            {
                return false;
            }
            cover = explosiveCandidates[choice];
            soldiersHit = grenadeOptions[choice].SoldiersHit;
            return true;
        }

        /// <summary>
        /// Compte les victimes d'une explosion : les soldats dont le groupe connaît la position, les autres personnages à épargner (les siens), et
        /// la meilleure chance de toucher un de ces soldats à l'arme.
        /// </summary>
        private void CountVictims(TacticalGrid grid, Unit enemy, Combatant combatant, out int soldiers, out int others, out int bestRifleChance)
        {
            soldiers = others = bestRifleChance = 0;
            foreach (Unit victim in blastVictims)
            {
                if (victim.Team == enemy.Team)
                {
                    others++;
                }
                else if (knownSoldierCells.Contains(victim.GridPosition))
                {
                    soldiers++;
                    if (TargetFinder.CanSee(grid, enemy, victim, combatant.ShotRangeInCells, sightBlockingLayers))
                    {
                        grenadePrediction.Compute(grid, enemy, combatant, victim);
                        bestRifleChance = Mathf.Max(bestRifleChance, grenadePrediction.HitChance);
                    }
                }
            }
        }

        private IEnumerator ShootExplosive(Unit enemy, ExplosiveCover cover, int soldiersHit, bool focusCamera)
        {
            lastExplosiveShotSucceeded = false;
            if (vision != null)
            {
                vision.Reveal(enemy); // brouillard de guerre : il se trahit, comme pour tout tir
            }
            if (focusCamera && cameraController != null)
            {
                cameraController.FocusOn(enemy.transform.position);
                yield return new WaitForSeconds(behavior.DelayAfterFocus);
            }
            if (reactionFire != null)
            {
                yield return reactionFire.ReactBeforeShot(enemy); // les soldats en vigilance réagissent d'abord
            }
            if (!IsEnemyPhase || !TargetFinder.IsInPlay(enemy) || cover == null)
            {
                yield break;
            }
            Debug.Log(LogPrefix + $"{enemy.DisplayName} vise {cover.DisplayName} ({soldiersHit} soldat(s) dans la zone).", enemy);
            ExplosiveShotAnnounced?.Invoke(enemy, cover, soldiersHit);
            if (cameraController != null)
            {
                cameraController.FocusOn(cover.transform.position);
            }
            yield return GameSpeedRules.WaitAfterAnnouncement(behavior.DelayAfterAnnouncement);
            if (!IsEnemyPhase || cover == null || !shots.FireAtCover(enemy, cover))
            {
                yield break;
            }
            explosiveShotUsed = true;
            lastExplosiveShotSucceeded = true;
            yield return new WaitForSeconds(behavior.DelayAfterShot);
        }
    }
}
