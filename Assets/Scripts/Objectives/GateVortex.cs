using System;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Vortex instable de la porte (étape 142), ajouté à la porte par MissionMapBuilder. À l'ouverture, tout ce qui se tient devant l'anneau est
    /// emporté, sans tenir compte de l'armure ni du bouclier.
    /// - Porte ouverte par l'escouade (DHD) : impossible tant que l'un des nôtres est devant ; les ennemis emportés comptent pour celui qui compose.
    /// - Porte ouverte par l'ennemi (défense de la base) : les chevrons préviennent un tour avant ; un soldat resté devant est perdu.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GateVortex : MonoBehaviour
    {
        private const string LogPrefix = "[GateVortex] ";

        private readonly List<Unit> units = new List<Unit>();
        private List<Vector2Int> cells = new List<Vector2Int>();
        private StargateView gate;
        private ReinforcementController attackers;

        /// <summary>Prévient que le vortex vient d'emporter ces personnages (jamais vide).</summary>
        public static event Action<IReadOnlyList<Unit>> Swept;

        /// <summary>Cases touchées.</summary>
        public IReadOnlyList<Vector2Int> Cells => cells;

        /// <summary>L'ennemi compose notre adresse : le vortex jaillira pendant son prochain tour.</summary>
        public bool IsThreatening => attackers != null && attackers.UsesGate && attackers.IsIncoming;

        public static GateVortex Create(StargateView stargate, MapLayout layout)
        {
            var vortex = stargate.gameObject.AddComponent<GateVortex>();
            vortex.gate = stargate;
            vortex.cells = VortexRules.GetCells(layout.GateCell, layout.GateFacing);
            return vortex;
        }

        public bool Contains(Unit unit)
        {
            return unit != null && unit.IsPlacedOnGrid && unit.GridPosition.Level == 0 && cells.Contains(new Vector2Int(unit.GridPosition.X, unit.GridPosition.Z));
        }

        /// <summary>Un des nôtres devant la porte, debout ou à terre (null : la place est libre).</summary>
        public Unit FindFriend()
        {
            return units.Find(unit => unit != null && unit.Team == UnitTeam.Player && !unit.IsEliminated && Contains(unit));
        }

        /// <summary>Ennemis visibles devant la porte.</summary>
        public int CountVisibleEnemies()
        {
            int count = 0;
            for (int i = 0; i < units.Count; i++)
            {
                count += units[i] != null && units[i].Team == UnitTeam.Enemy && !units[i].IsEliminated && Contains(units[i])
                    && UnitVisibility.IsVisibleToPlayer(units[i]) ? 1 : 0;
            }
            return count;
        }

        /// <summary>
        /// La porte s'ouvre : le vortex jaillit et emporte ceux qui se tiennent devant. dialer : le soldat qui a composé l'adresse (nos personnages
        /// sont alors toujours épargnés : il n'aurait pas pu composer avec l'un d'eux devant) ; null : l'ennemi.
        /// </summary>
        public void Burst(Unit dialer, bool sparesSquad)
        {
            Collect();
            gate.PlayVortex(VortexRules.Depth);
            List<Unit> victims = units.FindAll(unit => !unit.IsEliminated && Contains(unit) && (!sparesSquad || unit.Team != UnitTeam.Player));
            foreach (Unit victim in victims)
            {
                Destroy(victim, dialer);
            }
            if (victims.Count > 0)
            {
                Debug.Log(LogPrefix + $"Le vortex emporte {FormatNames(victims)}.", this);
                Swept?.Invoke(victims);
            }
        }

        private static void Destroy(Unit victim, Unit dialer)
        {
            if (victim.TryGetComponent(out Health health))
            {
                health.TakeDamage(health.Current, dialer); // ni armure, ni bouclier
            }
            if (victim.IsDowned && victim.TryGetComponent(out UnitDowned downed))
            {
                downed.DieAtOnce(); // personne à secourir
            }
        }

        /// <summary>« Jaffa A », « Jaffa A et Jaffa B », « Jaffa A, Jaffa B et Jaffa C ».</summary>
        public static string FormatNames(IReadOnlyList<Unit> victims)
        {
            string text = string.Empty;
            for (int i = 0; i < victims.Count; i++)
            {
                text += (i == 0 ? string.Empty : i == victims.Count - 1 ? " et " : ", ") + victims[i].DisplayName;
            }
            return text;
        }

        private void Collect()
        {
            units.Clear();
            units.AddRange(FindObjectsByType<Unit>());
        }

        private void Start()
        {
            attackers = FindAnyObjectByType<ReinforcementController>();
            Collect(); // les renforts en réserve existent déjà
        }
    }
}
