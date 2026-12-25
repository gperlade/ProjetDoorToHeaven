using DoorToHeaven.Combat;
using System;
using DoorToHeaven.Campaign;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Mission de sabotage (étape 40d) : un générateur au naquadah. Un soldat voisin y pose une charge (1 point d'action) avant la fin
    /// du dernier tour, sinon l'ennemi l'évacue. La charge explose à la fin du tour suivant : l'escouade a un tour pour s'éloigner.
    /// Objectif atteint à l'explosion.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SabotageObjective : MissionObjective
    {
        /// <summary>Rayon de l'explosion, en cases, et dégâts à tous les personnages de la zone (soldats compris).</summary>
        public const int BlastRadius = 3;
        public const int BlastDamage = 6;

        private GrenadeThrower explosives;
        private Unit saboteur;
        private int chargeTurn;
        private bool destroyed;
        private bool removed;

        public bool IsChargePlaced => chargeTurn > 0;
        public bool IsDestroyed => destroyed;

        public override bool IsTimed => !IsChargePlaced && !removed;
        public override bool ShouldLeave => IsChargePlaced || removed;
        public override string Label => "POSER LA CHARGE";
        public override string MarkerText => destroyed || removed ? string.Empty : IsChargePlaced ? "CHARGE" : "GÉNÉRATEUR";
        public override Vector3 MarkerPosition => transform.position + Vector3.up * 2.4f;

        /// <summary>Système d'explosion de la scène (celui des grenades).</summary>
        public void SetExplosives(GrenadeThrower thrower)
        {
            explosives = thrower;
        }

        public override string Describe()
        {
            if (destroyed)
            {
                return "Générateur détruit : rentrer par la porte.";
            }
            if (removed)
            {
                return "Trop tard : le générateur a été évacué. Se replier par la porte.";
            }
            if (!IsChargePlaced)
            {
                return "Poser une charge sur le générateur.";
            }
            return Turns != null && Turns.TurnNumber > chargeTurn
                ? $"Explosion à la fin de ce tour ! S'éloigner de plus de {BlastRadius} cases."
                : $"Charge posée : explosion à la fin du prochain tour ({BlastRadius} cases autour).";
        }

        public override bool CanInteract(Unit unit)
        {
            return !IsChargePlaced && !removed && IsInReach(unit);
        }

        public override void Interact(Unit unit)
        {
            saboteur = unit;
            chargeTurn = Turns != null ? Turns.TurnNumber : 1;
            Debug.Log(LogPrefix + $"{unit.DisplayName} pose la charge sur le générateur.", this);
            NotifyChanged();
        }

        internal override void Capture(ObjectiveSnapshot saved)
        {
            base.Capture(saved);
            saved.holder = saboteur != null ? saboteur.name : string.Empty;
            saved.chargeTurn = chargeTurn;
            saved.destroyed = destroyed;
            saved.removed = removed;
        }

        internal override void RestoreState(ObjectiveSnapshot saved, Func<string, Unit> findUnit)
        {
            saboteur = findUnit(saved.holder);
            chargeTurn = saved.chargeTurn;
            destroyed = saved.destroyed;
            removed = saved.removed;
            if (destroyed || removed)
            {
                RemoveFromMap();
            }
            base.RestoreState(saved, findUnit);
        }

        protected override void OnPlayerTurnEnded(int turnNumber)
        {
            if (!IsChargePlaced || destroyed || turnNumber <= chargeTurn)
            {
                return;
            }
            destroyed = true;
            RemoveFromMap();
            Debug.Log(LogPrefix + "Le générateur explose : objectif atteint.", this);
            Mission.MarkObjectiveDone(); // avant les dégâts : l'objectif compte même si l'explosion touche les derniers soldats
            if (explosives != null)
            {
                explosives.Detonate(saboteur, Cell, BlastDamage, BlastRadius);
            }
        }

        protected override void OnTimeOut()
        {
            removed = true;
            RemoveFromMap();
            Debug.Log(LogPrefix + "Le générateur est évacué par les anneaux : objectif perdu.", this);
            Mission.MarkObjectiveFailed();
        }
    }
}
