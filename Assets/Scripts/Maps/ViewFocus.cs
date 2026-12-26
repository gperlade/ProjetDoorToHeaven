using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Ce que le joueur doit toujours voir (étapes 73 et 78) : ses soldats, les ennemis repérés et la case sous la souris.
    /// Un ennemi que l'escouade ne voit pas n'en fait pas partie : effacer un décor devant lui trahirait sa position.
    /// Partagé par les feuillages, les murs et les toits.
    /// </summary>
    public sealed class ViewFocus
    {
        private const float MaxPointerDistance = 200f;

        private readonly List<Unit> enemies = new List<Unit>();
        private readonly List<Unit> units = new List<Unit>();
        private readonly UnitSelectionController squad;
        private readonly Transform enemiesRoot;
        private readonly LayerMask pointerLayers;

        /// <summary>pointerLayers : ce que touche la souris (0 : la souris ne compte pas).</summary>
        public ViewFocus(UnitSelectionController squadSelection, Transform enemyUnits, LayerMask layers)
        {
            squad = squadSelection;
            enemiesRoot = enemyUnits;
            pointerLayers = layers;
        }

        /// <summary>Soldats en jeu et ennemis repérés, relus à chaque appel.</summary>
        public IReadOnlyList<Unit> CollectUnits()
        {
            units.Clear();
            if (squad != null)
            {
                IReadOnlyList<Unit> soldiers = squad.Units;
                for (int i = 0; i < soldiers.Count; i++)
                {
                    if (TargetFinder.IsInPlay(soldiers[i]))
                    {
                        units.Add(soldiers[i]);
                    }
                }
            }
            if (enemiesRoot != null)
            {
                enemiesRoot.GetComponentsInChildren(false, enemies);
                foreach (Unit enemy in enemies)
                {
                    if (TargetFinder.IsInPlay(enemy) && UnitVisibility.IsVisibleToPlayer(enemy))
                    {
                        units.Add(enemy);
                    }
                }
            }
            return units;
        }

        /// <summary>Point du décor sous la souris, toits effacés ignorés. Faux si elle est sur l'interface ou hors du terrain.</summary>
        public bool TryGetPointed(Camera viewCamera, out Vector3 point)
        {
            point = default;
            if (pointerLayers == 0 || viewCamera == null || Mouse.current == null || UiPointerGuard.IsPointerOverUi()
                || !PointerRaycast.Raycast(viewCamera.ScreenPointToRay(Mouse.current.position.ReadValue()), out RaycastHit hit, MaxPointerDistance, pointerLayers))
            {
                return false;
            }
            point = hit.point;
            return true;
        }

        /// <summary>Alt gauche maintenu (hors saisie d'un texte) : le joueur veut voir tout le décor.</summary>
        public static bool ShowsEverything()
        {
            return Keyboard.current != null && Keyboard.current.leftAltKey.isPressed && !UiPointerGuard.IsTyping();
        }
    }
}
