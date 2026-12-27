using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>Situations de mission qui déclenchent un conseil (étape 60). Textes : TipCatalog.</summary>
    [DisallowMultipleComponent]
    public sealed class MissionTips : TipWatcher
    {
        private TurnManager turns;
        private UnitSelectionController selection;
        private TargetingController targeting;
        private UnitMoveController moves;
        private MissionController mission;
        private MissionMapBuilder map;
        private EnemyAwareness awareness;
        private EnemyAlertReaction reaction;
        private ReinforcementController reinforcements;
        private GliderController glider;
        private ExtractionController extraction;
        private InteractController interactions;
        private AirSupportController airSupport;

        private int visibleEnemies;
        private bool visibleEnemyAlerted;
        private bool visibleSwarm;
        private bool visibleCannon;
        private bool isHunted;
        private int mostSoldiers;

        private bool IsPlaying => turns.IsPlayerTurn;

        private void Start()
        {
            turns = FindAnyObjectByType<TurnManager>();
            selection = FindAnyObjectByType<UnitSelectionController>();
            targeting = FindAnyObjectByType<TargetingController>();
            moves = FindAnyObjectByType<UnitMoveController>();
            mission = FindAnyObjectByType<MissionController>();
            map = FindAnyObjectByType<MissionMapBuilder>();
            awareness = FindAnyObjectByType<EnemyAwareness>();
            reaction = FindAnyObjectByType<EnemyAlertReaction>();
            reinforcements = FindAnyObjectByType<ReinforcementController>();
            glider = FindAnyObjectByType<GliderController>();
            extraction = FindAnyObjectByType<ExtractionController>();
            interactions = FindAnyObjectByType<InteractController>();
            airSupport = FindAnyObjectByType<AirSupportController>();
            if (turns == null || selection == null || mission == null || awareness == null)
            {
                Debug.LogWarning("[MissionTips] Scène incomplète : pas de conseils pendant cette mission.", this);
                enabled = false;
                return;
            }

            // Les plus urgents d'abord : une seule fenêtre à la fois.
            Watch("mission.deploy", () => turns.IsDeployment);
            Watch("mission.glider", () => IsPlaying && glider != null && glider.IsIncoming);
            Watch("mission.sniper", () => IsPlaying && UnitPreparedShot.Active.Count > 0); // étape 137
            Watch("mission.nishta", () => IsPlaying && HasControlledSoldier()); // étape 119
            Watch("mission.downed", () => IsPlaying && HasDownedSoldier());
            Watch("mission.capture", () => IsPlaying && HasStunnedEnemy());
            Watch("mission.airsupport", () => IsPlaying && airSupport != null && airSupport.CanCall && visibleEnemies > 1); // étape 140
            Watch("mission.surrender", () => IsPlaying && interactions != null && interactions.Available is SurrenderInteraction); // étape 139
            Watch("mission.vortex", () => IsPlaying && map != null && map.Vortex != null && extraction != null && !extraction.IsGateOpen
                && (map.Vortex.IsThreatening || extraction.CanDial(selection != null ? selection.SelectedUnit : null))); // étape 142
            Watch("mission.morale", () => IsPlaying && (HasShaken(awareness.Soldiers) || HasShaken(awareness.Enemies)));
            Watch("mission.explosive", () => IsPlaying && HasSoldierNearExplosive());
            Watch("mission.retreat", () => IsPlaying && IsLosing());
            Watch("mission.move", () => IsPlaying && selection.SelectedUnit != null);
            Watch("mission.concealed", () => IsPlaying && visibleEnemies > 0 && awareness.IsSquadConcealed);
            Watch("mission.unaware", () => IsPlaying && visibleEnemies > 0 && !visibleEnemyAlerted && !awareness.IsSquadConcealed);
            Watch("mission.exposed", () => IsPlaying && turns.TurnNumber > 1 && selection.SelectedUnit != null && SquadExposure.IsExposed(selection.SelectedUnit)); // étape 173
            Watch("mission.shoot", () => targeting != null && targeting.IsAiming && targeting.Purpose == AimPurpose.Shot);
            Watch("mission.watched", () => IsPlaying && visibleEnemies > 0 && HasVisibleWatcher());
            Watch("mission.reload", () => IsPlaying && IsSelectedUnitEmpty());
            Watch("mission.rings", () => IsPlaying && reinforcements != null && reinforcements.IsIncoming && !reinforcements.UsesGate && !reinforcements.UsesSpawner);
            Watch("mission.ashrak", () => IsPlaying && isHunted);
            Watch("mission.cannon", () => IsPlaying && visibleCannon);
            Watch("mission.vehicle", () => IsPlaying && selection.SelectedUnit != null && selection.SelectedUnit.IsVehicle);
            Watch("mission.ringpads", () => IsPlaying && turns.TurnNumber > 1 && map != null && map.Rings != null && map.Rings.IsSet);
            Watch("mission.replicators", () => IsPlaying && visibleSwarm);
            Watch("mission.ambush", () => IsPlaying && Objective is AmbushObjective);
            Watch("mission.leave", () => IsPlaying && Objective != null && Objective.ShouldLeave && HasGate && !(Objective is EscortObjective { IsSafe: true }));
            Watch("mission.cover", () => IsPlaying && (turns.TurnNumber > 1 || HasSpentPoints()));
            Watch("mission.roof", () => IsPlaying && turns.TurnNumber > 1 && CanClimb(false));
            Watch("mission.upper", () => IsPlaying && turns.TurnNumber > 1 && CanClimb(true));
            Watch("mission.iris", () => IsPlaying && map != null && map.Iris != null && map.Iris.IsUsable);
            Watch("mission.loot", () => IsPlaying && map != null && map.Loot != null && map.Loot.Drops.Count > 0);
            Watch("mission.cache", () => IsPlaying && turns.TurnNumber > 1 && map != null && map.Caches != null && map.Caches.Remaining > 0);
            Watch("mission.inhabitant", () => IsPlaying && InhabitantController.Active != null && InhabitantController.Active.Waiting > 0); // étape 149
            Watch("mission.defense", () => IsPlaying && Objective is DefenseObjective defense && !defense.IsBase);
            Watch("mission.evacuation", () => IsPlaying && Objective is EvacuationObjective evacuation && evacuation.Remaining > 0);
            Watch("mission.feat", () => IsPlaying && TacticalFeats.Active != null && TacticalFeats.Active.Done != TacticalFeat.None);
            Watch("mission.infiltrator", () => IsPlaying && Objective is EvacuationObjective village && (village.HasSuspect || village.HasUnmasked));
            Watch("mission.leader", () => IsPlaying && turns.TurnNumber > 1 && Objective is LeaderObjective leader && leader.IsTimed);
            Watch("mission.objective", () => IsPlaying && turns.TurnNumber > 1 && Objective != null && !(Objective is DefenseObjective) && !(Objective is LeaderObjective) && !(Objective is EvacuationObjective) && !(Objective is AmbushObjective) && !(Objective is StudyObjective) && !(Objective is EscortObjective));
            Watch("mission.escort", () => IsPlaying && Objective is EscortObjective escort && escort.IsTimed); // étape 154
            Watch("mission.study", () => IsPlaying && turns.TurnNumber > 1 && Objective is StudyObjective study && study.Read < study.Total);
            Watch("mission.condition", () => IsPlaying && MissionConditions.Current != MissionCondition.None);
            Watch("mission.veil", () => IsPlaying && HasVeil(selection.SelectedUnit));
            Watch("mission.breach", () => IsPlaying && turns.TurnNumber > 1 && HasBreachingCharge(selection.SelectedUnit));
            Watch("mission.fire", () => IsPlaying && turns.TurnNumber > 1 && HasIncendiary(selection.SelectedUnit));
            Watch("mission.medkit", () => IsPlaying && HasMedkit(selection.SelectedUnit) && MedkitRules.FindPatient(selection.Units, selection.SelectedUnit) != null);
            Watch("mission.device", () => IsPlaying && turns.TurnNumber > 1 && HasDevice(selection.SelectedUnit));
            Watch("mission.grenade", () => IsPlaying && visibleEnemies > 1 && turns.TurnNumber > 1 && !HasDevice(selection.SelectedUnit) && !HasVeil(selection.SelectedUnit));
            Watch("mission.overwatch", () => IsPlaying && visibleEnemies == 0 && turns.TurnNumber > 1);
            Watch("mission.group", () => IsPlaying && visibleEnemies == 0 && turns.TurnNumber > 1);
            Watch("mission.waypoint", () => IsPlaying && turns.TurnNumber > 3);
            Watch("mission.log", () => IsPlaying && turns.TurnNumber > 2 && CombatLog.Lines.Count > 8);
            Watch("mission.skill", () => IsPlaying && turns.TurnNumber > 2);
        }

        private MissionObjective Objective => map != null ? map.Objective : null;
        private bool HasGate => extraction != null && extraction.HasGate;

        protected override bool IsReady()
        {
            if (Time.timeScale <= 0f || mission.Outcome != MissionOutcome.InProgress || (reaction != null && reaction.IsReacting)
                || !(turns.IsPlayerTurn || turns.IsDeployment))
            {
                return false;
            }
            visibleEnemies = 0;
            visibleEnemyAlerted = false;
            visibleSwarm = false;
            visibleCannon = false;
            isHunted = false;
            foreach (Unit enemy in awareness.Enemies)
            {
                isHunted |= TargetFinder.IsInPlay(enemy) && awareness.IsEnemyAlerted(enemy) && enemy.TryGetComponent(out UnitCloak _); // étape 89
                if (TargetFinder.IsInPlay(enemy) && UnitVisibility.IsVisibleToPlayer(enemy))
                {
                    visibleEnemies++;
                    visibleEnemyAlerted |= awareness.IsEnemyAlerted(enemy);
                    visibleSwarm |= UnitEnemyType.IsSwarm(enemy);
                    visibleCannon |= UnitEnemyType.IsStationary(enemy);
                }
            }
            return true;
        }

        private bool HasDownedSoldier()
        {
            foreach (Unit soldier in awareness.Soldiers)
            {
                if (soldier != null && soldier.TryGetComponent(out UnitDowned downed) && downed.IsBleeding)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Un soldat est à côté d'un fût ou d'un conteneur (étape 69).</summary>
        private bool HasSoldierNearExplosive()
        {
            if (awareness.Grid == null || ExplosiveCover.Active.Count == 0)
            {
                return false;
            }
            foreach (Unit soldier in awareness.Soldiers)
            {
                if (TargetFinder.IsInPlay(soldier) && ExplosiveCover.IsNear(awareness.Grid, soldier.GridPosition))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Le soldat porte un fumigène, un leurre ou une balise (étape 90).</summary>
        private static bool HasDevice(Unit unit)
        {
            return unit != null && unit.TryGetComponent(out UnitGrenades grenades) && grenades.HasGrenade && grenades.Data.IsDevice && !grenades.Data.IsInstant;
        }

        /// <summary>Le soldat porte le voile d'un Ashrak (étape 118).</summary>
        private static bool HasVeil(Unit unit)
        {
            return unit != null && unit.TryGetComponent(out UnitGrenades grenades) && grenades.HasGrenade && grenades.Data.IsWorn;
        }

        /// <summary>Le soldat porte de quoi ouvrir un mur (étape 121).</summary>
        private static bool HasBreachingCharge(Unit unit)
        {
            return unit != null && unit.TryGetComponent(out UnitGrenades grenades) && grenades.HasGrenade && grenades.Data.OpensWalls;
        }

        /// <summary>Le soldat porte une grenade incendiaire (étape 124).</summary>
        private static bool HasIncendiary(Unit unit)
        {
            return unit != null && unit.TryGetComponent(out UnitGrenades grenades) && grenades.HasGrenade && grenades.Data.LeavesFire;
        }

        /// <summary>Le soldat porte une trousse de secours encore pleine (étape 120).</summary>
        private static bool HasMedkit(Unit unit)
        {
            return unit != null && unit.TryGetComponent(out UnitGrenades grenades) && grenades.HasGrenade && grenades.Data.Deploys == FieldDeviceKind.Medkit;
        }

        /// <summary>Un soldat est sous l'emprise du Nish'ta (étape 119).</summary>
        private bool HasControlledSoldier()
        {
            foreach (Unit soldier in awareness.Soldiers)
            {
                if (soldier != null && soldier.IsControlled)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Un ennemi en vue est assommé : il peut être capturé (étape 80).</summary>
        private bool HasStunnedEnemy()
        {
            foreach (Unit enemy in awareness.Enemies)
            {
                if (UnitStun.IsStunned(enemy) && CaptureInteraction.CanBeCaptured(enemy))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Un ennemi repéré est-il en vigilance (étape 101) ?</summary>
        private bool HasVisibleWatcher()
        {
            foreach (Unit enemy in awareness.Enemies)
            {
                if (TargetFinder.IsInPlay(enemy) && enemy.TryGetComponent(out UnitOverwatch overwatch) && overwatch.IsActive && UnitVisibility.IsVisibleToPlayer(enemy))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Un personnage visible est secoué (étape 66).</summary>
        private static bool HasShaken(IReadOnlyList<Unit> units)
        {
            foreach (Unit unit in units)
            {
                if (unit != null && unit.TryGetComponent(out UnitMorale morale) && morale.IsActive && UnitVisibility.IsVisibleToPlayer(unit))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Au moins la moitié de l'équipe est à terre ou morte, et un repli par la porte est possible.</summary>
        private bool IsLosing()
        {
            MissionStatus status = mission.GetStatus();
            int soldiers = status.SoldiersInField + status.Evacuated;
            mostSoldiers = Mathf.Max(mostSoldiers, soldiers);
            return HasGate && mission.Type != MissionType.BaseDefense && soldiers < mostSoldiers && soldiers * 2 <= mostSoldiers;
        }

        private bool IsSelectedUnitEmpty()
        {
            Unit unit = selection.SelectedUnit;
            return unit != null && unit.TryGetComponent(out UnitAmmo ammo) && ammo.IsEmpty;
        }

        /// <summary>Le soldat sélectionné peut monter à une échelle ce tour-ci : vers un toit (étape 77), ou vers l'étage d'une maison (étape 146).</summary>
        private bool CanClimb(bool toUpperFloor)
        {
            ReachableArea area = moves != null ? moves.CurrentArea : null;
            if (area == null)
            {
                return false;
            }
            foreach (GridLadder ladder in GridLadder.ActiveLadders)
            {
                GridPosition top = area.Grid.WorldToGrid(ladder.TopPoint + Vector3.up * 0.1f);
                if (area.Origin.Level == 0 && area.IsReachable(top) && RoofSection.IsSheltered(top) == toUpperFloor)
                {
                    return true;
                }
            }
            return false;
        }

        private bool HasSpentPoints()
        {
            foreach (Unit unit in selection.Units)
            {
                if (unit != null && unit.TryGetComponent(out UnitActionPoints points) && points.Current < points.Max)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
