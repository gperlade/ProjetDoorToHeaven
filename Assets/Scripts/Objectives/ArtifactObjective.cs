using DoorToHeaven.Campaign;
using System;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Mission de récupération (étape 40d) : un artefact posé sur son socle. Un soldat voisin le prend (1 point d'action) et le porte ;
    /// s'il tombe, l'artefact reste sur sa case et un autre soldat peut le reprendre. Objectif atteint quand le porteur passe la porte.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ArtifactObjective : MissionObjective
    {
        [Tooltip("L'objet lui-même (le socle reste en place quand il est pris).")]
        [SerializeField] private Transform artifact;

        private Unit carrier;
        private bool safe;

        /// <summary>Soldat qui porte l'artefact (null : posé).</summary>
        public Unit Carrier => carrier;
        public bool IsSafe => safe;

        public override bool IsTimed => false;
        public override bool ShouldLeave => safe || carrier != null;
        public override string Label => "PRENDRE L'ARTEFACT";
        public override string MarkerText => safe ? string.Empty : "ARTEFACT";

        public override Vector3 MarkerPosition => carrier != null
            ? carrier.transform.position + Vector3.up * 2.5f
            : (artifact != null ? artifact.position : transform.position) + Vector3.up * 0.8f;

        /// <summary>Réglage appliqué par les outils d'éditeur (construction du modèle).</summary>
        public void Configure(Transform artifactModel)
        {
            artifact = artifactModel;
        }

        public override string Describe()
        {
            if (safe)
            {
                return "Artefact en sûreté : rentrer par la porte.";
            }
            return carrier != null ? $"Rapporter l'artefact par la porte (porté par {carrier.DisplayName})." : "Prendre l'artefact.";
        }

        public override bool CanInteract(Unit unit)
        {
            return !safe && carrier == null && IsInReach(unit);
        }

        public override void Interact(Unit unit)
        {
            TakeBy(unit);
            Debug.Log(LogPrefix + $"{unit.DisplayName} prend l'artefact.", this);
            NotifyChanged();
        }

        protected override void OnUnitLeaving(Unit unit)
        {
            if (unit != carrier)
            {
                return;
            }
            ReleaseCarrier();
            safe = true;
            Debug.Log(LogPrefix + "L'artefact a passé la porte.", this);
            Mission.MarkObjectiveDone();
            NotifyChanged();
        }

        protected override void OnTimeOut()
        {
        }

        protected override void OnDestroy()
        {
            ReleaseCarrier();
            base.OnDestroy();
        }

        private void OnCarrierLost(Unit unit)
        {
            if (unit != carrier || (!unit.IsDowned && !unit.IsEliminated))
            {
                return;
            }
            ReleaseCarrier();
            DropAt(unit.GridPosition);
            Debug.Log(LogPrefix + $"L'artefact est tombé en {Cell}.", this);
            NotifyChanged();
        }

        private void TakeBy(Unit unit)
        {
            carrier = unit;
            unit.DownedChanged += OnCarrierLost;
            unit.Eliminated += OnCarrierLost;
            ShowModel(false);
        }

        /// <summary>L'artefact est au sol, sur cette case.</summary>
        private void DropAt(GridPosition cell)
        {
            Cell = cell;
            if (artifact != null)
            {
                artifact.position = GridManager.Grid.GridToWorld(Cell) + new Vector3(0.25f, 0.2f, 0.25f);
            }
            ShowModel(true);
        }

        private void ShowModel(bool visible)
        {
            if (artifact != null)
            {
                artifact.gameObject.SetActive(visible);
            }
        }

        internal override void Capture(ObjectiveSnapshot saved)
        {
            base.Capture(saved);
            saved.holder = carrier != null ? carrier.name : string.Empty;
            saved.safe = safe;
        }

        internal override void RestoreState(ObjectiveSnapshot saved, Func<string, Unit> findUnit)
        {
            safe = saved.safe;
            Unit holder = findUnit(saved.holder);
            if (safe)
            {
                ShowModel(false);
            }
            else if (holder != null)
            {
                Cell = saved.cell.ToPosition();
                TakeBy(holder);
            }
            else if (saved.cell.ToPosition() != Cell)
            {
                DropAt(saved.cell.ToPosition());
            }
            base.RestoreState(saved, findUnit);
        }

        private void ReleaseCarrier()
        {
            if (carrier != null)
            {
                carrier.DownedChanged -= OnCarrierLost;
                carrier.Eliminated -= OnCarrierLost;
            }
            carrier = null;
        }
    }
}
