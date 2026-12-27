using System.Collections.Generic;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Compte les tirs, les dégâts et les cases parcourues de chaque membre de l'escouade pendant une mission (étape 156).
    /// Il écoute seulement : aucune règle n'en dépend. Créé par MissionMapBuilder, à côté des faits d'armes.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CombatStats : MonoBehaviour
    {
        private readonly Dictionary<Unit, CombatRecord> records = new Dictionary<Unit, CombatRecord>();
        private ShotController shots;

        public static CombatStats Active { get; private set; }

        private void OnEnable()
        {
            Active = this;
            shots = FindAnyObjectByType<ShotController>();
            if (shots != null)
            {
                shots.ShotResolved += OnShotResolved;
            }
            Health.AnyDamaged += OnDamaged;
            UnitMovement.AnyCellReached += OnCellReached;
        }

        private void OnDisable()
        {
            if (Active == this)
            {
                Active = null;
            }
            if (shots != null)
            {
                shots.ShotResolved -= OnShotResolved;
            }
            Health.AnyDamaged -= OnDamaged;
            UnitMovement.AnyCellReached -= OnCellReached;
        }

        /// <summary>Ce que ce personnage a fait jusqu'ici (null : rien).</summary>
        public CombatRecord Find(Unit unit) => unit != null && records.TryGetValue(unit, out CombatRecord record) ? record : null;

        /// <summary>Distinctions de l'escouade, dans l'ordre des vignettes.</summary>
        public List<CombatHonour> GetHonours(IReadOnlyList<Unit> squad)
        {
            var entries = new List<(string name, CombatRecord record)>();
            for (int i = 0; squad != null && i < squad.Count; i++)
            {
                CombatRecord record = Find(squad[i]);
                if (record != null)
                {
                    entries.Add((squad[i].DisplayName, record));
                }
            }
            return CombatHonours.Choose(entries);
        }

        /// <summary>Un des nôtres, maître de ses actes : pas un canon piraté, ni un soldat sous Nish'ta.</summary>
        private static bool Counts(Unit unit) => unit != null && unit.Team == UnitTeam.Player && !unit.IsHacked && !unit.IsControlled;

        private CombatRecord Get(Unit unit)
        {
            if (!records.TryGetValue(unit, out CombatRecord record))
            {
                records[unit] = record = new CombatRecord();
            }
            return record;
        }

        private void OnShotResolved(Unit shooter, Unit target, ShotResult result)
        {
            if (shooter == null || target == null || result.IsMelee || shooter.Team == target.Team)
            {
                return;
            }
            if (Counts(shooter))
            {
                CombatRecord record = Get(shooter);
                record.shots++;
                record.hits += result.IsHit ? 1 : 0;
                record.criticals += result.IsCritical ? 1 : 0;
            }
            else if (target.Team == UnitTeam.Player)
            {
                Get(target).shotsFaced++;
            }
        }

        private void OnDamaged(Health health, int amount)
        {
            if (amount <= 0 || !health.TryGetComponent(out Unit victim))
            {
                return;
            }
            if (victim.Team == UnitTeam.Player)
            {
                Get(victim).damageTaken += amount;
            }
            else if (Counts(health.LastAttacker))
            {
                Get(health.LastAttacker).damage += amount;
            }
        }

        private void OnCellReached(UnitMovement movement)
        {
            if (movement.TryGetComponent(out Unit unit) && Counts(unit))
            {
                Get(unit).cells++;
            }
        }

        /// <summary>Reprise d'une mission sauvegardée.</summary>
        internal void RestoreState(Unit unit, CombatRecord saved)
        {
            if (unit != null && saved != null && !saved.IsEmpty)
            {
                records[unit] = saved.Clone();
            }
        }
    }
}
