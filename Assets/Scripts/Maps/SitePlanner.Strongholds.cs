using System.Collections.Generic;
using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Lieux de l'étape 143 : la mine de naquadah et la pyramide, qui ont leur propre relief (terrasses et rampes), et la forteresse.
    /// Le relief est posé après celui de la carte, sur le terrain plat gardé pour le site : chaque hauteur reçoit donc ici ses rampes.
    /// </summary>
    internal sealed partial class SitePlanner
    {
        // ------------------------------------------------------------------
        // g) Mine de naquadah
        // ------------------------------------------------------------------

        /// <summary>
        /// Une carrière en forme de U, ouverte vers la porte des étoiles : au fond et sur les côtés, des terrasses d'où l'on tire vers le bas ;
        /// en bas, le minerai en caisses (beaucoup explosent), une baraque et des rochers. On monte de l'intérieur, ou par l'extérieur sur les flancs.
        /// </summary>
        private void BuildMine()
        {
            CardinalDirection front = SideFacing(site, gate);
            bool frontAlongX = front == CardinalDirection.North || front == CardinalDirection.South;
            int across = frontAlongX ? site.width : site.height, deep = frontAlongX ? site.height : site.width;
            int rim = across >= 19 ? 3 : 2;
            const int flank = 2; // cases plates autour des terrasses, pour les rampes extérieures
            int innerLeft = flank + rim, innerRight = across - flank - rim; // le fond de la mine : [innerLeft, innerRight[
            int backStart = deep - 5; // terrasse du fond : deux rangées au niveau 1, deux au niveau 2, une case plate derrière
            Vector2Int At(int along, int side) => Local(site, front, along, side);

            for (int along = 3; along < deep - 1; along++)
            {
                for (int side = flank; side < across - flank; side++)
                {
                    bool isBack = along >= backStart;
                    if (!isBack && side >= innerLeft && side < innerRight)
                    {
                        continue;
                    }
                    Vector2Int cell = At(along, side);
                    layout.SetLevel(cell.x, cell.y, along >= backStart + 2 ? 2 : 1);
                }
            }

            // Tout est retourné : terre nue partout, sauf au bord du site.
            for (int along = 0; along < deep - 1; along++)
            {
                for (int side = flank; side < across - flank; side++)
                {
                    Vector2Int cell = At(along, side);
                    layout.SetGround(cell.x, cell.y, GroundCover.Dirt);
                }
            }

            // Montées : une de chaque côté depuis le fond, une vers la terrasse du fond, une de là vers la plus haute, et une ou deux par l'extérieur.
            int middle = across / 2;
            PlaceRamp(() => At(random.Next(4, backStart - 2), innerLeft), At(0, innerLeft - 1) - At(0, innerLeft));
            PlaceRamp(() => At(random.Next(4, backStart - 2), innerRight - 1), At(0, innerRight) - At(0, innerRight - 1));
            PlaceRamp(() => At(backStart - 1, random.Next(innerLeft + 1, innerRight - 1)), At(1, 0) - At(0, 0));
            PlaceRamp(() => At(backStart + 1, random.Next(flank + 1, across - flank - 1)), At(1, 0) - At(0, 0));
            PlaceRamp(() => At(random.Next(4, backStart), flank - 1), At(0, 1) - At(0, 0));
            PlaceRamp(() => At(random.Next(4, backStart), across - flank), At(0, 0) - At(0, 1));

            // La voie du minerai : de l'entrée au milieu du fond.
            entrance = At(0, middle);
            Vector2Int heart = At(backStart / 2, middle);
            CarvePath(entrance, heart, stayOutsideBuildings: true);

            // La baraque du contremaître, au fond de la mine ; à défaut de place, sur le bord.
            for (int attempt = 0, built = 0; attempt < 400 && built < 1; attempt++)
            {
                bool large = attempt < 200;
                if (!TryPickArea(large ? 4 : 3, 3, 1, out RectInt area) || (attempt < 300 && layout.GetLevel(area.xMin, area.yMin) != 0))
                {
                    continue;
                }
                int index = AddBuilding(area, StructureStyle.Wood, RoofKind.Flat, 2.8f, parapet: false);
                if (PlaceOpening(index, SideFacing(area, heart), EdgeKind.Door).x < 0)
                {
                    PlaceOpeningOnAnySide(index, EdgeKind.Door);
                }
                PlaceLadder(index);
                PlaceWindows(index, random.Next(1, 3));
                built++;
            }

            // Le minerai, en caisses ; des rochers et des étais ; des garde-corps en haut.
            PlaceClusters(MapLayout.CrateSymbol, random.Next(6, 9), 3, level: 0);
            PlaceClusters(MapLayout.RockSymbol, random.Next(3, 5), 2, level: 0);
            PlaceClusters(MapLayout.BarrelSymbol, 2, 2, level: 1);
            ScatterInSite(MapLayout.BrazierSymbol, 2);
            PlaceLowWallsInSite(random.Next(4, 7), StructureStyle.Wood);
        }

        // ------------------------------------------------------------------
        // h) Pyramide à degrés
        // ------------------------------------------------------------------

        /// <summary>
        /// Deux degrés de pierre et un sanctuaire au sommet : un grand escalier face à la porte des étoiles, un accès plus étroit sur les autres
        /// côtés. Qui tient le haut voit et touche mieux ; autour, une allée d'obélisques et quelques ruines pour s'approcher.
        /// </summary>
        private void BuildPyramid()
        {
            CardinalDirection front = SideFacing(site, gate);
            int size = Clamp(Mathf.Min(site.width, site.height) - 5, 9, 15);
            var step = new RectInt(site.xMin + (site.width - size) / 2, site.yMin + (site.height - size) / 2, size, size);
            var top = new RectInt(step.xMin + 3, step.yMin + 3, size - 6, size - 6);
            Raise(step, 1);
            Raise(top, 2);

            var others = new List<CardinalDirection>(AllSides);
            others.Remove(front);
            Shuffle(others);
            PlaceStairs(step, front, 3);
            PlaceStairs(top, front, 3);
            PlaceStairs(step, others[0], 1);
            PlaceStairs(step, others[1], 1);
            PlaceStairs(top, others[1], 1);
            PlaceStairs(top, others[2], 1);

            int half = size / 2;
            entrance = Local(step, front, -2, half);
            int summit = top.width;
            if (summit >= 7)
            {
                // Le sanctuaire : on en fait le tour, on y entre par devant ou par derrière.
                var shrine = new RectInt(top.xMin + 2, top.yMin + 2, summit - 4, summit - 4);
                int index = AddBuilding(shrine, StructureStyle.Temple, RoofKind.Flat, 3f, parapet: true);
                PlaceOpening(index, front, EdgeKind.Door);
                PlaceOpening(index, Opposite(front), EdgeKind.Door);
                PlaceLadder(index, others[0]);
                PlaceWindows(index, 2);
            }
            else
            {
                TryPlaceProp(Local(top, front, summit / 2, summit / 2), MapLayout.StatueSymbol);
            }
            CarveAvenue(entrance, front, ruined: false);

            // Obélisques aux coins du premier degré, braseros à ceux du second, colonnes et caisses d'offrandes sur les terrasses.
            foreach (int corner in new[] { 0, size - 1 })
            {
                TryPlaceProp(Local(step, front, 0, corner), MapLayout.StatueSymbol);
                TryPlaceProp(Local(step, front, size - 1, corner), MapLayout.StatueSymbol);
            }
            foreach (int corner in new[] { 0, summit - 1 })
            {
                TryPlaceProp(Local(top, front, 0, corner), MapLayout.BrazierSymbol);
                TryPlaceProp(Local(top, front, summit - 1, corner), MapLayout.BrazierSymbol);
            }
            PlaceClusters(MapLayout.ColumnSymbol, random.Next(3, 5), 1, level: 1);
            PlaceClusters(MapLayout.CrateSymbol, random.Next(2, 4), 2, level: 1);
            PlaceClusters(MapLayout.RockSymbol, random.Next(3, 6), 2, level: 0);
            PlaceLowWallsInSite(random.Next(4, 7), StructureStyle.Sandstone);
        }

        // ------------------------------------------------------------------
        // i) Forteresse
        // ------------------------------------------------------------------

        /// <summary>
        /// Une enceinte de pierre, une grande porte vers la porte des étoiles et une poterne ailleurs, des tours d'angle où l'on monte, un donjon et
        /// un ou deux quartiers. On entre par les portes, ou par une brèche faite à l'explosif.
        /// </summary>
        private void BuildFortress()
        {
            var fence = new RectInt(site.xMin + 1, site.yMin + 1, site.width - 2, site.height - 2);
            var wall = new MapStructure { Area = fence, Style = StructureStyle.Stone, Roof = RoofKind.None, WallHeight = 3.2f, IsEnclosure = true };
            int fenceIndex = layout.AddStructure(wall);
            foreach (CardinalDirection side in AllSides)
            {
                foreach (Vector2Int cell in SideCells(fence, side))
                {
                    layout.SetEdge(cell.x, cell.y, side, EdgeKind.Wall, StructureStyle.Stone, fenceIndex);
                }
            }
            CardinalDirection front = SideFacing(fence, gate);
            bool frontAlongX = front == CardinalDirection.North || front == CardinalDirection.South;
            int across = frontAlongX ? fence.width : fence.height, deep = frontAlongX ? fence.height : fence.width;
            var center = new Vector2Int((int)fence.center.x, (int)fence.center.y);

            Vector2Int mainGate = PlaceOpening(fenceIndex, front, EdgeKind.None, 3);
            CardinalDirection backSide = (CardinalDirection)(((int)front + random.Next(1, 4)) % 4);
            Vector2Int postern = PlaceOpening(fenceIndex, backSide, EdgeKind.Door);
            entrance = mainGate.x >= 0 ? Step(mainGate, front) : center;

            // Les tours : les deux de la façade, et une ou deux derrière.
            const int tower = 3;
            var corners = new List<(int along, int side)> { (0, 0), (0, across - tower), (deep - tower, 0), (deep - tower, across - tower) };
            corners.RemoveAt(random.Next(2, 4));
            if (random.Chance(0.5f))
            {
                corners.Add(corners[2].side == 0 ? (deep - tower, across - tower) : (deep - tower, 0));
            }
            foreach ((int along, int side) in corners)
            {
                Vector2Int first = Local(fence, front, along, side), last = Local(fence, front, along + tower - 1, side + tower - 1);
                var area = new RectInt(Mathf.Min(first.x, last.x), Mathf.Min(first.y, last.y), tower, tower);
                if (!IsFlatFreeArea(area, 0) || HasReservedCell(area))
                {
                    continue;
                }
                int index = AddBuilding(area, StructureStyle.Stone, RoofKind.Flat, 3.6f, parapet: true);
                CardinalDirection inward = SideFacing(area, center);
                CardinalDirection other = InnerSide(area, fence, inward);
                PlaceOpening(index, inward, EdgeKind.Door);
                PlaceLadder(index, other);
            }

            // Le donjon, un peu en retrait, puis les quartiers.
            int keepAcross = Mathf.Clamp(across - 2 * tower - 6, 4, 7), keepDeep = Mathf.Clamp(deep - 2 * tower - 7, 4, 6);
            Vector2Int near = Local(fence, front, deep / 2 - keepDeep / 2 + 1, across / 2 - keepAcross / 2);
            Vector2Int far = Local(fence, front, deep / 2 - keepDeep / 2 + keepDeep, across / 2 - keepAcross / 2 + keepAcross - 1);
            var keep = new RectInt(Mathf.Min(near.x, far.x), Mathf.Min(near.y, far.y), Mathf.Abs(near.x - far.x) + 1, Mathf.Abs(near.y - far.y) + 1);
            Vector2Int doorstep = center;
            if (IsFlatFreeArea(keep, 1) && !HasReservedCell(keep))
            {
                int index = AddBuilding(keep, StructureStyle.Temple, RoofKind.Flat, 3.6f, parapet: true);
                Vector2Int door = PlaceOpening(index, front, EdgeKind.Door);
                doorstep = door.x >= 0 ? Step(door, front) : center;
                PlaceOpening(index, (CardinalDirection)(((int)front + 1 + 2 * random.Next(0, 2)) % 4), EdgeKind.Door);
                PlaceLadder(index, Opposite(front));
                PlaceWindows(index, 3);
                TryPlaceProp(Local(keep, front, keepDeep - 1, keepAcross / 2), MapLayout.StatueSymbol, allowInsideBuildings: true);
            }
            for (int attempt = 0, built = 0; attempt < 300 && built < 2; attempt++)
            {
                if (!TryPickArea(random.Next(3, 5), random.Next(3, 5), 2, out RectInt area))
                {
                    continue;
                }
                int index = AddBuilding(area, StructureStyle.Stone, RoofKind.Flat, 2.8f, parapet: false);
                if (PlaceOpening(index, SideFacing(area, center), EdgeKind.Door).x < 0)
                {
                    PlaceOpeningOnAnySide(index, EdgeKind.Door);
                }
                PlaceWindows(index, random.Next(1, 3));
                built++;
            }

            if (mainGate.x >= 0)
            {
                CarvePath(mainGate, doorstep, stayOutsideBuildings: true);
                PlaceGateBraziers(fence, mainGate);
            }
            if (postern.x >= 0)
            {
                CarvePath(postern, doorstep, stayOutsideBuildings: true);
            }
            PlaceClusters(MapLayout.CrateSymbol, random.Next(4, 7), 3, level: 0);
            ScatterInSite(MapLayout.BrazierSymbol, 2);
            PlaceLowWallsInSite(random.Next(3, 5), StructureStyle.Stone);
        }

        // ------------------------------------------------------------------
        // Outils de relief
        // ------------------------------------------------------------------

        /// <summary>Degré de pierre taillée.</summary>
        private void Raise(RectInt area, int level)
        {
            for (int z = area.yMin; z < area.yMax; z++)
            {
                for (int x = area.xMin; x < area.xMax; x++)
                {
                    layout.SetLevel(x, z, level);
                    layout.SetGround(x, z, GroundCover.Stone);
                }
            }
        }

        /// <summary>Escalier de rampes côte à côte, au milieu d'un côté du degré (décalé d'une case au plus s'il est étroit).</summary>
        private void PlaceStairs(RectInt area, CardinalDirection side, int stairWidth)
        {
            int cells = side == CardinalDirection.North || side == CardinalDirection.South ? area.width : area.height;
            int first = (cells - stairWidth) / 2 + (stairWidth == 1 ? random.Next(-1, 2) : 0);
            for (int i = 0; i < stairWidth; i++)
            {
                Vector2Int ramp = Local(area, side, -1, first + i);
                if (TrySetRamp(ramp, Local(area, side, 0, first + i) - ramp) && stairWidth > 1)
                {
                    layout.SetPath(ramp.x, ramp.y, true); // les marches du grand escalier
                }
            }
        }

        /// <summary>Une rampe à un endroit tiré au hasard jusqu'à ce qu'il convienne (40 essais).</summary>
        private void PlaceRamp(System.Func<Vector2Int> pick, Vector2Int upward)
        {
            for (int attempt = 0; attempt < 40; attempt++)
            {
                if (TrySetRamp(pick(), upward))
                {
                    return;
                }
            }
        }

        /// <summary>
        /// Rampe qui monte dans cette direction. La case du bas, au même niveau, et celle du haut, un niveau plus haut, doivent être libres et sans
        /// rampe ; elles restent dégagées ensuite.
        /// </summary>
        private bool TrySetRamp(Vector2Int ramp, Vector2Int upward)
        {
            Vector2Int low = ramp - upward, high = ramp + upward;
            if (!IsFreeGround(ramp) || !IsFreeGround(low) || !IsFreeGround(high) || reserved[ramp.x, ramp.y]
                || layout.GetLevel(low.x, low.y) != layout.GetLevel(ramp.x, ramp.y) || layout.GetLevel(high.x, high.y) != layout.GetLevel(ramp.x, ramp.y) + 1)
            {
                return false;
            }
            layout.SetRamp(ramp.x, ramp.y, upward.y > 0 ? RampDirection.North : upward.x > 0 ? RampDirection.East : upward.y < 0 ? RampDirection.South : RampDirection.West);
            Reserve(low);
            Reserve(ramp);
            Reserve(high);
            return true;
        }

        /// <summary>L'autre côté d'une tour d'angle qui donne sur la cour.</summary>
        private static CardinalDirection InnerSide(RectInt area, RectInt fence, CardinalDirection known)
        {
            foreach (CardinalDirection side in AllSides)
            {
                if (side != known && side != Opposite(known) && fence.Contains(Step(Vector2Int.FloorToInt(area.center), side) + Step(Vector2Int.zero, side)))
                {
                    return side;
                }
            }
            return known;
        }

        /// <summary>Petits tas d'objets dans le site, hors des bâtiments et des chemins, sur les cases de ce niveau.</summary>
        private void PlaceClusters(char symbol, int count, int size, int level)
        {
            for (int placed = 0, attempt = 0; placed < count && attempt < count * 40; attempt++)
            {
                var cell = new Vector2Int(random.Next(site.xMin, site.xMax), random.Next(site.yMin, site.yMax));
                if (layout.GetLevel(cell.x, cell.y) == level && TryPlacePropCluster(cell, symbol, random.Next(1, size + 1), insideSite: true))
                {
                    placed++;
                }
            }
        }
    }
}
