using System;
using DoorToHeaven.Core;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Soldat à terre (étape 33, validé le 2026-12-23), placé sur chaque soldat (pas sur les gardes) :
    /// à 0 point de vie, il ne meurt pas tout de suite. Il reste couché sur sa case, ne peut plus agir et est ignoré des gardes.
    /// Il a 3 tours du joueur pour être secouru (Soins, ou STABILISER par un soldat voisin) : il se relève alors
    /// et reprend le combat au tour suivant. Sinon il meurt ; il meurt aussi si la mission est perdue.
    /// Si la zone est sécurisée pendant qu'il est à terre, il survit (il revient gravement blessé) ; si l'escouade rentre par la
    /// porte (étape 40d), il ne survit que s'il est tombé dans la zone d'arrivée.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Unit), typeof(Health))]
    public sealed class UnitDowned : MonoBehaviour
    {
        private const string LogPrefix = "[UnitDowned] ";

        [Tooltip("Tours du joueur pour secourir le soldat à terre (validé : 3).")]
        [SerializeField, Min(1)] private int bleedOutTurns = BleedOutTimer.DefaultTurns;
        [Tooltip("Gestionnaire des tours. Si vide, celui de la scène est recherché.")]
        [SerializeField] private TurnManager turnManager;
        [Tooltip("Gestion de la mission (victoire ou défaite). Si vide, celle de la scène est recherchée.")]
        [SerializeField] private MissionController mission;

        private readonly BleedOutTimer timer = new BleedOutTimer();
        private Unit unit;
        private Health health;
        private EliminationHandler elimination;

        /// <summary>Prévient que l'état a changé (chute, tour perdu, sauvetage, mort).</summary>
        public event Action<UnitDowned> Changed;

        /// <summary>Vrai si le soldat est à terre, posé au sol, et peut encore être secouru.</summary>
        public bool CanBeRescued => IsBleeding && unit.Carrier == null;

        /// <summary>Vrai si son compte à rebours tourne, au sol ou porté par un camarade (étape 45).</summary>
        public bool IsBleeding => unit != null && unit.IsDowned && timer.IsBleeding;

        /// <summary>Tours du joueur restants pour le secourir (0 hors compte à rebours).</summary>
        public int TurnsLeft => timer.TurnsLeft;

        /// <summary>Vrai si le soldat est tombé à terre pendant la mission (même s'il a été secouru ensuite).</summary>
        public bool WasDowned { get; private set; }

        /// <summary>Vrai s'il a relevé un camarade à terre pendant la mission (étape 144 : Étoile d'argent).</summary>
        public bool HasSavedComrade { get; private set; }

        /// <summary>
        /// Vrai s'il vivait encore, à terre, quand la mission s'est terminée sans lui : dans une campagne, l'ennemi peut l'emmener (étape 63).
        /// </summary>
        public bool WasLeftBehind { get; private set; }

        /// <remarks>Les compétences de l'arbre (étape 37) en ajoutent.</remarks>
        public int BleedOutTurns => Mathf.Max(1, bleedOutTurns + Skills.UnitPerks.Get(this, Skills.PerkType.BleedOut));

        private void Awake()
        {
            unit = GetComponent<Unit>();
            health = GetComponent<Health>();
            elimination = GetComponent<EliminationHandler>();
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }
            if (mission == null)
            {
                mission = FindAnyObjectByType<MissionController>();
            }
        }

        private void OnEnable()
        {
            health.Died += OnDied;
            unit.CarryChanged += OnCarryChanged;
            if (turnManager != null)
            {
                turnManager.PhaseChanged += OnPhaseChanged;
            }
        }

        private void OnDisable()
        {
            health.Died -= OnDied;
            unit.CarryChanged -= OnCarryChanged;
            if (turnManager != null)
            {
                turnManager.PhaseChanged -= OnPhaseChanged;
            }
        }

        /// <summary>
        /// Reprise d'une mission sauvegardée (étape 55), sans chute ni message. turnsLeft : tours restants s'il est à terre et saigne.
        /// </summary>
        internal void RestoreState(bool wasDowned, bool isDowned, int turnsLeft, bool hasSavedComrade)
        {
            WasDowned = wasDowned;
            HasSavedComrade = hasSavedComrade;
            if (!isDowned)
            {
                return;
            }
            if (turnsLeft > 0)
            {
                timer.Start(turnsLeft);
            }
            unit.SetDowned(true);
            elimination?.LieDownAtOnce();
            Changed?.Invoke(this);
        }

        /// <summary>
        /// Secourt le soldat à terre : il se relève avec ce nombre de points de vie (STABILISER : 1 ; Soins : les points de la compétence)
        /// et n'agit qu'au tour suivant. Retourne false s'il ne peut pas être secouru.
        /// </summary>
        public bool Rescue(int healthPoints, Unit rescuer)
        {
            if (!CanBeRescued || health.Revive(healthPoints) <= 0)
            {
                return false;
            }
            timer.Stop();
            unit.SetDowned(false);
            if (rescuer != null && rescuer != unit && rescuer.TryGetComponent(out UnitDowned savior))
            {
                savior.HasSavedComrade = true;
            }
            if (TryGetComponent(out UnitActionPoints points))
            {
                points.SpendAll(); // il reprend le combat au tour suivant
            }
            elimination?.GetUp();
            Debug.Log(LogPrefix + $"{(rescuer != null ? rescuer.DisplayName : "?")} secourt {unit.DisplayName} : il se relève avec {health.Current} PV.", this);
            Changed?.Invoke(this);
            return true;
        }

        private void OnDied(Health deadHealth)
        {
            WasDowned = true;
            if (IsLostWithMission())
            {
                WasLeftBehind = true; // le dernier soldat debout vient de tomber : la mission est perdue, il vit encore
                Die();
                return;
            }
            if (Campaign.CampaignOptionRules.Has(Maps.MissionConditions.Options, Campaign.CampaignOption.NoRescue)) // étape 113
            {
                unit.SetDowned(true);
                var beam = FindAnyObjectByType<EmergencyBeam>(); // le rayon des Asgard reste sa dernière chance
                if (beam == null || !beam.TryUse(unit))
                {
                    Die();
                }
                return;
            }
            timer.Start(BleedOutTurns);
            unit.SetDowned(true);
            elimination?.LieDown();
            Debug.Log(LogPrefix + $"{unit.DisplayName} est à terre : {BleedOutTurns} tour(s) pour le secourir.", this);
            Changed?.Invoke(this);
        }

        /// <summary>Pris sur les épaules, posé, ou ramené par la porte : là, il est sauvé.</summary>
        private void OnCarryChanged(Unit changed)
        {
            if (unit.IsEvacuated)
            {
                timer.Stop();
            }
            Changed?.Invoke(this);
        }

        private void OnPhaseChanged(TurnPhase phase)
        {
            if (phase == TurnPhase.Enemy)
            {
                // Fin du tour du joueur : un tour de moins.
                if (timer.Tick())
                {
                    var beam = FindAnyObjectByType<EmergencyBeam>(); // étape 83
                    if (beam != null && beam.TryUse(unit))
                    {
                        timer.Stop();
                        Changed?.Invoke(this);
                        return;
                    }
                    Debug.Log(LogPrefix + $"{unit.DisplayName} n'a pas été secouru à temps.", this);
                    Die();
                }
                else if (timer.IsBleeding)
                {
                    Changed?.Invoke(this);
                }
            }
            else if (phase == TurnPhase.MissionOver && unit.IsDowned)
            {
                if (IsLostWithMission())
                {
                    WasLeftBehind = true;
                    Die(); // mission perdue, ou escouade rentrée sans lui : personne ne vient le chercher
                }
                else
                {
                    timer.Stop(); // zone sécurisée, ou tombé devant la porte : il est ramené à la base
                    Changed?.Invoke(this);
                }
            }
        }

        private bool IsLostWithMission()
        {
            return mission != null && mission.Outcome != MissionOutcome.InProgress && !mission.IsDownedSoldierSaved(unit);
        }

        /// <summary>Emporté par le vortex de la porte (étape 142) : personne à secourir.</summary>
        internal void DieAtOnce() => Die();

        private void Die()
        {
            timer.Stop();
            if (elimination != null)
            {
                elimination.Eliminate();
            }
            else
            {
                unit.MarkEliminated();
            }
            Changed?.Invoke(this);
        }
    }
}
