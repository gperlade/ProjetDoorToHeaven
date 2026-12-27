using System;
using System.Collections.Generic;
using DoorToHeaven.Core;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Fin de mission, placé sur l'objet "Mission". Surveille les personnages (chute, sauvetage, départ par la porte) et l'objectif
    /// de la mission (étape 40d), puis applique MissionRules : zone sécurisée, objectif rapporté, repli ou escouade perdue.
    /// Les tours s'arrêtent aussitôt ; MissionEnded est annoncé après un court délai, le temps de voir la chute.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MissionController : MonoBehaviour
    {
        private const string LogPrefix = "[MissionController] ";

        [Tooltip("Gestionnaire des tours. Si vide, il est recherché.")]
        [SerializeField] private TurnManager turnManager;
        [Tooltip("Délai avant d'afficher le résultat, en secondes.")]
        [SerializeField, Min(0f)] private float resultDelay = 1.5f;

        private readonly List<Unit> players = new List<Unit>();
        private readonly List<Unit> enemies = new List<Unit>();
        private Func<Unit, bool> isInArrivalZone;
        private MissionStatus finalStatus;
        private bool endTurnsPending;
        private float resultTimeLeft = -1f;

        /// <summary>Prévient que la mission est terminée (victoire ou défaite).</summary>
        public event Action<MissionOutcome> MissionEnded;

        public MissionOutcome Outcome { get; private set; } = MissionOutcome.InProgress;
        /// <summary>Pourquoi la mission s'est terminée (None tant qu'elle dure).</summary>
        public MissionEndReason EndReason { get; private set; }
        /// <summary>Type de la mission, donné par le constructeur de la carte (étape 40d).</summary>
        public MissionType Type { get; private set; } = MissionType.Elimination;
        public bool IsObjectiveDone { get; private set; }
        public bool IsObjectiveFailed { get; private set; }

        /// <summary>Vrai si la mission s'est terminée sans aucun ennemi debout : on peut ramasser leurs armes.</summary>
        public bool IsZoneSecured => Outcome != MissionOutcome.InProgress && finalStatus.SoldiersInField > 0 && finalStatus.EnemiesAlive <= 0;

        /// <summary>Réglage appliqué par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(TurnManager turns)
        {
            turnManager = turns;
        }

        /// <summary>Type de la mission et zone d'arrivée (vrai si le personnage s'y trouve), donnés au lancement (étape 40d).</summary>
        public void SetMission(MissionType type, Func<Unit, bool> arrivalZone)
        {
            Type = type;
            isInArrivalZone = arrivalZone;
        }

        /// <summary>L'objectif est atteint (artefact ou prisonnier rentré, générateur détruit).</summary>
        public void MarkObjectiveDone()
        {
            if (!IsObjectiveDone && !IsObjectiveFailed)
            {
                IsObjectiveDone = true;
                Evaluate();
            }
        }

        /// <summary>L'objectif est perdu : la mission continue tant que l'escouade n'est pas rentrée.</summary>
        public void MarkObjectiveFailed()
        {
            if (!IsObjectiveDone && !IsObjectiveFailed)
            {
                IsObjectiveFailed = true;
                Evaluate();
            }
        }

        /// <summary>Objectif déjà atteint ou perdu quand la mission a été sauvegardée (étape 55).</summary>
        internal void RestoreObjective(bool done, bool failed)
        {
            IsObjectiveDone = done;
            IsObjectiveFailed = failed;
        }

        /// <summary>Soldat à terre à la fin de la mission : ramené à la base, ou perdu (MissionRules.IsDownedSoldierSaved).</summary>
        public bool IsDownedSoldierSaved(Unit unit)
        {
            return MissionRules.IsDownedSoldierSaved(finalStatus, isInArrivalZone != null && isInArrivalZone(unit));
        }

        /// <summary>État de la mission en ce moment.</summary>
        public MissionStatus GetStatus()
        {
            var status = new MissionStatus { Type = Type, ObjectiveDone = IsObjectiveDone, ObjectiveFailed = IsObjectiveFailed };
            foreach (Unit unit in players)
            {
                if (unit == null || unit.IsVehicle) // étape 106 : une machine seule ne tient pas le terrain
                {
                    continue;
                }
                if (unit.IsEvacuated)
                {
                    status.Evacuated += unit.IsBeamedHome || unit.IsGuest ? 0 : 1; // étapes 83 et 154 : il n'a pas ouvert la voie du retour aux autres
                }
                else if (!unit.IsCaptive && IsStanding(unit))
                {
                    status.SoldiersInField++;
                }
            }
            foreach (Unit unit in enemies)
            {
                // Étape 43 : un ennemi en réserve ne compte que si son arrivée est annoncée.
                // Étape 49 : dans une défense, toutes les vagues comptent tant que l'objectif tient.
                // Étape 56 : dans la base, elles comptent même si le générateur est détruit.
                bool isExpected = (Type == MissionType.BaseDefense || (Type == MissionType.Defense && !IsObjectiveFailed))
                    && unit != null && !unit.IsArrivalCancelled;
                if (unit != null && IsStanding(unit) && (!unit.IsInReserve || unit.IsIncoming || isExpected))
                {
                    status.EnemiesAlive++;
                }
            }
            return status;
        }

        private void Awake()
        {
            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
            }
        }

        private void Start()
        {
            foreach (Unit unit in FindObjectsByType<Unit>())
            {
                if (!unit.TryGetComponent(out Health health))
                {
                    continue;
                }

                (unit.Team == UnitTeam.Enemy ? enemies : players).Add(unit);
                health.Died += OnUnitDied;
                unit.Evacuated += OnUnitChanged;
            }
            Debug.Log(LogPrefix + $"Mission ({MissionTypeRules.GetName(Type)}) : {players.Count} soldats contre {enemies.Count} ennemis.", this);
        }

        private void OnDestroy()
        {
            Unsubscribe(players);
            Unsubscribe(enemies);
        }

        private void Unsubscribe(List<Unit> units)
        {
            foreach (Unit unit in units)
            {
                if (unit != null)
                {
                    unit.GetComponent<Health>().Died -= OnUnitDied;
                    unit.Evacuated -= OnUnitChanged;
                }
            }
        }

        private void Update()
        {
            if (endTurnsPending)
            {
                EndTurns();
            }
            if (resultTimeLeft < 0f)
            {
                return;
            }

            resultTimeLeft -= Time.deltaTime;
            if (resultTimeLeft < 0f)
            {
                MissionEnded?.Invoke(Outcome);
            }
        }

        private void OnUnitDied(Health health) => Evaluate();

        private void OnUnitChanged(Unit unit) => Evaluate();

        /// <summary>Vérifie la fin de mission après un événement qui n'élimine personne (iris fermé sur la dernière vague, étape 72).</summary>
        internal void Reevaluate() => Evaluate();

        private void Evaluate()
        {
            if (Outcome != MissionOutcome.InProgress || (turnManager != null && turnManager.IsRestoring))
            {
                return; // étape 55 : pendant une reprise, la moitié des personnages n'est pas encore en place
            }

            MissionStatus status = GetStatus();
            Outcome = MissionRules.Evaluate(status, out MissionEndReason reason);
            if (Outcome == MissionOutcome.InProgress)
            {
                return;
            }

            finalStatus = status;
            EndReason = reason;
            Debug.Log(LogPrefix + (Outcome == MissionOutcome.Victory ? "Victoire !" : "Défaite.") + $" ({reason})", this);
            resultTimeLeft = resultDelay;
            EndTurns();
        }

        /// <summary>
        /// Arrête les tours. Si la mission se termine pendant un changement de camp (explosion de la charge à la fin du tour),
        /// l'arrêt attend l'image suivante : tous les systèmes ont d'abord reçu l'annonce en cours.
        /// </summary>
        private void EndTurns()
        {
            endTurnsPending = turnManager != null && turnManager.IsChangingPhase;
            if (turnManager != null && !endTurnsPending)
            {
                turnManager.EndMission();
            }
        }

        private static bool IsStanding(Unit unit)
        {
            return !unit.IsEliminated && !(unit.TryGetComponent(out Health health) && health.IsDead);
        }
    }
}
