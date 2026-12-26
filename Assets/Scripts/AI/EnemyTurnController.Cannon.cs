using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Canons de défense piratés par le Scientifique (étape 94) : juste après le tour du joueur, chacun tire une fois sur l'ennemi qu'il a le plus de
    /// chances de toucher. Il ne vise que des ennemis vus par l'escouade et déjà en alerte : il ne trahit jamais une approche discrète.
    /// </summary>
    public sealed partial class EnemyTurnController
    {
        private readonly List<Unit> cannonTargets = new List<Unit>();
        private readonly ShotPrediction cannonShot = new ShotPrediction();
        private readonly ShotPrediction cannonCandidate = new ShotPrediction();

        /// <summary>Prévient qu'un canon piraté va tirer (canon, cible, chance de toucher).</summary>
        public event System.Action<Unit, Unit, int> HackedShotAnnounced;

        private IEnumerator PlayHackedCannons()
        {
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            IReadOnlyList<Unit> machines = awareness.Enemies;
            for (int i = 0; grid != null && shots != null && i < machines.Count; i++)
            {
                Unit cannon = machines[i];
                if (cannon == null || !cannon.IsHacked || !cannon.TryGetComponent(out Combatant combatant) || combatant.Weapon == null
                    || !TryChooseHackedShot(grid, cannon, combatant))
                {
                    continue;
                }
                HackedShotAnnounced?.Invoke(cannon, cannonShot.Target, cannonShot.HitChance);
                if (cannon.TryGetComponent(out CannonView view))
                {
                    view.AimAt(cannonShot.Target.transform.position);
                }
                if (cameraController != null)
                {
                    cameraController.FocusOn(cannonShot.Target.transform.position);
                }
                yield return GameSpeedRules.WaitAfterAnnouncement(behavior.DelayAfterAnnouncement);
                if (!IsEnemyPhase)
                {
                    yield break;
                }
                if (TargetFinder.IsInPlay(cannonShot.Target) && shots.Fire(cannonShot, false))
                {
                    yield return new WaitForSeconds(behavior.DelayAfterShot);
                }
            }
        }

        /// <summary>Remplit cannonShot avec le meilleur tir du canon ; faux s'il n'a pas de cible.</summary>
        private bool TryChooseHackedShot(TacticalGrid grid, Unit cannon, Combatant combatant)
        {
            TargetFinder.FindVisibleTargets(grid, cannon, awareness.Enemies, combatant.ShotRangeInCells, sightBlockingLayers, cannonTargets);
            Unit best = null;
            int bestChance = 0;
            for (int i = 0; i < cannonTargets.Count; i++)
            {
                Unit target = cannonTargets[i];
                if (!UnitVisibility.IsVisibleToPlayer(target) || !awareness.IsEnemyAlerted(target) || target.IsPrimaryTarget)
                {
                    continue; // le chef à capturer (étape 81) est laissé à l'escouade
                }
                cannonCandidate.Compute(grid, cannon, combatant, target);
                if (cannonCandidate.HitChance > bestChance)
                {
                    best = target;
                    bestChance = cannonCandidate.HitChance;
                }
            }
            if (best == null)
            {
                return false;
            }
            cannonShot.Compute(grid, cannon, combatant, best);
            return true;
        }
    }
}
