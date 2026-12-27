using System.Collections.Generic;
using DoorToHeaven.Grid;
using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>Les cinq sortes de sites (étape 40b) : village, temple en ruine, temple intact, camp jaffa, avant-poste terrien.</summary>
    internal sealed partial class SitePlanner
    {
        private static readonly char[] VillageProps = { MapLayout.CrateSymbol, MapLayout.BarrelSymbol };
        private static readonly char[] OutpostProps = { MapLayout.CrateSymbol, MapLayout.CrateSymbol, MapLayout.BarrelSymbol };

        // ------------------------------------------------------------------
        // a) Village
        // ------------------------------------------------------------------

        /// <summary>Place centrale, maisons de pierre, de terre ou de bois tournées vers elle, chemins, murets de jardin, caisses.</summary>
        private void BuildVillage()
        {
            var plaza = new RectInt((int)site.center.x - 2, (int)site.center.y - 2, 4, 4);
            occupied.Add(plaza);
            entrance = new Vector2Int(plaza.xMin + 2, plaza.yMin + 2);
            for (int z = plaza.yMin; z < plaza.yMax; z++)
            {
                for (int x = plaza.xMin; x < plaza.xMax; x++)
                {
                    layout.SetPath(x, z, true);
                    Reserve(new Vector2Int(x, z));
                }
            }

            int wanted = Mathf.Clamp(site.width * site.height / 70, 4, 7);
            var houses = new List<int>();
            for (int attempt = 0; attempt < 400 && houses.Count < wanted; attempt++)
            {
                int houseWidth = random.Next(4, 7), houseDepth = random.Next(4, 7);
                if (!TryPickArea(houseWidth, houseDepth, 1, out RectInt area))
                {
                    continue;
                }
                StructureStyle style = ChooseHouseStyle(random.NextFloat());
                int index = AddBuilding(area, style, RoofKind.Flat, 3f, parapet: style != StructureStyle.Wood);
                CardinalDirection front = SideFacing(area, plaza.center);
                if (PlaceOpening(index, front, EdgeKind.Door).x < 0)
                {
                    PlaceOpeningOnAnySide(index, EdgeKind.Door);
                }
                if (random.Chance(0.3f))
                {
                    PlaceOpening(index, AllSides[random.Next(0, 4)], EdgeKind.Door);
                }
                if (houseWidth * houseDepth >= 25 && random.Chance(0.7f))
                {
                    SplitRooms(index);
                }
                if (random.Chance(0.5f))
                {
                    PlaceLadder(index, Opposite(front));
                }
                PlaceWindows(index, random.Next(1, 4));
                houses.Add(index);
            }
            EnsureOneLadder(houses);

            foreach (int house in houses)
            {
                foreach (Vector2Int doorstep in ExteriorDoorsteps(house))
                {
                    CarvePath(doorstep, entrance, stayOutsideBuildings: true);
                }
            }
            foreach (int house in houses)
            {
                PlacePropsAround(house, random.Next(1, 3), VillageProps);
            }
            PlaceLowWallsInSite(random.Next(2, 4), StructureStyle.Stone);
        }

        /// <summary>
        /// Style d'une maison du village d'après un tirage entre 0 et 1 et les parts de l'environnement (étape 40c) :
        /// pierre, terre crue (enduit) ou bois. Calcul en double précision : avec les parts par défaut (0,45 / 0,40 / 0,15),
        /// les seuils restent exactement ceux d'avant l'étape 40c (0,45 et 0,85).
        /// </summary>
        private StructureStyle ChooseHouseStyle(float roll)
        {
            double stone = Mathf.Max(0f, VillageStoneShare);
            double adobe = Mathf.Max(0f, VillageAdobeShare);
            double wood = Mathf.Max(0f, VillageWoodShare);
            double total = stone + adobe + wood;
            if (total <= 0.0)
            {
                return StructureStyle.Stone;
            }
            double value = roll * total;
            return value < stone ? StructureStyle.Stone : value < stone + adobe ? StructureStyle.Adobe : StructureStyle.Wood;
        }

        // ------------------------------------------------------------------
        // b) et c) Temples goa'uld
        // ------------------------------------------------------------------

        /// <summary>
        /// Grande salle tournée vers la porte des étoiles, deux rangées de colonnes, statue au fond.
        /// En ruine : murs effondrés par endroits (murets ou brèches), sans toit, colonnes tombées.
        /// Intact : portes doubles, sanctuaire au fond, fenêtres, braseros, toit plat avec échelle, annexes, obélisques.
        /// </summary>
        private void BuildTemple(bool ruined)
        {
            CardinalDirection front = SideFacing(site, gate);
            bool frontAlongX = front == CardinalDirection.North || front == CardinalDirection.South;
            int across = Mathf.Min(random.Next(12, 15), (frontAlongX ? site.width : site.height) - 4);
            int deep = Mathf.Min(random.Next(10, 13), (frontAlongX ? site.height : site.width) - 6);
            int templeWidth = frontAlongX ? across : deep;
            int templeDepth = frontAlongX ? deep : across;
            (int fx, int fz) = MapLayout.GetOffset(front);
            // Centré, reculé de deux cases pour laisser un parvis devant l'entrée.
            var area = new RectInt((int)site.center.x - templeWidth / 2 - fx * 2, (int)site.center.y - templeDepth / 2 - fz * 2,
                templeWidth, templeDepth);
            if (!site.Contains(area.min) || !site.Contains(area.max - Vector2Int.one) || !IsFlatFreeArea(area, 1))
            {
                return;
            }

            StructureStyle style = ruined ? StructureStyle.Sandstone : StructureStyle.Temple;
            int index = AddBuilding(area, style, ruined ? RoofKind.None : RoofKind.Flat, ruined ? 3.5f : 4f, parapet: !ruined);
            Vector2Int doorCell = PlaceOpening(index, front, ruined ? EdgeKind.None : EdgeKind.Door, 2);
            if (doorCell.x < 0)
            {
                doorCell = PlaceOpeningOnAnySide(index, EdgeKind.Door);
            }
            entrance = doorCell.x >= 0 ? Step(doorCell, front) : entrance;

            int depthCount = frontAlongX ? area.height : area.width;
            int acrossCount = frontAlongX ? area.width : area.height;
            int hallDepth = depthCount;
            if (ruined)
            {
                RuinWalls(index);
            }
            else
            {
                // Sanctuaire : les trois dernières rangées, derrière un mur percé d'une porte.
                hallDepth = depthCount - 3;
                CardinalDirection back = Opposite(front);
                int doorAcross = acrossCount / 2;
                for (int b = 0; b < acrossCount; b++)
                {
                    Vector2Int cell = Local(area, front, hallDepth - 1, b);
                    layout.SetEdge(cell.x, cell.y, back, b == doorAcross ? EdgeKind.Door : EdgeKind.Wall, style, index);
                    if (b == doorAcross)
                    {
                        Reserve(cell);
                        Reserve(Step(cell, back));
                    }
                }
                PlaceWindows(index, 4);
                PlaceLadder(index, back);
            }

            // Deux rangées de colonnes le long de la salle (une colonne toutes les deux cases).
            for (int d = 2; d <= hallDepth - 2; d += 2)
            {
                foreach (int b in new[] { 2, acrossCount - 3 })
                {
                    Vector2Int cell = Local(area, front, d, b);
                    char symbol = ruined && random.Chance(0.3f) ? MapLayout.RockSymbol : MapLayout.ColumnSymbol;
                    TryPlaceProp(cell, symbol, allowInsideBuildings: true);
                }
            }
            TryPlaceProp(Local(area, front, depthCount - 2, acrossCount / 2), MapLayout.StatueSymbol, allowInsideBuildings: true);

            CarveAvenue(entrance, front, ruined);
            if (ruined)
            {
                ScatterInSite(MapLayout.RockSymbol, random.Next(3, 6));
                ScatterInSite(MapLayout.ColumnSymbol, random.Next(1, 3));
                PlaceLowWallsInSite(random.Next(2, 4), StructureStyle.Sandstone);
            }
            else
            {
                TryPlaceProp(Local(area, front, 1, 3), MapLayout.BrazierSymbol, allowInsideBuildings: true);
                TryPlaceProp(Local(area, front, 1, acrossCount - 4), MapLayout.BrazierSymbol, allowInsideBuildings: true);
                PlaceAnnexes(random.Next(1, 3), StructureStyle.Temple, area.center);
            }
        }

        /// <summary>Murs du temple en ruine : debout, effondrés en muret ou disparus (brèches) ; les coins tiennent mieux.</summary>
        private void RuinWalls(int index)
        {
            MapStructure structure = layout.Structures[index];
            foreach (CardinalDirection side in AllSides)
            {
                List<Vector2Int> cells = SideCells(structure.Area, side);
                for (int i = 0; i < cells.Count; i++)
                {
                    Vector2Int cell = cells[i];
                    if (layout.GetEdge(cell.x, cell.y, side).Kind != EdgeKind.Wall)
                    {
                        continue;
                    }
                    bool corner = i == 0 || i == cells.Count - 1;
                    float roll = random.NextFloat();
                    if (roll < (corner ? 0.75f : 0.45f))
                    {
                        continue; // reste debout
                    }
                    bool lowWall = roll < (corner ? 0.92f : 0.78f);
                    layout.SetEdge(cell.x, cell.y, side, lowWall ? EdgeKind.LowWall : EdgeKind.None, structure.Style, index, destructible: lowWall);
                }
            }
        }

        /// <summary>
        /// Allée droite de l'entrée jusqu'au bord du site, vers la porte des étoiles. Intact : bordée d'obélisques et de braseros ;
        /// en ruine : quelques colonnes tombées sur les côtés.
        /// </summary>
        private void CarveAvenue(Vector2Int start, CardinalDirection outward, bool ruined)
        {
            (int fx, int fz) = MapLayout.GetOffset(outward);
            var side = new Vector2Int(fz, -fx); // perpendiculaire à l'allée
            int step = 0;
            for (Vector2Int cell = start; site.Contains(cell); cell = new Vector2Int(cell.x + fx, cell.y + fz), step++)
            {
                if (!IsFreeGround(cell) || IsInsideAnyBuilding(cell, -1))
                {
                    break;
                }
                layout.SetPath(cell.x, cell.y, true);
                Reserve(cell);
                if (step == 0 || step % 3 != 1)
                {
                    continue;
                }
                char decor = ruined ? (random.Chance(0.5f) ? MapLayout.RockSymbol : MapLayout.ColumnSymbol)
                    : step == 1 ? MapLayout.BrazierSymbol : MapLayout.StatueSymbol;
                if (!ruined || random.Chance(0.5f))
                {
                    TryPlaceProp(cell + side * 2, decor);
                    TryPlaceProp(cell - side * 2, decor);
                }
            }
        }

        /// <summary>Petites dépendances (quartiers des prêtres, réserves) autour du bâtiment principal.</summary>
        private void PlaceAnnexes(int count, StructureStyle style, Vector2 mainCenter)
        {
            var annexes = new List<int>();
            for (int attempt = 0; attempt < 200 && annexes.Count < count; attempt++)
            {
                if (!TryPickArea(random.Next(4, 6), random.Next(4, 6), 1, out RectInt area))
                {
                    continue;
                }
                int index = AddBuilding(area, style, RoofKind.Flat, 3f, parapet: true);
                if (PlaceOpening(index, SideFacing(area, mainCenter), EdgeKind.Door).x < 0)
                {
                    PlaceOpeningOnAnySide(index, EdgeKind.Door);
                }
                if (random.Chance(0.5f))
                {
                    PlaceLadder(index);
                }
                PlaceWindows(index, random.Next(1, 3));
                annexes.Add(index);
                foreach (Vector2Int doorstep in ExteriorDoorsteps(index))
                {
                    CarvePath(doorstep, entrance, stayOutsideBuildings: true);
                }
            }
        }

        // ------------------------------------------------------------------
        // d) Camp jaffa
        // ------------------------------------------------------------------

        /// <summary>Palissade percée de deux entrées, tentes tournées vers un foyer central, braseros, caisses goa'uld.</summary>
        private void BuildJaffaCamp()
        {
            var fence = new RectInt(site.xMin + 1, site.yMin + 1, site.width - 2, site.height - 2);
            var palisade = new MapStructure { Area = fence, Style = StructureStyle.Palisade, Roof = RoofKind.None, WallHeight = 2.6f, IsEnclosure = true };
            int fenceIndex = layout.AddStructure(palisade);
            foreach (CardinalDirection side in AllSides)
            {
                foreach (Vector2Int cell in SideCells(fence, side))
                {
                    layout.SetEdge(cell.x, cell.y, side, EdgeKind.Wall, StructureStyle.Palisade, fenceIndex);
                }
            }

            var center = new Vector2Int((int)fence.center.x, (int)fence.center.y);
            CardinalDirection front = SideFacing(fence, gate);
            Vector2Int mainGate = PlaceOpening(fenceIndex, front, EdgeKind.None, 3);
            var otherSides = new List<CardinalDirection>(AllSides);
            otherSides.Remove(front);
            CardinalDirection backSide = otherSides[random.Next(0, otherSides.Count)];
            Vector2Int backGate = PlaceOpening(fenceIndex, backSide, EdgeKind.None, 3);
            entrance = mainGate.x >= 0 ? Step(mainGate, front) : center;

            // Foyer au centre, avec de la place autour.
            var hearth = new RectInt(center.x - 1, center.y - 1, 3, 3);
            occupied.Add(hearth);
            TryPlaceProp(center, MapLayout.FirePitSymbol);
            Reserve(center);

            int wanted = Mathf.Clamp(fence.width * fence.height / 80, 3, 5);
            var tents = new List<int>();
            for (int attempt = 0; attempt < 300 && tents.Count < wanted; attempt++)
            {
                int tentWidth = random.Next(3, 5), tentDepth = random.Next(3, 5);
                if (!TryPickArea(tentWidth, tentDepth, 2, out RectInt area) || !fence.Contains(area.min - Vector2Int.one)
                    || !fence.Contains(area.max))
                {
                    continue;
                }
                int index = AddBuilding(area, StructureStyle.Canvas, RoofKind.Tent, 2f, parapet: false);
                if (PlaceOpening(index, SideFacing(area, center), EdgeKind.None).x < 0)
                {
                    PlaceOpeningOnAnySide(index, EdgeKind.None);
                }
                tents.Add(index);
            }

            foreach (Vector2Int gateCell in new[] { mainGate, backGate })
            {
                if (gateCell.x < 0)
                {
                    continue;
                }
                CarvePath(gateCell, center, stayOutsideBuildings: true);
                PlaceGateBraziers(fence, gateCell);
            }
            foreach (int tent in tents)
            {
                foreach (Vector2Int doorstep in ExteriorDoorsteps(tent))
                {
                    CarvePath(doorstep, center, stayOutsideBuildings: true);
                }
            }

            // Caisses goa'uld en petits tas contre la palissade, à l'intérieur.
            for (int i = 0, attempt = 0; i < random.Next(3, 6) && attempt < 80; attempt++)
            {
                List<Vector2Int> border = SideCells(fence, AllSides[random.Next(0, 4)]);
                Vector2Int cell = border[random.Next(0, border.Count)];
                if (TryPlacePropCluster(cell, MapLayout.CrateSymbol, random.Next(2, 4), insideSite: true))
                {
                    i++;
                }
            }
        }

        /// <summary>Deux braseros de part et d'autre d'une entrée de la palissade, à l'intérieur.</summary>
        private void PlaceGateBraziers(RectInt fence, Vector2Int gateCell)
        {
            bool alongX = gateCell.y == fence.yMin || gateCell.y == fence.yMax - 1;
            var offset = alongX ? new Vector2Int(2, 0) : new Vector2Int(0, 2);
            TryPlaceProp(gateCell + offset, MapLayout.BrazierSymbol);
            TryPlaceProp(gateCell - offset, MapLayout.BrazierSymbol);
        }

        // ------------------------------------------------------------------
        // e) Avant-poste terrien
        // ------------------------------------------------------------------

        /// <summary>Bâtiments préfabriqués autour d'une cour, toits plats avec échelles, sacs de sable, caisses militaires, fûts.</summary>
        private void BuildEarthOutpost()
        {
            var center = new Vector2Int((int)site.center.x, (int)site.center.y);
            var yard = new RectInt(center.x - 1, center.y - 1, 3, 3);
            occupied.Add(yard);
            entrance = center;
            for (int z = yard.yMin; z < yard.yMax; z++)
            {
                for (int x = yard.xMin; x < yard.xMax; x++)
                {
                    layout.SetPath(x, z, true);
                    Reserve(new Vector2Int(x, z));
                }
            }

            int wanted = Mathf.Clamp(site.width * site.height / 110, 2, 4);
            var buildings = new List<int>();
            for (int attempt = 0; attempt < 300 && buildings.Count < wanted; attempt++)
            {
                int shortSide = random.Next(3, 5), longSide = random.Next(5, 7);
                bool rotate = random.Chance(0.5f);
                if (!TryPickArea(rotate ? longSide : shortSide, rotate ? shortSide : longSide, 1, out RectInt area))
                {
                    continue;
                }
                int index = AddBuilding(area, StructureStyle.Metal, RoofKind.Flat, 2.8f, parapet: false);
                CardinalDirection front = SideFacing(area, center);
                if (PlaceOpening(index, front, EdgeKind.Door).x < 0)
                {
                    PlaceOpeningOnAnySide(index, EdgeKind.Door);
                }
                PlaceLadder(index, Opposite(front));
                PlaceWindows(index, random.Next(2, 4));
                buildings.Add(index);
            }

            foreach (int building in buildings)
            {
                foreach (Vector2Int doorstep in ExteriorDoorsteps(building))
                {
                    CarvePath(doorstep, center, stayOutsideBuildings: true);
                }
                PlacePropsAround(building, random.Next(1, 4), OutpostProps);
            }

            // Sacs de sable : courts murets près du bord du site, tournés vers l'extérieur.
            for (int placed = 0, attempt = 0; placed < random.Next(4, 7) && attempt < 120; attempt++)
            {
                CardinalDirection side = AllSides[random.Next(0, 4)];
                bool alongX = side == CardinalDirection.North || side == CardinalDirection.South;
                int inset = random.Next(1, 3);
                int x = alongX ? random.Next(site.xMin + 1, site.xMax - 3) : side == CardinalDirection.West ? site.xMin + inset : site.xMax - 1 - inset;
                int z = alongX ? (side == CardinalDirection.South ? site.yMin + inset : site.yMax - 1 - inset) : random.Next(site.yMin + 1, site.yMax - 3);
                if (TryPlaceLowWall(new Vector2Int(x, z), alongX, random.Next(2, 4), StructureStyle.Sandbags))
                {
                    placed++;
                }
            }
        }

        // ------------------------------------------------------------------
        // f) Épave d'un al'kesh (étape 138)
        // ------------------------------------------------------------------

        /// <summary>
        /// La coque s'est brisée en deux : la grande soute, murs crevés mais debout, et la poupe, plus abîmée, un peu plus loin. Autour, des
        /// feux, des caisses tombées des soutes et des morceaux de coque ; un sillon mène à l'ouverture principale.
        /// </summary>
        private void BuildCrashedShip()
        {
            CardinalDirection front = SideFacing(site, gate);
            bool frontAlongX = front == CardinalDirection.North || front == CardinalDirection.South;
            int across = Mathf.Min(random.Next(7, 9), (frontAlongX ? site.width : site.height) - 4);
            int deep = Mathf.Min(random.Next(9, 11), (frontAlongX ? site.height : site.width) - 4);
            int hullWidth = frontAlongX ? across : deep, hullDepth = frontAlongX ? deep : across;
            (int fx, int fz) = MapLayout.GetOffset(front);
            // Un peu sur le côté : la poupe trouve sa place de l'autre.
            int aside = random.Chance(0.5f) ? 3 : -3;
            var hull = new RectInt((int)site.center.x - hullWidth / 2 - fx + fz * aside, (int)site.center.y - hullDepth / 2 - fz + fx * aside, hullWidth, hullDepth);
            if (!site.Contains(hull.min) || !site.Contains(hull.max - Vector2Int.one) || !IsFlatFreeArea(hull, 1))
            {
                return;
            }
            int index = AddBuilding(hull, StructureStyle.Metal, RoofKind.None, 3f, parapet: false);
            Vector2Int breach = PlaceOpening(index, front, EdgeKind.None, 3);
            if (breach.x < 0)
            {
                breach = PlaceOpeningOnAnySide(index, EdgeKind.None);
            }
            entrance = breach.x >= 0 ? Step(breach, front) : entrance;
            PlaceOpening(index, AllSides[((int)front + 1 + 2 * random.Next(0, 2)) % 4], EdgeKind.None, 2);
            RuinWalls(index);

            // La soute : ce qui reste de son chargement, contre les murs du fond.
            int depthCount = frontAlongX ? hull.height : hull.width, acrossCount = frontAlongX ? hull.width : hull.height;
            foreach ((int along, int side) in new[] { (depthCount - 2, 1), (depthCount - 2, acrossCount - 2), (depthCount - 4, 1), (depthCount - 5, acrossCount - 2), (3, acrossCount - 2) })
            {
                TryPlaceProp(Local(hull, front, along, side), MapLayout.CrateSymbol, allowInsideBuildings: true);
            }
            TryPlaceProp(Local(hull, front, depthCount / 2, acrossCount / 2), MapLayout.ColumnSymbol, allowInsideBuildings: true);
            CarveAvenue(entrance, front, ruined: true);

            // La poupe, arrachée.
            for (int attempt = 0; attempt < 300; attempt++)
            {
                if (TryPickArea(random.Next(3, 5), random.Next(3, 6), 0, out RectInt stern))
                {
                    int sternIndex = AddBuilding(stern, StructureStyle.Metal, RoofKind.None, 3f, parapet: false);
                    PlaceOpening(sternIndex, SideFacing(stern, hull.center), EdgeKind.None, 2);
                    RuinWalls(sternIndex);
                    TryPlaceProp(new Vector2Int((int)stern.center.x, (int)stern.center.y), MapLayout.CrateSymbol, allowInsideBuildings: true);
                    break;
                }
            }

            ScatterInSite(MapLayout.FirePitSymbol, random.Next(2, 4));
            ScatterInSite(MapLayout.CrateSymbol, random.Next(4, 7));
            ScatterInSite(MapLayout.RockSymbol, random.Next(2, 4));
            PlaceLowWallsInSite(random.Next(3, 5), StructureStyle.Metal);
        }

        // ------------------------------------------------------------------
        // Outils communs aux sites
        // ------------------------------------------------------------------

        /// <summary>Rectangle libre de cette taille dans le site, à distance des autres bâtiments (tiré au hasard).</summary>
        private bool TryPickArea(int areaWidth, int areaDepth, int borderMargin, out RectInt area)
        {
            area = default;
            int minX = site.xMin + borderMargin, maxX = site.xMax - borderMargin - areaWidth;
            int minZ = site.yMin + borderMargin, maxZ = site.yMax - borderMargin - areaDepth;
            if (maxX < minX || maxZ < minZ)
            {
                return false;
            }
            area = new RectInt(random.Next(minX, maxX + 1), random.Next(minZ, maxZ + 1), areaWidth, areaDepth);
            return !OverlapsOccupied(area, BuildingGap) && IsFlatFreeArea(area, 1) && !HasReservedCell(area);
        }

        private bool HasReservedCell(RectInt area)
        {
            for (int z = area.yMin - 1; z <= area.yMax; z++)
            {
                for (int x = area.xMin - 1; x <= area.xMax; x++)
                {
                    if (layout.IsInside(x, z) && (reserved[x, z] || layout.IsPath(x, z)))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private Vector2Int PlaceOpeningOnAnySide(int index, EdgeKind opening)
        {
            foreach (CardinalDirection side in AllSides)
            {
                Vector2Int cell = PlaceOpening(index, side, opening);
                if (cell.x >= 0)
                {
                    return cell;
                }
            }
            return new Vector2Int(-1, -1);
        }

        /// <summary>Cases devant les portes et ouvertures extérieures d'un bâtiment (d'où partent les chemins).</summary>
        private List<Vector2Int> ExteriorDoorsteps(int index)
        {
            var doorsteps = new List<Vector2Int>();
            RectInt area = layout.Structures[index].Area;
            foreach (CardinalDirection side in AllSides)
            {
                foreach (Vector2Int cell in SideCells(area, side))
                {
                    EdgeKind edge = layout.GetEdge(cell.x, cell.y, side).Kind;
                    Vector2Int outside = Step(cell, side);
                    if ((edge == EdgeKind.Door || edge == EdgeKind.None) && layout.IsInside(outside.x, outside.y)
                        && !IsInsideAnyBuilding(outside, -1))
                    {
                        doorsteps.Add(outside);
                    }
                }
            }
            return doorsteps;
        }

        /// <summary>Si aucune maison n'a d'échelle, en ajoute une à la première qui le permet.</summary>
        private void EnsureOneLadder(List<int> buildings)
        {
            foreach (int index in buildings)
            {
                if (layout.Structures[index].HasLadder)
                {
                    return;
                }
            }
            foreach (int index in buildings)
            {
                if (PlaceLadder(index))
                {
                    return;
                }
            }
        }

        /// <summary>Courts murets semés dans le site, hors des bâtiments et des chemins.</summary>
        private void PlaceLowWallsInSite(int count, StructureStyle style)
        {
            for (int placed = 0, attempt = 0; placed < count && attempt < count * 40; attempt++)
            {
                var cell = new Vector2Int(random.Next(site.xMin + 1, site.xMax - 1), random.Next(site.yMin + 1, site.yMax - 1));
                if (TryPlaceLowWall(cell, random.Chance(0.5f), random.Next(2, 5), style))
                {
                    placed++;
                }
            }
        }

        /// <summary>Objets semés au hasard dans le site, hors des bâtiments et des chemins.</summary>
        private void ScatterInSite(char symbol, int count)
        {
            for (int placed = 0, attempt = 0; placed < count && attempt < count * 30; attempt++)
            {
                var cell = new Vector2Int(random.Next(site.xMin, site.xMax), random.Next(site.yMin, site.yMax));
                if (TryPlaceProp(cell, symbol))
                {
                    placed++;
                }
            }
        }

        /// <summary>
        /// Case d'un bâtiment repérée depuis son entrée : depthIndex rangées en partant de l'entrée (0 = contre le mur de façade),
        /// acrossIndex cases le long de la façade.
        /// </summary>
        private static Vector2Int Local(RectInt area, CardinalDirection front, int depthIndex, int acrossIndex)
        {
            switch (front)
            {
                case CardinalDirection.South: return new Vector2Int(area.xMin + acrossIndex, area.yMin + depthIndex);
                case CardinalDirection.North: return new Vector2Int(area.xMax - 1 - acrossIndex, area.yMax - 1 - depthIndex);
                case CardinalDirection.West: return new Vector2Int(area.xMin + depthIndex, area.yMax - 1 - acrossIndex);
                default: return new Vector2Int(area.xMax - 1 - depthIndex, area.yMin + acrossIndex);
            }
        }
    }
}
