using System;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Mission d'exploration (étape 125) : des dalles gravées à déchiffrer, puis rentrer par la porte. L'objectif est atteint dès que deux dalles
    /// sont lues ; l'escouade peut rester pour la dernière. Les dalles sont posées à plat : on marche dessus.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StudyObjective : MissionObjective
    {
        private readonly List<GridPosition> cells = new List<GridPosition>();
        private readonly List<int> work = new List<int>();
        private readonly List<StoneSlab> models = new List<StoneSlab>();
        private int target = -1;
        private string label = StudyRules.FormatAction(true, 0);

        /// <summary>Une dalle vient d'être étudiée (soldat, numéro de la dalle, entièrement déchiffrée).</summary>
        public static event Action<Unit, int, bool> Studied;

        public int Total => cells.Count;

        /// <summary>Dalles entièrement déchiffrées.</summary>
        public int Read
        {
            get
            {
                int read = 0;
                for (int i = 0; i < work.Count; i++)
                {
                    read += IsRead(i) ? 1 : 0;
                }
                return read;
            }
        }

        public override bool IsTimed => false;
        public override bool ShouldLeave => Read >= StudyRules.GetNeeded(Total);
        public override string Label => label;

        /// <summary>Chaque dalle a son propre repère (SlabLabels).</summary>
        public override string MarkerText => string.Empty;

        public override string Describe() => StudyRules.FormatProgress(Read, Total);

        public GridPosition GetCell(int index) => cells[index];
        public bool IsRead(int index) => work[index] >= StudyRules.WorkPerSlab;
        public string GetMarker(int index) => StudyRules.FormatMarker(work[index]);
        public Vector3 GetMarkerPosition(int index) => GridManager.Grid.GridToWorld(cells[index]) + Vector3.up * 1.6f;

        /// <summary>Dalles déchiffrées au bout du compte : toutes si la zone est sécurisée, l'équipe a alors le temps qu'il faut.</summary>
        public int GetFinalRead(bool zoneSecured) => zoneSecured ? Total : Read;

        /// <summary>Appelé par MissionMapBuilder, avant Initialize. La première dalle est celle du site.</summary>
        internal void AddSlab(GridPosition cell, StoneSlab model)
        {
            cells.Add(cell);
            work.Add(0);
            models.Add(model);
        }

        public override bool CanInteract(Unit unit)
        {
            target = FindSlab(unit);
            if (target < 0)
            {
                return false;
            }
            label = StudyRules.FormatAction(UnitClass.CanDecipher(unit), work[target]);
            return true;
        }

        public override void Interact(Unit unit)
        {
            int index = FindSlab(unit);
            if (index < 0)
            {
                return;
            }
            work[index] = Mathf.Min(StudyRules.WorkPerSlab, work[index] + StudyRules.GetWork(UnitClass.CanDecipher(unit)));
            Debug.Log(LogPrefix + $"{unit.DisplayName} étudie la dalle {index + 1} ({work[index]}/{StudyRules.WorkPerSlab}).", this);
            RefreshModel(index);
            PointToNextSlab();
            Studied?.Invoke(unit, index, IsRead(index));
            if (ShouldLeave)
            {
                Mission.MarkObjectiveDone();
            }
            NotifyChanged();
        }

        /// <summary>Dalle à portée de ce soldat (-1 : aucune) : celle qui est déjà commencée d'abord.</summary>
        private int FindSlab(Unit unit)
        {
            TacticalGrid grid = GridManager != null ? GridManager.Grid : null;
            int best = -1;
            if (grid == null || unit == null || unit.Team != UnitTeam.Player || unit.IsCaptive || !unit.IsPlacedOnGrid)
            {
                return best;
            }
            for (int i = 0; i < cells.Count; i++)
            {
                if (!IsRead(i) && InteractionRules.CanReach(grid, unit.GridPosition, cells[i]) && (best < 0 || work[i] > work[best]))
                {
                    best = i;
                }
            }
            return best;
        }

        /// <summary>La case de l'objectif est celle de la première dalle à lire.</summary>
        private void PointToNextSlab()
        {
            for (int i = 0; i < cells.Count; i++)
            {
                if (!IsRead(i))
                {
                    Cell = cells[i];
                    return;
                }
            }
        }

        private void RefreshModel(int index)
        {
            if (models[index] != null)
            {
                models[index].Show(work[index] / (float)StudyRules.WorkPerSlab);
            }
        }

        protected override void OnTimeOut()
        {
        }

        internal override void Capture(ObjectiveSnapshot saved)
        {
            base.Capture(saved);
            saved.slabs = new List<int>(work);
        }

        internal override void RestoreState(ObjectiveSnapshot saved, Func<string, Unit> findUnit)
        {
            for (int i = 0; saved.slabs != null && i < saved.slabs.Count && i < work.Count; i++)
            {
                work[i] = saved.slabs[i];
                RefreshModel(i);
            }
            PointToNextSlab();
            base.RestoreState(saved, findUnit);
        }
    }
}
