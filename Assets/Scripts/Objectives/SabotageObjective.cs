using System;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Mission de sabotage (étape 40d) : un générateur au naquadah. Un soldat voisin y pose une charge (1 point d'action) avant la fin
    /// du dernier tour, sinon l'ennemi l'évacue. La charge explose à la fin du tour suivant : l'escouade a un tour pour s'éloigner.
    /// Objectif atteint à l'explosion. Les grenades et les fûts qui explosent à côté l'abîment aussi (étape 76) : deux grenades suffisent,
    /// et il saute aussitôt.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SabotageObjective : MissionObjective
    {
        /// <summary>Rayon de l'explosion, en cases, et dégâts à tous les personnages de la zone (soldats compris).</summary>
        public const int BlastRadius = 3;
        public const int BlastDamage = 6;
        /// <summary>Dégâts d'explosion que le générateur supporte avant de sauter (une grenade : 3).</summary>
        public const int MaxToughness = 6;

        private GrenadeThrower explosives;
        private Unit saboteur;
        private int chargeTurn;
        private bool destroyed;
        private bool removed;
        private int damageTaken;

        public bool IsChargePlaced => chargeTurn > 0;
        public bool IsDestroyed => destroyed;
        /// <summary>Solidité restante, et vrai tant qu'une explosion peut encore l'abîmer.</summary>
        public int Toughness => Mathf.Max(0, MaxToughness - damageTaken);
        public bool CanBeBlasted => !destroyed && !removed;

        public override bool IsTimed => !IsChargePlaced && !removed && !destroyed;
        public override bool ShouldLeave => IsChargePlaced || removed || destroyed;
        public override string Label => "POSER LA CHARGE";
        public override string MarkerText => destroyed || removed ? string.Empty : IsChargePlaced ? "CHARGE" : "GÉNÉRATEUR";
        public override Vector3 MarkerPosition => transform.position + Vector3.up * 2.4f;

        /// <summary>Système d'explosion de la scène (celui des grenades).</summary>
        public void SetExplosives(GrenadeThrower thrower)
        {
            if (explosives != null)
            {
                explosives.Exploded -= OnExploded;
            }
            explosives = thrower;
            if (explosives != null)
            {
                explosives.Exploded += OnExploded;
            }
        }

        protected override void OnDestroy()
        {
            SetExplosives(null);
            base.OnDestroy();
        }

        /// <summary>Vrai si une explosion à cet endroit touche le générateur.</summary>
        public bool IsInBlast(GridPosition center, int radius)
        {
            return CanBeBlasted && GrenadeRules.IsInBlast(center, radius, Cell);
        }

        private void OnExploded(GrenadeExplosion explosion)
        {
            // Un planeur (explosion sans auteur) ne détruit pas le matériel de son camp.
            if (explosion.Thrower == null || explosion.IsStun || explosion.Damage <= 0 || !IsInBlast(explosion.Center, explosion.Radius))
            {
                return;
            }
            damageTaken += explosion.Damage;
            Debug.Log(LogPrefix + $"Générateur touché par une explosion : solidité {Toughness} / {MaxToughness}.", this);
            if (Toughness == 0)
            {
                saboteur = explosion.Thrower;
                BlowUp();
            }
            NotifyChanged();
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
                return Toughness < MaxToughness
                    ? $"Générateur abîmé (solidité {Toughness} / {MaxToughness}) : une charge, ou une autre grenade."
                    : "Poser une charge sur le générateur, ou le détruire avec deux grenades.";
            }
            return Turns != null && Turns.TurnNumber > chargeTurn
                ? $"Explosion à la fin de ce tour ! S'éloigner de plus de {BlastRadius} cases."
                : $"Charge posée : explosion à la fin du prochain tour ({BlastRadius} cases autour).";
        }

        public override bool CanInteract(Unit unit)
        {
            return !IsChargePlaced && CanBeBlasted && IsInReach(unit);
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
            saved.blastDamage = damageTaken;
        }

        internal override void RestoreState(ObjectiveSnapshot saved, Func<string, Unit> findUnit)
        {
            saboteur = findUnit(saved.holder);
            chargeTurn = saved.chargeTurn;
            destroyed = saved.destroyed;
            removed = saved.removed;
            damageTaken = saved.blastDamage;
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
            BlowUp();
        }

        private void BlowUp()
        {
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
