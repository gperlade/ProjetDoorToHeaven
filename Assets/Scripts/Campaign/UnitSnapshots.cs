using System;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Sauvegarde en mission (étape 55), partie « personnages » : lit l'état d'un soldat ou d'un ennemi, et le remet.
    /// Chaque composant garde la responsabilité de son état (méthodes RestoreState) ; ce script fait seulement le tour des composants.
    /// </summary>
    internal static class UnitSnapshots
    {
        public static UnitSnapshot Capture(Unit unit)
        {
            var saved = new UnitSnapshot
            {
                name = unit.name,
                cell = new SavedCell(unit.GridPosition),
                placed = unit.IsPlacedOnGrid,
                eliminated = unit.IsEliminated,
                detained = unit.IsDetained,
                captor = NameOf(unit.Captor),
                hacked = unit.IsHacked,
                downed = unit.IsDowned,
                captive = unit.IsCaptive,
                evacuated = unit.IsEvacuated,
                beamedHome = unit.IsBeamedHome,
                inReserve = unit.IsInReserve,
                incoming = unit.IsIncoming,
                arrivalCancelled = unit.IsArrivalCancelled,
                refusedSurrender = unit.HasRefusedSurrender,
                carried = NameOf(unit.Carried)
            };
            if (unit.TryGetComponent(out Health health))
            {
                saved.health = health.Current;
                saved.lastAttacker = NameOf(health.LastAttacker);
            }
            if (unit.TryGetComponent(out UnitDowned downed))
            {
                saved.wasDowned = downed.WasDowned;
                saved.savedComrade = downed.HasSavedComrade;
                saved.bleedOutTurns = downed.TurnsLeft;
            }
            saved.record = CombatStats.Active != null ? CombatStats.Active.Find(unit)?.Clone() ?? new CombatRecord() : new CombatRecord(); // étape 156
            if (unit.TryGetComponent(out UnitGrenades grenades))
            {
                saved.grenadesThrown = grenades.SavedThrown; // compté dans le bilan, même pour un soldat déjà rentré
            }
            if (unit.IsEliminated || unit.IsEvacuated)
            {
                return saved; // hors de la mission : le reste ne sert plus
            }

            if (unit.TryGetComponent(out UnitAnimator animated))
            {
                saved.yaw = Mathf.Round(animated.FacingYaw * 10f) / 10f;
            }
            if (unit.TryGetComponent(out UnitArmor armor))
            {
                saved.armor = armor.SavedPoints;
                saved.armorWear = armor.SavedWear;
            }
            if (unit.TryGetComponent(out UnitEnergyShield shield))
            {
                saved.shield = shield.SavedPoints;
                saved.shieldMax = shield.Max;
            }
            if (unit.TryGetComponent(out UnitActionPoints points))
            {
                saved.actionPoints = points.Current;
            }
            if (unit.TryGetComponent(out UnitAmmo ammo))
            {
                saved.ammo = ammo.SavedRounds;
            }
            if (unit.TryGetComponent(out UnitSidearm sidearm))
            {
                saved.sidearmInHand = sidearm.IsInHand;
                saved.stowedAmmo = sidearm.SavedStowedRounds;
            }
            if (unit.TryGetComponent(out UnitWeaponModule module))
            {
                saved.moduleUses = module.Uses;
            }
            if (unit.TryGetComponent(out UnitVehicle vehicle))
            {
                saved.repairs = vehicle.Repairs;
            }
            CaptureStatuses(unit, saved);
            if (unit.TryGetComponent(out UnitSkills skills))
            {
                skills.Capture(out saved.skillTurns, out saved.skillUses);
            }
            EnemySkills.Capture(unit, saved.enemySkills);
            if (unit.TryGetComponent(out UnitVisibility visibility))
            {
                saved.visible = visibility.IsVisible;
            }
            return saved;
        }

        private static void CaptureStatuses(Unit unit, UnitSnapshot saved)
        {
            saved.hunkered = unit.TryGetComponent(out UnitHunker hunker) && hunker.IsActive;
            if (unit.TryGetComponent(out UnitOverwatch overwatch) && overwatch.IsActive)
            {
                saved.overwatch = true;
                saved.overwatchDirection = overwatch.Direction;
            }
            if (unit.TryGetComponent(out UnitStun stun))
            {
                saved.stunPending = stun.SavedPending;
                saved.stunSkipping = stun.SavedSkipping;
            }
            if (unit.TryGetComponent(out UnitMorale morale))
            {
                saved.shakenPending = morale.SavedPending;
                saved.shakenActive = morale.SavedActive;
            }
            if (unit.TryGetComponent(out UnitSuppression suppression) && suppression.IsActive)
            {
                saved.suppression = suppression.AimPenalty;
                saved.suppressedBy = NameOf(suppression.Source);
            }
            if (unit.TryGetComponent(out UnitPreparedShot aim))
            {
                saved.aimsAt = NameOf(aim.Target); // étape 137
            }
            if (unit.TryGetComponent(out UnitBuffs buffs))
            {
                buffs.Capture(saved.buffs);
            }
            if (unit.TryGetComponent(out UnitCloak cloak))
            {
                saved.cloaked = cloak.IsUp;
                saved.cloakJammed = cloak.IsJammed;
            }
            saved.veilLastTurn = unit.TryGetComponent(out UnitVeil veil) ? veil.LastTurn : 0;
            if (unit.TryGetComponent(out UnitNishta nishta))
            {
                saved.nishtaLastTurn = nishta.LastTurn;
                saved.nishtaPriest = NameOf(nishta.Priest);
                saved.nishtaRecovered = nishta.HasRecovered;
            }
        }

        /// <summary>
        /// Remet un personnage sur sa case, avec sa santé et son équipement. Tous les personnages doivent d'abord avoir quitté leur case
        /// de départ. Retourne false si sa case ne peut pas le recevoir (carte différente).
        /// </summary>
        public static bool RestoreBody(Unit unit, UnitSnapshot saved, Func<string, Unit> findUnit)
        {
            if (!unit.RestorePlacement(saved.placed, saved.cell.ToPosition(), saved.inReserve, saved.incoming, saved.arrivalCancelled))
            {
                return false;
            }
            if (unit.TryGetComponent(out Health health))
            {
                health.RestoreState(saved.health, findUnit(saved.lastAttacker));
            }
            CombatStats.Active?.RestoreState(unit, saved.record);
            if (unit.TryGetComponent(out UnitGrenades grenades))
            {
                grenades.RestoreState(saved.grenadesThrown);
            }
            if (saved.eliminated || saved.evacuated)
            {
                if (unit.TryGetComponent(out UnitDowned lost))
                {
                    lost.RestoreState(saved.wasDowned, false, 0, saved.savedComrade);
                }
                if (saved.evacuated)
                {
                    unit.SetDowned(saved.downed); // rentré sur les épaules d'un camarade : toujours à terre
                    unit.RestoreEvacuated(saved.beamedHome);
                }
                else if (saved.hacked)
                {
                    unit.Hack(findUnit(saved.captor)); // étape 94 : il reste debout, sur sa case
                    if (unit.TryGetComponent(out UnitVisibility seen))
                    {
                        seen.SetVisible(true);
                    }
                }
                else
                {
                    if (saved.detained)
                    {
                        unit.MarkDetained(findUnit(saved.captor)); // étape 80
                    }
                    unit.MarkEliminated();
                    unit.gameObject.SetActive(false);
                }
                return true;
            }
            unit.SetCaptive(saved.captive);
            if (saved.refusedSurrender)
            {
                unit.RefuseSurrender(); // étape 139
            }
            if (unit.TryGetComponent(out UnitVehicle vehicle))
            {
                vehicle.RestoreState(saved.repairs);
            }
            if (unit.TryGetComponent(out UnitAnimator animated))
            {
                animated.RestoreFacing(saved.yaw);
            }
            if (unit.TryGetComponent(out UnitArmor armor))
            {
                armor.RestoreState(saved.armor, saved.armorWear);
            }
            if (saved.shieldMax > 0 && unit.Team == UnitTeam.Player)
            {
                UnitEnergyShield.GetOrAdd(unit).Configure(saved.shieldMax); // reçu pendant la mission (étape 91)
            }
            if (unit.TryGetComponent(out UnitEnergyShield shield))
            {
                shield.RestoreState(saved.shield);
            }
            if (unit.TryGetComponent(out UnitWeaponModule module))
            {
                module.RestoreState(saved.moduleUses);
            }
            if (unit.TryGetComponent(out UnitSidearm sidearm))
            {
                sidearm.RestoreState(saved.sidearmInHand, saved.stowedAmmo); // avant les munitions : elles sont celles de l'arme en main
            }
            if (unit.TryGetComponent(out UnitAmmo ammo))
            {
                ammo.RestoreState(saved.ammo);
            }
            if (unit.TryGetComponent(out UnitSkills skills))
            {
                skills.RestoreState(saved.skillTurns, saved.skillUses);
            }
            EnemySkills.Restore(unit, saved.enemySkills);
            if (unit.TryGetComponent(out UnitCloak cloak))
            {
                cloak.RestoreState(saved.cloaked, saved.cloakJammed);
            }
            if (unit.TryGetComponent(out UnitVisibility visibility))
            {
                visibility.SetVisible(saved.visible);
                visibility.Reapply(); // la barre de vie d'un ennemi arrivé par les anneaux a été créée après sa mise en réserve
            }
            return true;
        }

        /// <summary>
        /// Remet les états qui désignent d'autres personnages ou qui dépendent d'eux (porté, sous suppression, vigilance…), une fois tout
        /// le monde en place. Les points d'action viennent en dernier : assommer ou relever quelqu'un les change.
        /// </summary>
        public static void RestoreStatuses(Unit unit, UnitSnapshot saved, Func<string, Unit> findUnit)
        {
            if (saved.eliminated || saved.evacuated)
            {
                return;
            }
            if (unit.TryGetComponent(out UnitDowned downed))
            {
                downed.RestoreState(saved.wasDowned, saved.downed, saved.bleedOutTurns, saved.savedComrade);
            }
            Unit carried = findUnit(saved.carried);
            if (carried != null)
            {
                unit.RestoreCarry(carried);
            }
            if (saved.hunkered && unit.TryGetComponent(out UnitHunker hunker))
            {
                hunker.Activate();
            }
            if (saved.overwatch && unit.TryGetComponent(out UnitOverwatch overwatch))
            {
                overwatch.Activate(saved.overwatchDirection);
            }
            if (unit.TryGetComponent(out UnitStun stun))
            {
                stun.RestoreState(saved.stunPending, saved.stunSkipping);
            }
            if (unit.TryGetComponent(out UnitMorale morale))
            {
                morale.RestoreState(saved.shakenPending, saved.shakenActive);
            }
            if (saved.suppression > 0 && unit.TryGetComponent(out UnitSuppression suppression))
            {
                suppression.Apply(saved.suppression, findUnit(saved.suppressedBy));
            }
            if (saved.buffs.Count > 0)
            {
                UnitBuffs.GetOrAdd(unit).RestoreState(saved.buffs);
            }
            Unit aimedSoldier = findUnit(saved.aimsAt);
            if (aimedSoldier != null)
            {
                UnitPreparedShot.GetOrAdd(unit).Begin(aimedSoldier); // étape 137
            }
            UnitVeil.Restore(unit, saved.veilLastTurn);
            UnitNishta.Restore(unit, saved.nishtaLastTurn, findUnit(saved.nishtaPriest), saved.nishtaRecovered);
            if (unit.TryGetComponent(out UnitActionPoints points))
            {
                points.RestoreState(saved.actionPoints);
            }
        }

        private static string NameOf(Unit unit) => unit != null ? unit.name : string.Empty;
    }
}
