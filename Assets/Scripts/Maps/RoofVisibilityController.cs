using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Décide quels toits s'effacent (étape 40b) : ceux des bâtiments où se tient un soldat de l'escouade,
    /// et celui du bâtiment survolé par la souris (on voit alors l'intérieur et on peut y viser une case).
    /// Alt gauche maintenu : tous les toits restent affichés, pour viser une case sur un toit.
    /// Ajouté par MissionMapBuilder quand la carte a des bâtiments ; RoofSection applique.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RoofVisibilityController : MonoBehaviour
    {
        // Le point touché par la souris est poussé de cette distance dans la surface (dans le mur, sous le sol).
        private const float ProbeDepth = 0.15f;

        [Tooltip("Caméra utilisée pour savoir ce qui se trouve sous la souris. Si vide, la caméra principale.")]
        [SerializeField] private Camera pointerCamera;
        [Tooltip("Calques touchés par la souris : sol (toits plats compris) et obstacles (murs, toiles de tente).")]
        [SerializeField] private LayerMask pointerLayers;
        [Tooltip("Escouade : un soldat à l'intérieur d'un bâtiment efface son toit.")]
        [SerializeField] private UnitSelectionController squad;
        [SerializeField, Min(1f)] private float maxPointerDistance = 200f;

        private readonly RaycastHit[] hits = new RaycastHit[16];

        /// <summary>Réglage appliqué par MissionMapBuilder.</summary>
        public void Configure(Camera cameraForPointer, LayerMask layers, UnitSelectionController squadSelection)
        {
            pointerCamera = cameraForPointer;
            pointerLayers = layers;
            squad = squadSelection;
        }

        private void LateUpdate()
        {
            IReadOnlyList<RoofSection> roofs = RoofSection.ActiveRoofs;
            if (roofs.Count == 0)
            {
                return;
            }

            bool showAll = Keyboard.current != null && Keyboard.current.leftAltKey.isPressed && !UiPointerGuard.IsTyping();
            RoofSection hovered = showAll ? null : FindHoveredRoof(roofs);
            bool changed = false;
            for (int i = 0; i < roofs.Count; i++)
            {
                RoofSection roof = roofs[i];
                bool hidden = !showAll && (roof == hovered || HasSoldierInside(roof));
                changed |= roof.SetHidden(hidden);
            }
            if (changed)
            {
                RoofSection.NotifyVisibilityChanged(); // une seule fois pour tous les toits
            }
        }

        /// <summary>
        /// Toit du bâtiment sous la souris : le toit lui-même (même effacé, il garde ses colliders),
        /// ou le bâtiment dont on touche un mur, une porte ou le sol intérieur.
        /// </summary>
        private RoofSection FindHoveredRoof(IReadOnlyList<RoofSection> roofs)
        {
            if (pointerCamera == null)
            {
                pointerCamera = Camera.main;
            }
            if (pointerCamera == null || Mouse.current == null || UiPointerGuard.IsPointerOverUi())
            {
                return null;
            }

            Ray ray = pointerCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
            int count = Physics.RaycastNonAlloc(ray, hits, maxPointerDistance, pointerLayers, QueryTriggerInteraction.Ignore);
            int nearest = -1;
            for (int i = 0; i < count; i++)
            {
                if (nearest < 0 || hits[i].distance < hits[nearest].distance)
                {
                    nearest = i;
                }
            }
            if (nearest < 0)
            {
                return null;
            }

            RaycastHit hit = hits[nearest];
            RoofSection touched = hit.collider.GetComponentInParent<RoofSection>();
            if (touched != null)
            {
                return touched;
            }
            Vector3 probe = hit.point - hit.normal * ProbeDepth;
            int x = Mathf.FloorToInt(probe.x);
            int z = Mathf.FloorToInt(probe.z);
            for (int i = 0; i < roofs.Count; i++)
            {
                if (roofs[i].Covers(x, z))
                {
                    return roofs[i];
                }
            }
            return null;
        }

        /// <summary>Vrai si un soldat encore en jeu est au rez-de-chaussée sous ce toit.</summary>
        private bool HasSoldierInside(RoofSection roof)
        {
            if (squad == null)
            {
                return false;
            }
            IReadOnlyList<Unit> units = squad.Units;
            for (int i = 0; i < units.Count; i++)
            {
                Unit unit = units[i];
                if (!TargetFinder.IsInPlay(unit))
                {
                    continue;
                }
                GridPosition position = unit.GridPosition;
                if (position.Level == 0 && roof.Covers(position.X, position.Z))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
