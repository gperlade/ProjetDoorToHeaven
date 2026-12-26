using System;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Commande de l'iris (étape 72), dans la salle de contrôle de la base attaquée quand un poste de sécurité fonctionne. Pendant que les
    /// chevrons s'allument, un soldat voisin ferme l'iris pour 1 point d'action : la vague annoncée s'écrase dessus. Une fois par attaque.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class IrisConsole : MonoBehaviour, IMissionInteraction
    {
        private ReinforcementController waves;
        private GridManager gridManager;
        private MissionController mission;

        /// <summary>L'iris vient de se fermer sur une vague (annonce et son).</summary>
        public static event Action<IrisConsole> Closed;

        public GridPosition Cell { get; private set; }

        /// <summary>Vrai si l'iris peut être fermé ce tour-ci : une vague est annoncée, et la commande n'a pas encore servi.</summary>
        public bool IsUsable => waves != null && waves.CanCloseIris;

        public string Label => "FERMER L'IRIS";
        public int Priority => 5; // l'occasion ne dure qu'un tour

        public void Initialize(ReinforcementController reinforcements, GridManager grid, MissionController missionController, GridPosition cell)
        {
            waves = reinforcements;
            gridManager = grid;
            mission = missionController;
            Cell = cell;
        }

        public bool CanInteract(Unit unit)
        {
            return IsUsable && unit != null && !unit.IsCaptive && unit.Team == UnitTeam.Player && unit.IsPlacedOnGrid
                && InteractionRules.CanReach(gridManager != null ? gridManager.Grid : null, unit.GridPosition, Cell);
        }

        public void Interact(Unit unit)
        {
            if (!waves.CloseIris())
            {
                return;
            }
            Closed?.Invoke(this);
            if (mission != null)
            {
                mission.Reevaluate(); // c'était peut-être la dernière vague
            }
        }
    }
}
