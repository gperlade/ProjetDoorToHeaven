using System;
using DoorToHeaven.Core;
using UnityEngine;

namespace DoorToHeaven.Units
{
    /// <summary>
    /// Points d'action d'un soldat, placé sur chaque soldat.
    /// Les points sont rechargés au maximum au début de chaque tour (événement TurnStarted du TurnManager).
    /// L'événement Changed prévient l'interface, la zone de déplacement et le cercle de sélection.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Unit))]
    public sealed class UnitActionPoints : MonoBehaviour
    {
        private const string LogPrefix = "[UnitActionPoints] ";

        [Tooltip("Points d'action au début de chaque tour.")]
        [SerializeField, Min(0)] private int maxPoints = 2;
        [Tooltip("Gestionnaire des tours. Si vide, celui de la scène est recherché.")]
        [SerializeField] private TurnManager turnManager;

        private ActionPoints points;

        /// <summary>Prévient que les points restants ont changé (dépense ou rechargement).</summary>
        public event Action<UnitActionPoints> Changed;

        public Unit Unit { get; private set; }
        public int Max => Points.Max;
        public int Current => Points.Current;

        // Créé à la demande : un autre script peut lire les points avant l'Awake de ce composant.
        private ActionPoints Points => points ??= new ActionPoints(maxPoints);

        public bool CanSpend(int amount) => Points.CanSpend(amount);

        /// <summary>Dépense des points si c'est possible ; prévient alors les scripts qui écoutent Changed.</summary>
        public bool TrySpend(int amount)
        {
            if (!Points.TrySpend(amount))
            {
                return false;
            }

            Changed?.Invoke(this);
            return true;
        }

        /// <summary>Dépense tous les points restants (pour une action qui termine le tour du soldat).</summary>
        public void SpendAll()
        {
            if (Points.SpendAll())
            {
                Changed?.Invoke(this);
            }
        }

        /// <summary>Rend des points (compétence Coordination), sans dépasser le maximum. Retourne les points rendus.</summary>
        public int Restore(int amount)
        {
            int restored = Points.Restore(amount);
            if (restored > 0)
            {
                Changed?.Invoke(this);
            }
            return restored;
        }

        /// <summary>Remet le nombre de points sauvegardé (étape 55).</summary>
        internal void RestoreState(int current)
        {
            Points.Set(current);
            Changed?.Invoke(this);
        }

        /// <summary>Remet les points au maximum.</summary>
        public void Refill()
        {
            if (Points.Refill())
            {
                Changed?.Invoke(this);
            }
        }

        private void Awake()
        {
            Unit = GetComponent<Unit>();

            if (turnManager == null)
            {
                turnManager = FindAnyObjectByType<TurnManager>();
                if (turnManager == null)
                {
                    Debug.LogWarning(LogPrefix + "Aucun TurnManager trouvé : les points de " + name + " ne seront jamais rechargés.", this);
                }
            }
        }

        private void OnEnable()
        {
            if (turnManager != null)
            {
                turnManager.TurnStarted += OnTurnStarted;
            }
        }

        private void OnDisable()
        {
            if (turnManager != null)
            {
                turnManager.TurnStarted -= OnTurnStarted;
            }
        }

        private void OnTurnStarted(int turnNumber)
        {
            Refill();
        }
    }
}
