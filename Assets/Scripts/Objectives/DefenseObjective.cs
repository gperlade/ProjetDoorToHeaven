using System;
using DoorToHeaven.Campaign;
using DoorToHeaven.Units;
using DoorToHeaven.Combat;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Mission de défense (étape 49) : le générateur du bouclier d'un village allié. Les ennemis au contact le frappent
    /// (EnemyTurnController, comportement « assaut ») ; un soldat voisin peut le réparer (1 point d'action, 3 fois par mission).
    /// Il tient jusqu'au tour prévu : le bouclier se lève, la mission est gagnée. Détruit : il explose, il ne reste qu'à se replier.
    /// Étape 56 : c'est aussi le générateur de la base attaquée. Pas de bouclier alors : il faut battre toutes les vagues, et le
    /// générateur détruit devra être réparé, mais la mission continue.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DefenseObjective : MissionObjective
    {
        private GrenadeThrower explosives;

        /// <summary>Prévient que le générateur vient d'être frappé (attaquant, dégâts).</summary>
        public event Action<Unit, int> Damaged;

        public int MaxHealth { get; private set; } = 1;
        public int Health { get; private set; } = 1;
        public int RepairsLeft { get; private set; }
        /// <summary>Vrai pour le générateur de la base (étape 56), faux pour celui d'un village.</summary>
        public bool IsBase { get; private set; }
        /// <summary>Tour à la fin duquel le bouclier se lève (sans objet pour la base).</summary>
        public int ShieldTurn { get; private set; } = 1;
        public bool IsDestroyed { get; private set; }
        public bool IsShieldUp { get; private set; }

        /// <summary>Vrai une fois le générateur détruit ou le bouclier levé : les ennemis ne s'en occupent plus.</summary>
        public bool IsOver => IsDestroyed || IsShieldUp;

        /// <summary>Tours à tenir, celui en cours compris.</summary>
        public int TurnsToHold => IsOver ? 0 : Mathf.Max(1, ShieldTurn - (Turns != null ? Turns.TurnNumber : 1) + 1);

        public override bool IsTimed => false; // la limite de tours est ici une bonne nouvelle : elle a son propre texte
        public override bool ShouldLeave => IsDestroyed && !IsBase; // on n'abandonne pas la base
        public override string Label => $"RÉPARER (+{DefenseRules.RepairAmount})";
        public override string MarkerText => IsOver ? string.Empty : $"GÉNÉRATEUR {Health}/{MaxHealth}";
        public override Vector3 MarkerPosition => transform.position + Vector3.up * 2.4f;

        /// <summary>Réglages de la défense de la base (étape 56), avant Initialize.</summary>
        public void SetupBase(int maxHealth, GrenadeThrower thrower)
        {
            Setup(maxHealth, 1, thrower);
            IsBase = true;
        }

        /// <summary>Réglages de la mission, avant Initialize : points du générateur, tour du bouclier, système d'explosion de la scène.</summary>
        public void Setup(int maxHealth, int shieldTurn, GrenadeThrower thrower)
        {
            MaxHealth = Mathf.Max(1, maxHealth);
            Health = MaxHealth;
            ShieldTurn = Mathf.Max(1, shieldTurn);
            RepairsLeft = DefenseRules.MaxRepairs;
            explosives = thrower;
        }

        public override string Describe()
        {
            if (IsBase)
            {
                return IsDestroyed ? "Générateur détruit : repousser les derniers assaillants."
                    : $"Repousser l'attaque et protéger le générateur ({Health} / {MaxHealth}).";
            }
            if (IsDestroyed)
            {
                return "Générateur détruit : se replier par la porte.";
            }
            if (IsShieldUp)
            {
                return "Le bouclier est levé.";
            }
            return $"Protéger le générateur ({Health} / {MaxHealth}).\n<b>{DefenseRules.FormatShield(TurnsToHold)}</b>";
        }

        public override bool CanInteract(Unit unit)
        {
            return !IsOver && RepairsLeft > 0 && Health < MaxHealth && IsInReach(unit);
        }

        /// <summary>Réparation par un soldat voisin.</summary>
        public override void Interact(Unit unit)
        {
            RepairsLeft--;
            Health = Mathf.Min(MaxHealth, Health + DefenseRules.RepairAmount);
            Debug.Log(LogPrefix + $"{unit.DisplayName} répare le générateur ({Health}/{MaxHealth}).", this);
            NotifyChanged();
        }

        /// <summary>Un ennemi au contact frappe le générateur. Détruit, il explose : l'objectif est perdu.</summary>
        public void TakeDamage(int amount, Unit attacker)
        {
            if (IsOver || amount <= 0)
            {
                return;
            }
            Health = Mathf.Max(0, Health - amount);
            Debug.Log(LogPrefix + $"{(attacker != null ? attacker.DisplayName : "?")} frappe le générateur : {amount} dégât(s) ({Health}/{MaxHealth}).", this);
            Damaged?.Invoke(attacker, amount);
            if (Health == 0)
            {
                IsDestroyed = true;
                RemoveFromMap();
                Debug.Log(LogPrefix + (IsBase ? "Le générateur de la base explose." : "Le générateur explose : objectif perdu."), this);
                Mission.MarkObjectiveFailed();
                if (explosives != null)
                {
                    explosives.Detonate(attacker, Cell, DefenseRules.BlastDamage, DefenseRules.BlastRadius);
                }
            }
            NotifyChanged();
        }

        internal override void Capture(ObjectiveSnapshot saved)
        {
            base.Capture(saved);
            saved.health = Health;
            saved.repairsLeft = RepairsLeft;
            saved.destroyed = IsDestroyed;
            saved.shieldUp = IsShieldUp;
        }

        internal override void RestoreState(ObjectiveSnapshot saved, Func<string, Unit> findUnit)
        {
            Health = Mathf.Clamp(saved.health, 0, MaxHealth);
            RepairsLeft = saved.repairsLeft;
            IsDestroyed = saved.destroyed;
            IsShieldUp = saved.shieldUp;
            if (IsDestroyed)
            {
                RemoveFromMap();
            }
            base.RestoreState(saved, findUnit);
        }

        protected override void OnPlayerTurnEnded(int turnNumber)
        {
            if (IsBase || IsOver || turnNumber < ShieldTurn)
            {
                return;
            }
            IsShieldUp = true;
            Debug.Log(LogPrefix + "Le bouclier du village se lève : objectif atteint.", this);
            Mission.MarkObjectiveDone();
        }

        protected override void OnTimeOut()
        {
            // Jamais appelé : IsTimed est faux.
        }
    }
}
