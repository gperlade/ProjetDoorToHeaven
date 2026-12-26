using System;
using System.Collections;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Mission de capture (étape 81, comme les cibles prioritaires de XCOM) : le chef qui garde le site part par les anneaux de transport
    /// à la fin du dernier tour. Il faut le capturer avant (assommé, ou à bout de forces : CaptureInteraction), ou à défaut l'éliminer.
    /// L'état se lit sur le personnage lui-même (capturé, éliminé) ; seul son départ est gardé ici.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LeaderObjective : MissionObjective
    {
        private Unit target;
        private bool escaped;
        private Vector3 lastSeen;

        /// <summary>Le chef à capturer.</summary>
        public Unit Target => target;
        public bool IsCaptured => target != null && target.IsDetained;
        public bool HasEscaped => escaped;
        public bool IsKilled => target != null && target.IsEliminated && !IsCaptured && !escaped;
        private bool IsOver => escaped || target == null || target.IsEliminated;

        public override bool IsTimed => !IsOver;
        public override bool ShouldLeave => IsOver;
        public override string Label => string.Empty; // la capture est proposée par CaptureInteraction
        public override string MarkerText => IsOver ? string.Empty : UnitVisibility.IsVisibleToPlayer(target) ? "CIBLE" : "CIBLE ?";

        /// <summary>Au-dessus de lui s'il est en vue, sinon là où il a été vu (ou annoncé) en dernier.</summary>
        public override Vector3 MarkerPosition => lastSeen + Vector3.up * 2.7f;

        /// <summary>Le chef de la carte, avant le démarrage de la mission (MissionMapBuilder).</summary>
        public void SetTarget(Unit leader)
        {
            target = leader;
            target.MarkPrimaryTarget();
            target.Eliminated += OnTargetGone;
            lastSeen = target.transform.position;
        }

        protected override void OnDestroy()
        {
            if (target != null)
            {
                target.Eliminated -= OnTargetGone;
            }
            base.OnDestroy();
        }

        public override string Describe()
        {
            string targetName = target != null ? target.DisplayName : "la cible";
            if (IsCaptured)
            {
                return $"{targetName} est capturé : rentrer avec le soldat qui l'a pris, ou sécuriser la zone.";
            }
            if (escaped)
            {
                return "Trop tard : la cible est partie par les anneaux. Se replier par la porte.";
            }
            return IsKilled ? $"{targetName} est éliminé : rentrer par la porte."
                : $"Capturer {targetName} : assommé, ou à {CaptureInteraction.SurrenderHealth} PV au plus. À défaut, l'éliminer.";
        }

        public override bool CanInteract(Unit unit) => false;

        public override void Interact(Unit unit)
        {
        }

        private void LateUpdate()
        {
            if (IsOver || !target.IsPlacedOnGrid || !UnitVisibility.IsVisibleToPlayer(target))
            {
                return;
            }
            lastSeen = target.transform.position;
            Cell = target.GridPosition;
        }

        /// <summary>Capturé ou éliminé (son départ passe aussi par là, mais escaped est alors déjà vrai).</summary>
        private void OnTargetGone(Unit unit)
        {
            if (escaped || Mission == null)
            {
                return;
            }
            Debug.Log(LogPrefix + $"{unit.DisplayName} est {(unit.IsDetained ? "capturé" : "éliminé")} : objectif atteint.", this);
            Mission.MarkObjectiveDone();
            NotifyChanged();
        }

        protected override void OnTimeOut()
        {
            escaped = true;
            Debug.Log(LogPrefix + $"{target.DisplayName} part par les anneaux de transport : objectif perdu.", this);
            target.MarkEliminated(); // hors du combat tout de suite ; il disparaît dans l'éclair des anneaux
            StartCoroutine(LeaveByRings());
            Mission.MarkObjectiveFailed();
        }

        private IEnumerator LeaveByRings()
        {
            TransportRingsView model = FindAnyObjectByType<TransportRingsView>(FindObjectsInactive.Include);
            TransportRingsView rings = model != null && UnitVisibility.IsVisibleToPlayer(target) ? Instantiate(model) : null; // celui des renforts peut servir en même temps
            if (rings != null)
            {
                rings.gameObject.SetActive(true);
                yield return rings.PlayArrival(target.transform.position);
                Destroy(rings.gameObject, 3f);
            }
            target.gameObject.SetActive(false);
        }

        internal override void Capture(ObjectiveSnapshot saved)
        {
            base.Capture(saved);
            saved.removed = escaped;
        }

        internal override void RestoreState(ObjectiveSnapshot saved, Func<string, Unit> findUnit)
        {
            escaped = saved.removed;
            Cell = saved.cell.ToPosition();
            if (GridManager != null && GridManager.Grid != null)
            {
                lastSeen = GridManager.Grid.GridToWorld(Cell);
            }
            base.RestoreState(saved, findUnit);
        }
    }
}
