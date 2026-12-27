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
    /// Décide quels toits s'effacent (étape 40b) : ceux des bâtiments où se tient un soldat de l'escouade, et celui du
    /// bâtiment survolé par la souris (on voit alors l'intérieur et on peut y viser une case).
    /// Étape 77 : un toit survolé reste affiché quand c'est l'étage le plus proche du soldat sélectionné (FloorViewRules),
    /// ou quand la souris passe par l'échelle : on peut alors cliquer dessus pour y monter.
    /// Alt gauche maintenu : l'autre étage du bâtiment survolé, et tous les autres toits affichés.
    /// Étape 146 : une maison à étage a trois vues, fermée, étage ouvert (le toit s'efface) ou rez-de-chaussée ouvert (tout s'efface au-dessus).
    /// « Le toit » des règles ci-dessus veut alors dire l'étage.
    /// Ajouté par MissionMapBuilder quand la carte a des bâtiments ; RoofSection applique.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RoofVisibilityController : MonoBehaviour
    {
        // Le point touché par la souris est poussé de cette distance dans la surface (dans le mur, sous le sol).
        private const float ProbeDepth = 0.15f;
        private const float ChestHeight = 0.9f;
        private const float KeepOpenMargin = 0.4f;

        [Tooltip("Caméra utilisée pour savoir ce qui se trouve sous la souris. Si vide, la caméra principale.")]
        [SerializeField] private Camera pointerCamera;
        [Tooltip("Calques touchés par la souris : sol (toits plats compris) et obstacles (murs, toiles de tente).")]
        [SerializeField] private LayerMask pointerLayers;
        [Tooltip("Escouade : un soldat à l'intérieur d'un bâtiment efface son toit.")]
        [SerializeField] private UnitSelectionController squad;
        [SerializeField, Min(1f)] private float maxPointerDistance = 200f;

        private readonly RaycastHit[] hits = new RaycastHit[16];
        private UnitMoveController moves;
        private ViewFocus focus;
        private RoofSection viaLadder; // toit rejoint par l'échelle : il reste affiché tant que la souris ne quitte pas le bâtiment

        /// <summary>Bâtiment sous la souris (null s'il n'y en a pas).</summary>
        public RoofSection Hovered { get; private set; }

        /// <summary>Vrai si le soldat sélectionné peut choisir entre les deux étages du bâtiment survolé : Alt gauche passe de l'un à l'autre.</summary>
        public bool HasFloorChoice { get; private set; }

        /// <summary>Alt gauche est enfoncé : c'est l'autre étage qui est affiché.</summary>
        public bool ShowsOtherFloor { get; private set; }

        /// <summary>Réglage appliqué par MissionMapBuilder.</summary>
        public void Configure(Camera cameraForPointer, LayerMask layers, UnitSelectionController squadSelection, Transform enemies = null)
        {
            focus = new ViewFocus(squadSelection, enemies, 0);
            pointerCamera = cameraForPointer;
            pointerLayers = layers;
            squad = squadSelection;
            moves = squad != null ? squad.GetComponent<UnitMoveController>() : null;
        }

        private void LateUpdate()
        {
            IReadOnlyList<RoofSection> roofs = RoofSection.ActiveRoofs;
            if (roofs.Count == 0)
            {
                return;
            }

            ShowsOtherFloor = Keyboard.current != null && Keyboard.current.leftAltKey.isPressed && !UiPointerGuard.IsTyping();
            Hovered = FindHoveredRoof(roofs, out bool pointsAtRoof);
            bool showsRoof = Hovered != null && ShowsHoveredRoof(pointsAtRoof);
            IReadOnlyList<Unit> shownUnits = focus != null ? focus.CollectUnits() : null;
            bool changed = false;
            for (int i = 0; i < roofs.Count; i++)
            {
                RoofSection roof = roofs[i];
                if (roof.Below != null)
                {
                    continue; // le toit d'une maison à étage : réglé avec son plancher
                }
                if (roof.Above != null)
                {
                    FloorView view = roof == Hovered ? (showsRoof != ShowsOtherFloor ? FloorView.Upper : FloorView.Ground) : GetView(roof, shownUnits);
                    changed |= roof.SetHidden(view == FloorView.Ground);
                    changed |= roof.Above.SetHidden(view != FloorView.Closed);
                    continue;
                }
                bool hidden = roof == Hovered
                    ? showsRoof == ShowsOtherFloor
                    : !ShowsOtherFloor && GetSelectedPlace(roof) != FloorPlace.OnRoof && (HasSoldierInside(roof) || HidesSomeone(roof, shownUnits));
                changed |= roof.SetHidden(hidden);
            }
            if (changed)
            {
                RoofSection.NotifyVisibilityChanged(); // une seule fois pour tous les toits
            }
        }

        /// <summary>Vue d'une maison à étage que la souris ne survole pas : FloorViewRules, d'après ceux qui s'y trouvent.</summary>
        private FloorView GetView(RoofSection floor, IReadOnlyList<Unit> shownUnits)
        {
            if (ShowsOtherFloor)
            {
                return FloorView.Closed; // Alt gauche : tous les toits
            }
            bool hasSomeoneUpstairs = false;
            for (int i = 0; shownUnits != null && i < shownUnits.Count; i++)
            {
                GridPosition cell = shownUnits[i].GridPosition;
                hasSomeoneUpstairs |= cell.Level > 0 && floor.Covers(cell.X, cell.Z);
            }
            return FloorViewRules.GetView(GetSelectedPlace(floor), HasSoldierInside(floor), hasSomeoneUpstairs, HidesSomeone(floor, shownUnits));
        }

        /// <summary>Étage montré pour le bâtiment survolé, sans Alt gauche.</summary>
        private bool ShowsHoveredRoof(bool pointsAtRoof)
        {
            FloorPlace selected = GetSelectedPlace(Hovered);
            int roofDistance = GetDistance(Hovered, 1);
            int interiorDistance = GetDistance(Hovered, 0);
            HasFloorChoice = (roofDistance >= 0 || selected == FloorPlace.OnRoof) && (interiorDistance >= 0 || selected == FloorPlace.Inside);
            return FloorViewRules.ShowsRoof(viaLadder == Hovered, pointsAtRoof, selected, roofDistance, interiorDistance);
        }

        /// <summary>Cases à parcourir par le soldat sélectionné jusqu'à cet étage du bâtiment (négatif : hors d'atteinte ce tour).</summary>
        private int GetDistance(RoofSection roof, int level)
        {
            ReachableArea area = moves != null ? moves.CurrentArea : null;
            int nearest = ReachableArea.Unreachable;
            if (area == null)
            {
                return nearest;
            }
            RectInt cells = roof.Footprint;
            for (int z = cells.yMin; z < cells.yMax; z++)
            {
                for (int x = cells.xMin; x < cells.xMax; x++)
                {
                    int distance = area.GetDistance(new GridPosition(x, z, level));
                    if (distance >= 0 && (nearest < 0 || distance < nearest))
                    {
                        nearest = distance;
                    }
                }
            }
            return nearest;
        }

        /// <summary>
        /// Toit du bâtiment sous la souris : l'échelle, le toit lui-même (même effacé, il garde ses colliders),
        /// ou le bâtiment dont on touche un mur, une porte ou le sol intérieur.
        /// </summary>
        private RoofSection FindHoveredRoof(IReadOnlyList<RoofSection> roofs, out bool pointsAtRoof)
        {
            pointsAtRoof = false;
            HasFloorChoice = false;
            if (pointerCamera == null)
            {
                pointerCamera = Camera.main;
            }
            if (pointerCamera == null || Mouse.current == null || UiPointerGuard.IsPointerOverUi())
            {
                viaLadder = null;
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

            if (GridLadder.TryPick(ray, nearest >= 0 ? hits[nearest].distance : maxPointerDistance, out GridLadder ladder))
            {
                viaLadder = FindRoofAbove(roofs, ladder.TopPoint);
                return viaLadder;
            }
            RoofSection touched = null;
            if (nearest >= 0)
            {
                RaycastHit hit = hits[nearest];
                touched = hit.collider.GetComponentInParent<RoofSection>();
                touched = touched != null && touched.Below != null ? touched.Below : touched; // le toit d'une maison à étage
                pointsAtRoof = touched != null;
                if (touched == null)
                {
                    touched = FindRoofAbove(roofs, hit.point - hit.normal * ProbeDepth);
                }
            }
            if (touched != viaLadder)
            {
                viaLadder = null;
            }
            return touched;
        }

        private static RoofSection FindRoofAbove(IReadOnlyList<RoofSection> roofs, Vector3 point)
        {
            int x = Mathf.FloorToInt(point.x);
            int z = Mathf.FloorToInt(point.z);
            for (int i = 0; i < roofs.Count; i++)
            {
                if (roofs[i].Below == null && roofs[i].Covers(x, z))
                {
                    return roofs[i];
                }
            }
            return null;
        }

        private FloorPlace GetSelectedPlace(RoofSection roof)
        {
            Unit unit = squad != null ? squad.SelectedUnit : null;
            if (unit == null || !TargetFinder.IsInPlay(unit) || !roof.Covers(unit.GridPosition.X, unit.GridPosition.Z))
            {
                return FloorPlace.Outside;
            }
            return unit.GridPosition.Level > 0 ? FloorPlace.OnRoof : FloorPlace.Inside;
        }

        /// <summary>
        /// Étape 78 : vrai si le bâtiment se trouve entre la caméra et un soldat ou un ennemi repéré. Pas s'il y a quelqu'un sur le
        /// toit : il flotterait dans le vide.
        /// </summary>
        private bool HidesSomeone(RoofSection roof, IReadOnlyList<Unit> units)
        {
            if (units == null || pointerCamera == null || !roof.TryGetVolume(out Bounds volume))
            {
                return false;
            }
            volume.Expand(roof.IsHidden ? KeepOpenMargin : 0f); // pas de clignotement quand la vue frôle le bâtiment
            Vector3 cameraPosition = pointerCamera.transform.position;
            bool hides = false;
            for (int i = 0; i < units.Count; i++)
            {
                GridPosition cell = units[i].GridPosition;
                if (cell.Level > 0 && roof.Covers(cell.X, cell.Z))
                {
                    return false;
                }
                hides = hides || WallCutRules.BuildingBlocks(cameraPosition, units[i].transform.position + Vector3.up * ChestHeight, volume);
            }
            return hides;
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
