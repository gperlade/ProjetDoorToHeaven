using DoorToHeaven.Units;
using DoorToHeaven.Campaign;
using System;
using DoorToHeaven.Combat;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Mission de sauvetage (étape 40d) : un prisonnier dans sa cage. Un soldat voisin le libère (1 point d'action) avant la fin du
    /// dernier tour, sinon l'ennemi le transfère par les anneaux. Une fois libre, le joueur le dirige comme un soldat ;
    /// objectif atteint quand il passe la porte, perdu s'il meurt.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CaptiveObjective : MissionObjective
    {
        private Unit captive;
        private bool freed;
        private bool safe;
        private bool transferred;

        /// <summary>Le prisonnier.</summary>
        public Unit Captive => captive;
        /// <summary>Identité du prisonnier : il rejoint la base si la mission réussit.</summary>
        public CaptiveIdentity Identity { get; private set; }
        public bool IsFreed => freed;
        public bool IsSafe => safe;
        public bool IsLost => transferred || (captive != null && captive.IsEliminated);
        /// <summary>Mort sur la carte (ni emmené par les anneaux, ni laissé à terre derrière l'escouade).</summary>
        public bool IsKilled => !transferred && captive != null && captive.IsEliminated
            && !(captive.TryGetComponent(out UnitDowned downed) && downed.WasLeftBehind);

        public override bool IsTimed => !freed && !transferred;
        public override bool ShouldLeave => freed || IsLost;
        public override string Label => "LIBÉRER LE PRISONNIER";
        public override string MarkerText => freed || IsLost ? string.Empty
            : Identity != null && Identity.SoldierId > 0 ? Identity.Name.ToUpperInvariant() : "PRISONNIER";
        public override Vector3 MarkerPosition => transform.position + Vector3.up * 2.6f;

        /// <summary>Le personnage du prisonnier et son identité (MissionMapBuilder, avant Initialize).</summary>
        public void SetCaptive(Unit unit, CaptiveIdentity identity)
        {
            captive = unit;
            Identity = identity;
            if (unit != null)
            {
                unit.SetCaptive(true);
                unit.Eliminated += OnCaptiveEliminated;
            }
        }

        public override string Describe()
        {
            if (transferred)
            {
                return $"Trop tard : {CaptiveName} a été transféré. Se replier par la porte.";
            }
            if (IsLost)
            {
                return $"{Capitalize(CaptiveName)} est mort. Se replier par la porte.";
            }
            if (safe)
            {
                return "Prisonnier en sûreté : rentrer par la porte.";
            }
            return freed ? $"Ramener {captive.DisplayName} par la porte." : $"Libérer {CaptiveName} avant son transfert.";
        }

        /// <summary>« le prisonnier », ou le nom d'un de nos soldats (étape 63).</summary>
        private string CaptiveName => Identity != null && Identity.SoldierId > 0 ? Identity.Name : "le prisonnier";

        private static string Capitalize(string text) => char.ToUpperInvariant(text[0]) + text.Substring(1);

        public override bool CanInteract(Unit unit)
        {
            return captive != null && captive.IsCaptive && !transferred && IsInReach(unit);
        }

        public override void Interact(Unit unit)
        {
            freed = true;
            HideCage();
            Debug.Log(LogPrefix + $"{unit.DisplayName} libère {captive.DisplayName}.", this);
            captive.SetCaptive(false);
            NotifyChanged();
        }

        protected override void OnUnitLeaving(Unit unit)
        {
            if (unit == null || unit != captive)
            {
                return;
            }
            safe = true;
            Debug.Log(LogPrefix + $"{captive.DisplayName} a passé la porte.", this);
            Mission.MarkObjectiveDone();
            NotifyChanged();
        }

        protected override void OnTimeOut()
        {
            transferred = true;
            HideCage();
            Debug.Log(LogPrefix + "Le prisonnier est transféré par les anneaux : objectif perdu.", this);
            if (captive != null)
            {
                captive.RemoveCaptive();
            }
            Mission.MarkObjectiveFailed();
        }

        protected override void OnDestroy()
        {
            if (captive != null)
            {
                captive.Eliminated -= OnCaptiveEliminated;
            }
            base.OnDestroy();
        }

        private void OnCaptiveEliminated(Unit unit)
        {
            if (!safe)
            {
                Mission.MarkObjectiveFailed();
                NotifyChanged();
            }
        }

        internal override void Capture(ObjectiveSnapshot saved)
        {
            base.Capture(saved);
            saved.freed = freed;
            saved.safe = safe;
            saved.transferred = transferred;
        }

        internal override void RestoreState(ObjectiveSnapshot saved, Func<string, Unit> findUnit)
        {
            freed = saved.freed;
            safe = saved.safe;
            transferred = saved.transferred;
            if (freed || transferred)
            {
                HideCage();
            }
            if (captive != null && freed)
            {
                captive.SetCaptive(false);
            }
            else if (captive != null && transferred)
            {
                captive.RemoveCaptive();
            }
            base.RestoreState(saved, findUnit);
        }

        private void HideCage()
        {
            foreach (Renderer part in GetComponentsInChildren<Renderer>())
            {
                part.enabled = false;
            }
        }
    }

    /// <summary>Identité d'un prisonnier : ce qu'il faut pour en faire un soldat de la base.</summary>
    public sealed class CaptiveIdentity
    {
        /// <summary>Soldat de la base capturé plus tôt (étape 63) ; 0 : un inconnu.</summary>
        public int SoldierId;
        public string Name = string.Empty;
        public string ClassId = string.Empty;
        public string Nationality = string.Empty;
        public string FormerGod = string.Empty;
    }
}
