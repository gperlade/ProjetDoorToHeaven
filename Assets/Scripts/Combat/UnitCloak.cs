using System;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Camouflage d'un Ashrak (étape 89), ajouté à l'ennemi par son type (EnemyTypeData.IsCloaked).
    /// - Actif, il rend invisible : personne ne le voit ni ne peut le viser, sauf si un soldat est à RevealRadius cases ou moins et en
    ///   ligne de vue (l'air se trouble). SquadVision fait ce calcul.
    /// - Il tombe quand l'Ashrak frappe : il reste visible pendant tout le tour du joueur suivant.
    /// - Il se rallume au début de son tour, sauf s'il a été blessé entre-temps : l'appareil est alors déréglé pour ce tour-là.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnitCloak : MonoBehaviour
    {
        /// <summary>Distance, en cases, à laquelle un soldat devine un personnage camouflé.</summary>
        public const int RevealRadius = 4;

        private readonly CloakState state = new CloakState();
        private Unit unit;
        private Health health;
        private UnitEnergyShield shield;

        /// <summary>Le camouflage vient de s'allumer ou de tomber.</summary>
        public event Action<UnitCloak> Changed;

        public Unit Unit => unit != null ? unit : unit = GetComponent<Unit>();

        /// <summary>Vrai tant que l'appareil fonctionne (le personnage peut quand même être deviné de près).</summary>
        public bool IsUp => state.IsUp;

        /// <summary>Vrai s'il a été touché : il ne pourra pas disparaître à son prochain tour.</summary>
        public bool IsJammed => state.IsJammed;

        /// <summary>Soldat que l'Ashrak est venu tuer (null : le plus proche).</summary>
        public Unit Prey { get; private set; }

        public void SetPrey(Unit target)
        {
            Prey = target;
        }

        /// <summary>Vrai si ce personnage a un camouflage en marche.</summary>
        public static bool IsCloaked(Component target)
        {
            return target != null && target.TryGetComponent(out UnitCloak cloak) && cloak.IsUp;
        }

        /// <summary>Vrai s'il est camouflé et que personne ne le devine : impossible à viser.</summary>
        public static bool IsHidden(Component target)
        {
            return IsCloaked(target) && !UnitVisibility.IsVisibleToPlayer(target);
        }

        /// <summary>Début de son tour : il disparaît, sauf si l'appareil est déréglé (il se répare pour la fois suivante).</summary>
        public void BeginTurn() => Apply(state.BeginTurn());

        /// <summary>Il attaque : tout le monde le voit.</summary>
        public void Drop() => Apply(state.Drop());

        private void Jam() => Apply(state.Jam());

        /// <summary>Reprise d'une mission sauvegardée.</summary>
        internal void RestoreState(bool isUp, bool isJammed)
        {
            state.Restore(isUp, isJammed);
            Changed?.Invoke(this);
        }

        private void Apply(bool changed)
        {
            if (changed)
            {
                Changed?.Invoke(this);
            }
        }

        private void OnEnable()
        {
            health = GetComponent<Health>();
            shield = GetComponent<UnitEnergyShield>();
            if (health != null)
            {
                health.Damaged += OnDamaged;
            }
            if (shield != null)
            {
                shield.Absorbed += OnAbsorbed;
            }
        }

        private void OnDisable()
        {
            if (health != null)
            {
                health.Damaged -= OnDamaged;
            }
            if (shield != null)
            {
                shield.Absorbed -= OnAbsorbed;
            }
        }

        private void OnDamaged(Health target, int amount) => Jam();

        private void OnAbsorbed(UnitEnergyShield target, int amount) => Jam();
    }

    /// <summary>État d'un camouflage (étape 89), logique pure testée. Chaque méthode retourne vrai s'il vient de s'allumer ou de tomber.</summary>
    public sealed class CloakState
    {
        public bool IsUp { get; private set; } = true;
        public bool IsJammed { get; private set; }

        /// <summary>Début du tour de son camp.</summary>
        public bool BeginTurn()
        {
            bool canCloak = !IsJammed;
            IsJammed = false;
            return Set(canCloak);
        }

        public bool Drop() => Set(false);

        /// <summary>Touché : il tombe, et ne se rallumera pas au prochain tour.</summary>
        public bool Jam()
        {
            IsJammed = true;
            return Set(false);
        }

        public void Restore(bool isUp, bool isJammed)
        {
            IsUp = isUp;
            IsJammed = isJammed;
        }

        private bool Set(bool isUp)
        {
            bool changed = IsUp != isUp;
            IsUp = isUp;
            return changed;
        }
    }
}
