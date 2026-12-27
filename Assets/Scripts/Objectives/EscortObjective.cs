using System;
using DoorToHeaven.AI;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Mission d'escorte (étape 154) : un émissaire arrive avec l'escouade ; le joueur le dirige comme un soldat. Il doit monter sur une plateforme
    /// d'anneaux, de l'autre côté de la carte, avant qu'elle ne s'éteigne (porté par un camarade s'il est à terre). Une fois l'émissaire parti,
    /// l'escouade peut prendre les anneaux elle aussi, ou rentrer par la porte. Objectif perdu s'il meurt, ou s'il repart par la porte.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EscortObjective : MissionObjective, IMissionInteraction
    {
        private static readonly Color PadColor = new Color(0.4f, 0.8f, 1f);

        private Unit envoy;
        private bool safe;
        private bool closed;
        private bool turnedBack;
        private TransportRingsView view;

        /// <summary>L'émissaire.</summary>
        public Unit Envoy => envoy;
        public EnvoyKind Kind { get; private set; }
        public bool IsSafe => safe;
        public bool IsLost => closed || turnedBack || (envoy != null && envoy.IsEliminated);

        public override bool IsTimed => !safe && !IsLost;
        public override bool ShouldLeave => safe || IsLost;
        public override string Label => "PRENDRE LES ANNEAUX";
        public override string MarkerText => IsLost ? string.Empty : "ANNEAUX";
        public override Vector3 MarkerPosition => transform.position + Vector3.up * 1.6f;
        /// <summary>Le M.A.L.P. passe par les anneaux comme par la porte.</summary>
        public bool AllowsVehicle => safe;

        /// <summary>Le personnage escorté (MissionMapBuilder, avant Initialize).</summary>
        public void SetEnvoy(Unit unit, EnvoyKind kind)
        {
            envoy = unit;
            Kind = kind;
            if (unit != null)
            {
                unit.SetGuest();
                unit.Eliminated += OnEnvoyEliminated;
            }
        }

        // La plateforme lumineuse copie le modèle des anneaux de l'ennemi, présent dans la scène.
        private void Start()
        {
            var model = FindAnyObjectByType<TransportRingsView>();
            if (model != null)
            {
                view = model.CreateTwin("EscortRings");
                view.transform.SetParent(transform, false);
                view.ShowPad(transform.position);
                view.SetPadColor(PadColor);
                HideIfClosed();
            }
        }

        public override string Describe()
        {
            string name = EscortRules.WithArticle(Kind, envoy != null ? envoy.DisplayName : string.Empty);
            string start = char.ToUpperInvariant(name[0]) + name.Substring(1);
            if (safe)
            {
                return $"{start} est en sûreté. Rentrer par les anneaux, ou par la porte.";
            }
            if (closed)
            {
                return $"Trop tard : les anneaux sont éteints. Ramener {name} par la porte.";
            }
            if (turnedBack)
            {
                return $"{start} est reparti par la porte : l'escorte est annulée.";
            }
            return IsLost ? $"{start} est mort. Se replier par la porte." : $"Conduire {name} jusqu'aux anneaux de transport, de l'autre côté de la zone.";
        }

        public bool IsOnPad(Unit unit) => unit != null && unit.IsPlacedOnGrid && RingPadRules.IsOnPad(unit.GridPosition, Cell);

        public override bool CanInteract(Unit unit)
        {
            return !IsLost && IsOnPad(unit) && (safe || unit == envoy || (unit.IsCarrying && unit.Carried == envoy));
        }

        public override void Interact(Unit unit)
        {
            if (!safe)
            {
                safe = true;
                Debug.Log(LogPrefix + $"{envoy.DisplayName} est parti par les anneaux.", this);
                Mission.MarkObjectiveDone(); // avant son départ : si son porteur est le dernier debout, la mission finit sur un succès
            }
            if (view != null)
            {
                view.PlayTransport();
            }
            TransportRings.NotifyActivated(transform.position);
            Extraction.LeaveByRings(unit);
            NotifyChanged();
        }

        protected override void OnUnitLeaving(Unit unit)
        {
            if (unit != null && unit == envoy && !safe && !IsLost)
            {
                turnedBack = true;
                Fail("L'émissaire repart par la porte : escorte annulée.");
            }
        }

        protected override void OnTimeOut()
        {
            closed = true;
            HideIfClosed();
            Fail("Les anneaux s'éteignent : l'émissaire ne partira plus.");
        }

        private void OnEnvoyEliminated(Unit unit)
        {
            if (!safe)
            {
                Fail("L'émissaire est mort.");
            }
        }

        private void Fail(string message)
        {
            Debug.Log(LogPrefix + message, this);
            Mission.MarkObjectiveFailed();
            NotifyChanged();
        }

        private void HideIfClosed()
        {
            if (closed && view != null)
            {
                view.Hide();
            }
        }

        protected override void OnDestroy()
        {
            if (envoy != null)
            {
                envoy.Eliminated -= OnEnvoyEliminated;
            }
            base.OnDestroy();
        }

        internal override void Capture(ObjectiveSnapshot saved)
        {
            base.Capture(saved);
            saved.safe = safe;
            saved.transferred = closed;
            saved.removed = turnedBack;
        }

        internal override void RestoreState(ObjectiveSnapshot saved, Func<string, Unit> findUnit)
        {
            safe = saved.safe;
            closed = saved.transferred;
            turnedBack = saved.removed;
            HideIfClosed();
            base.RestoreState(saved, findUnit);
        }
    }
}
