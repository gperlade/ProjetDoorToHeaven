using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.Audio
{
    /// <summary>
    /// Sons d'une mission (étape 54) : écoute les événements du combat (tirs, explosions, pas, tours…) et demande le son
    /// correspondant. Aucun système de jeu ne connaît les sons : ce script est le seul à faire le lien.
    /// Les pas et les gestes d'un ennemi caché par le brouillard de guerre sont muets : ils trahiraient sa position.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MissionSounds : MonoBehaviour
    {
        private const float ImpactDelay = 0.08f;

        private readonly List<Unit> units = new List<Unit>();
        private MissionMapBuilder map;
        private ShotController shots;
        private GrenadeThrower grenades;
        private MeleeController melee;
        private SkillController skills;
        private EnemySkillController enemySkills;
        private InteractController interactions;
        private ExtractionController extraction;
        private EnemyAwareness awareness;
        private ReinforcementController reinforcements;
        private GliderController glider;
        private AirSupportController airSupport;
        private TurnManager turns;
        private MissionController mission;
        private GridManager gridManager;
        private SoundId footstep = SoundId.FootstepEarth;

        private IEnumerator Start()
        {
            map = FindAnyObjectByType<MissionMapBuilder>();
            MissionPlan plan = map != null ? map.Plan : null;
            footstep = SoundRules.GetFootstep(plan);
            SoundPlayer.SetAmbience(SoundRules.GetAmbience(plan));

            shots = FindAnyObjectByType<ShotController>();
            grenades = FindAnyObjectByType<GrenadeThrower>();
            melee = FindAnyObjectByType<MeleeController>();
            skills = FindAnyObjectByType<SkillController>();
            enemySkills = FindAnyObjectByType<EnemySkillController>();
            interactions = FindAnyObjectByType<InteractController>();
            extraction = FindAnyObjectByType<ExtractionController>();
            awareness = FindAnyObjectByType<EnemyAwareness>();
            reinforcements = FindAnyObjectByType<ReinforcementController>();
            glider = FindAnyObjectByType<GliderController>();
            airSupport = FindAnyObjectByType<AirSupportController>(); // étape 140
            turns = FindAnyObjectByType<TurnManager>();
            mission = FindAnyObjectByType<MissionController>();
            gridManager = FindAnyObjectByType<GridManager>();
            units.AddRange(FindObjectsByType<Unit>());
            while (turns != null && turns.IsRestoring)
            {
                yield return null; // mission reprise (étape 55) : la remise en place des personnages ne fait pas de bruit
            }
            Subscribe(true);
        }

        private void OnDestroy()
        {
            Subscribe(false);
        }

        /// <summary>Abonnement (ou désabonnement) à tous les événements, au même endroit pour n'en oublier aucun.</summary>
        private void Subscribe(bool on)
        {
            if (shots != null)
            {
                if (on) shots.ShotResolved += OnShotResolved; else shots.ShotResolved -= OnShotResolved;
                if (on) shots.CoverShot += OnCoverShot; else shots.CoverShot -= OnCoverShot;
            }
            if (grenades != null)
            {
                if (on) grenades.ThrowStarted += OnThrowStarted; else grenades.ThrowStarted -= OnThrowStarted;
                if (on) grenades.Exploded += OnExploded; else grenades.Exploded -= OnExploded;
                if (on) grenades.DeviceLanded += OnDeviceLanded; else grenades.DeviceLanded -= OnDeviceLanded;
                if (on) grenades.Treated += OnTreated; else grenades.Treated -= OnTreated;
            }
            if (on) UnitVeil.Switched += OnVeilSwitched; else UnitVeil.Switched -= OnVeilSwitched;
            if (melee != null)
            {
                if (on) melee.Struck += OnStruck; else melee.Struck -= OnStruck;
            }
            if (skills != null)
            {
                if (on) skills.SkillUsed += OnSkillUsed; else skills.SkillUsed -= OnSkillUsed;
            }
            if (enemySkills != null)
            {
                if (on) enemySkills.SkillAnnounced += OnEnemySkill; else enemySkills.SkillAnnounced -= OnEnemySkill;
            }
            if (interactions != null)
            {
                if (on) interactions.Interacted += OnInteracted; else interactions.Interacted -= OnInteracted;
            }
            if (extraction != null)
            {
                if (on) extraction.GateOpened += OnGateOpened; else extraction.GateOpened -= OnGateOpened;
            }
            if (awareness != null)
            {
                if (on) awareness.Alerted += OnAlerted; else awareness.Alerted -= OnAlerted;
            }
            if (glider != null)
            {
                if (on)
                {
                    glider.Announced += OnGlider;
                    glider.ShotLanded += OnGliderShot;
                    glider.Crashed += OnGliderCrashed;
                }
                else
                {
                    glider.Announced -= OnGlider;
                    glider.ShotLanded -= OnGliderShot;
                    glider.Crashed -= OnGliderCrashed;
                }
            }
            if (airSupport != null)
            {
                if (on) airSupport.ShotLanded += OnGliderShot; else airSupport.ShotLanded -= OnGliderShot;
            }
            if (reinforcements != null)
            {
                if (on) reinforcements.Announced += OnReinforcements; else reinforcements.Announced -= OnReinforcements;
            }
            if (on) Objectives.IrisConsole.Closed += OnIrisClosed; else Objectives.IrisConsole.Closed -= OnIrisClosed;
            if (on) Maps.TransportRings.Activated += OnRingsActivated; else Maps.TransportRings.Activated -= OnRingsActivated; // étape 97
            if (on) EmergencyBeam.Used += OnBeamUsed; else EmergencyBeam.Used -= OnBeamUsed;
            if (turns != null)
            {
                if (on) turns.PhaseChanged += OnPhaseChanged; else turns.PhaseChanged -= OnPhaseChanged;
            }
            if (mission != null)
            {
                if (on) mission.MissionEnded += OnMissionEnded; else mission.MissionEnded -= OnMissionEnded;
            }
            if (on) GridDoor.Opened += OnDoorOpened; else GridDoor.Opened -= OnDoorOpened;
            foreach (Unit unit in units)
            {
                if (unit != null)
                {
                    SubscribeUnit(unit, on);
                }
            }
        }

        private void SubscribeUnit(Unit unit, bool on)
        {
            if (on) unit.DownedChanged += OnDownedChanged; else unit.DownedChanged -= OnDownedChanged;
            if (on) unit.Eliminated += OnEliminated; else unit.Eliminated -= OnEliminated;
            if (unit.TryGetComponent(out UnitMovement movement))
            {
                if (on) movement.CellReached += OnCellReached; else movement.CellReached -= OnCellReached;
            }
            if (unit.TryGetComponent(out UnitAmmo ammo))
            {
                if (on) ammo.Reloaded += OnReloaded; else ammo.Reloaded -= OnReloaded;
            }
            if (unit.TryGetComponent(out UnitOverwatch overwatch))
            {
                if (on) overwatch.Changed += OnOverwatchChanged; else overwatch.Changed -= OnOverwatchChanged;
            }
            if (unit.TryGetComponent(out UnitHunker hunker))
            {
                if (on) hunker.Changed += OnHunkerChanged; else hunker.Changed -= OnHunkerChanged;
            }
        }

        // ------------------------------------------------------------------
        // Combat
        // ------------------------------------------------------------------

        private static void OnShotResolved(Unit shooter, Unit target, ShotResult result)
        {
            WeaponData weapon = shooter.TryGetComponent(out Combatant combatant) ? combatant.Weapon : null;
            SoundPlayer.PlayAt(SoundRules.GetShotSound(weapon), shooter.transform.position);
            SoundId impact = SoundRules.GetImpactSound(weapon, result);
            if (impact != SoundId.None)
            {
                SoundPlayer.PlayAt(impact, target.transform.position, ImpactDelay);
            }
        }

        private static void OnCoverShot(Unit shooter, Vector3 point)
        {
            SoundPlayer.PlayAt(SoundRules.GetShotSound(shooter.TryGetComponent(out Combatant combatant) ? combatant.Weapon : null), shooter.transform.position);
        }

        private static void OnThrowStarted(Unit unit, Vector3 from, Vector3 to, float duration) => SoundPlayer.PlayAt(SoundId.GrenadeThrow, from);

        private static void OnExploded(GrenadeExplosion explosion)
        {
            SoundPlayer.PlayAt(explosion.IsStun ? SoundId.StunExplosion : SoundId.Explosion, explosion.WorldCenter);
            if (explosion.DestroyedCovers > 0)
            {
                SoundPlayer.PlayAt(SoundId.CoverDestroyed, explosion.WorldCenter, 0.15f);
            }
        }

        private static void OnDeviceLanded(Vector3 point) => SoundPlayer.PlayAt(SoundId.Interact, point); // étape 90 : discret, pas d'explosion

        private static void OnTreated(Unit user, Unit patient, int healed) => SoundPlayer.PlayAt(SoundId.Heal, patient.transform.position); // étape 120

        private static void OnStruck(Unit attacker, Unit target, ShotResult result) =>
            SoundPlayer.PlayAt(result.ShieldAbsorbed > 0 ? SoundId.ShieldHit : SoundId.MeleeHit, target.transform.position);

        private static void OnSkillUsed(Unit user, Unit target, SkillData skill, int value)
        {
            if (skill.Kind == SkillKind.Suppression)
            {
                return; // le tir de suppression a son propre bruit (SuppressionFireView)
            }
            Unit focus = target != null ? target : user;
            SoundPlayer.PlayAt(skill.Kind == SkillKind.Heal || skill.Kind == SkillKind.AncientHealing ? SoundId.Heal : SoundId.Skill, focus.transform.position);
        }

        private static void OnEnemySkill(Unit user, Unit target, SkillData skill) => SoundPlayer.PlayAt(SoundId.Skill, user.transform.position);

        private static void OnVeilSwitched(UnitVeil veil, bool on)
        {
            if (on)
            {
                PlayIfSeen(SoundId.Skill, veil); // étape 118
            }
        }

        private static void OnReloaded(UnitAmmo ammo) => PlayIfSeen(SoundId.Reload, ammo);

        private static void OnOverwatchChanged(UnitOverwatch overwatch)
        {
            if (overwatch.IsActive)
            {
                PlayIfSeen(SoundId.Overwatch, overwatch);
            }
        }

        private static void OnHunkerChanged(UnitHunker hunker)
        {
            if (hunker.IsActive)
            {
                PlayIfSeen(SoundId.Hunker, hunker);
            }
        }

        // ------------------------------------------------------------------
        // Personnages et décor
        // ------------------------------------------------------------------

        private void OnCellReached(UnitMovement movement, GridPosition cell) => PlayIfSeen(footstep, movement);

        private static void OnDownedChanged(Unit unit)
        {
            if (unit.IsDowned)
            {
                SoundPlayer.PlayAt(SoundId.BodyFall, unit.transform.position, 0.35f);
            }
        }

        private static void OnEliminated(Unit unit)
        {
            if (!unit.IsHacked) // un canon piraté reste debout (étape 94)
            {
                SoundPlayer.PlayAt(SoundId.BodyFall, unit.transform.position, 0.35f);
            }
        }

        private static void OnDoorOpened(GridDoor door) => SoundPlayer.PlayAt(SoundId.DoorOpen, door.transform.position);

        private static void OnInteracted(Unit unit, string message) => SoundPlayer.PlayAt(SoundId.Interact, unit.transform.position);

        private static void PlayIfSeen(SoundId sound, Component source)
        {
            if (UnitVisibility.IsVisibleToPlayer(source))
            {
                SoundPlayer.PlayAt(sound, source.transform.position);
            }
        }

        // ------------------------------------------------------------------
        // Déroulement
        // ------------------------------------------------------------------

        private static void OnGateOpened() => SoundPlayer.Play(SoundId.GateOpen);

        private static void OnAlerted() => SoundPlayer.Play(SoundId.Alert);

        private static void OnGlider(bool announced) => SoundPlayer.Play(announced ? SoundId.Reinforcements : SoundId.None);

        private static void OnIrisClosed(Objectives.IrisConsole console)
        {
            SoundPlayer.Play(SoundId.CoverDestroyed); // étape 72 : le choc sourd contre le métal
            SoundPlayer.Play(SoundId.DoorOpen);
        }

        private static void OnRingsActivated(Vector3 destination) => SoundPlayer.PlayAt(SoundId.TransportRings, destination);

        private static void OnBeamUsed(Unit unit) => SoundPlayer.PlayAt(SoundId.TransportRings, unit.transform.position); // étape 83

        private static void OnGliderCrashed(Vector3 position) => SoundPlayer.PlayAt(SoundId.Explosion, position);

        private static void OnGliderShot(Vector3 position) => SoundPlayer.PlayAt(SoundId.StaffShot, position);

        private void OnReinforcements(bool announced)
        {
            SoundPlayer.Play(announced ? SoundId.Reinforcements : SoundId.None);
            if (reinforcements != null && reinforcements.UsesGate)
            {
                SoundPlayer.Play(announced ? SoundId.GateTurn : SoundId.GateOpen); // étape 56 : par notre porte
                return;
            }
            if (!announced && reinforcements != null && reinforcements.UsesSpawner)
            {
                return; // étape 85 : pas d'anneaux
            }
            if (!announced && gridManager != null && gridManager.Grid != null)
            {
                SoundPlayer.PlayAt(SoundId.TransportRings, gridManager.Grid.GridToWorld(reinforcements.Site));
            }
        }

        private static void OnPhaseChanged(TurnPhase phase)
        {
            if (phase == TurnPhase.Player)
            {
                SoundPlayer.Play(SoundId.PlayerTurn);
            }
            else if (phase == TurnPhase.Enemy)
            {
                SoundPlayer.Play(SoundId.EnemyTurn);
            }
        }

        private static void OnMissionEnded(MissionOutcome outcome) =>
            SoundPlayer.Play(outcome == MissionOutcome.Victory ? SoundId.Victory : SoundId.Defeat);
    }
}
