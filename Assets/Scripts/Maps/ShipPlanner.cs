using System;
using System.Collections.Generic;
using DoorToHeaven.Grid;
using RectInt = UnityEngine.RectInt;
using Vector2Int = UnityEngine.Vector2Int;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Plan de l'intérieur d'un vaisseau goa'uld (ha'tak, étape 84), utilisé par MapGenerator à la place du relief, des arbres et du site.
    /// Au sud, la soute où se trouve la porte des étoiles ; une coursive ; un pont central qui change d'une mission à l'autre (nef, hangar
    /// ou deux coursives) ; une deuxième coursive ; au nord, la salle du trône, gardée, où se trouve l'objectif.
    /// Les ennemis, l'objectif et les caches sont placés ensuite par MapGenerator, comme sur une planète.
    /// Les salles sont écrites en cases (x vers l'est, z vers le nord), sans la marge autour de la carte.
    /// </summary>
    internal sealed class ShipPlanner
    {
        public const int Width = InnerWidth + 2 * InteriorDraft.Margin;
        public const int Depth = InnerDepth + 2 * InteriorDraft.Margin;
        public const float WallHeight = 2.6f;
        /// <summary>Distance entre l'arrivée et un groupe d'ennemis : moins que dehors, les murs cachent l'escouade.</summary>
        public const int MinEnemyDistance = 14;

        private const int InnerWidth = 41;
        private const int InnerDepth = 46;
        private const int Middle = InnerWidth / 2;

        /// <summary>Ce qu'il y a au milieu du vaisseau.</summary>
        internal enum MiddleDeck
        {
            /// <summary>Une large nef à colonnes, des salles des deux côtés.</summary>
            Nave = 0,
            /// <summary>Un grand hangar entre deux coursives.</summary>
            Hangar = 1,
            /// <summary>Deux coursives autour de deux grandes salles.</summary>
            TwinCorridors = 2
        }

        private static readonly RectInt GateHold = new RectInt(11, 0, 19, 14);
        private static readonly RectInt LowerCorridor = new RectInt(0, 14, InnerWidth, 3);
        private static readonly RectInt UpperCorridor = new RectInt(0, 31, InnerWidth, 3);
        private static readonly RectInt ThroneRoom = new RectInt(10, 34, 21, 12);

        /// <summary>Case du centre de la porte des étoiles, sur la carte ; elle regarde vers le nord.</summary>
        public static readonly Vector2Int GateCell = new Vector2Int(Middle + InteriorDraft.Margin, 3 + InteriorDraft.Margin);

        /// <summary>Le pont d'arrivée, en cases de la carte : aucun groupe d'ennemis n'y attend.</summary>
        public static readonly RectInt LowerDeck = new RectInt(0, 0, Width, LowerCorridor.yMin + InteriorDraft.Margin);

        private readonly InteriorDraft draft;
        private readonly MapRandom random;
        private readonly List<(RectInt area, int objects)> furnished = new List<(RectInt, int)>();

        public MiddleDeck Deck { get; }

        public ShipPlanner(MapLayout layout, MapRandom mapRandom)
        {
            random = mapRandom;
            Deck = (MiddleDeck)random.Next(0, 3);
            draft = new InteriorDraft(layout, random, InnerWidth, random.Chance(0.5f), StructureStyle.Temple, WallHeight);
        }

        /// <summary>Salles, coursives, portes. Le site gardé est la salle du trône.</summary>
        public void BuildRooms()
        {
            AddCorridor(LowerCorridor, 4);
            AddCorridor(UpperCorridor, 4);
            BuildLowerDeck();
            switch (Deck)
            {
                case MiddleDeck.Nave: BuildNave(); break;
                case MiddleDeck.Hangar: BuildHangar(); break;
                default: BuildTwinCorridors(); break;
            }
            BuildUpperDeck();
            draft.WallAround(new RectInt(0, 0, InnerWidth, InnerDepth), 0); // la coque
            draft.Layout.SetSite(SiteKind.GoauldShip, draft.Area(ThroneRoom));
        }

        // ------------------------------------------------------------------
        // Salles
        // ------------------------------------------------------------------

        /// <summary>La soute de la porte, un couloir et deux petites salles de chaque côté.</summary>
        private void BuildLowerDeck()
        {
            AddRoom(GateHold, 6);
            OpenWide(Middle, GateHold.yMax - 1, CardinalDirection.North, EdgeKind.Door);
            foreach (bool east in new[] { false, true })
            {
                AddCorridor(Flip(new RectInt(8, 0, 3, 14), east), 2);
                AddRoom(Flip(new RectInt(0, 0, 8, 7), east), 4);
                AddRoom(Flip(new RectInt(0, 7, 8, 7), east), 4);
                foreach (int z in new[] { 6, 7 })
                {
                    Door(11, z, CardinalDirection.West, east);
                }
                Door(7, 3, CardinalDirection.East, east);
                Door(7, 10, CardinalDirection.East, east);
                MaybeDoor(4, 6, CardinalDirection.North, east); // entre les deux petites salles
                MaybeDoor(4, 13, CardinalDirection.North, east); // vers la coursive
            }
        }

        /// <summary>La nef : une allée large de 7 cases, bordée de colonnes, et quatre salles de chaque côté.</summary>
        private void BuildNave()
        {
            var nave = new RectInt(17, 17, 7, 14);
            AddCorridor(nave, 5);
            foreach (bool east in new[] { false, true })
            {
                foreach (int z in new[] { 17, 24 })
                {
                    AddRoom(Flip(new RectInt(8, z, 9, 7), east), 5);
                    AddRoom(Flip(new RectInt(0, z, 8, 7), east), 4);
                    Door(16, z + 3, CardinalDirection.East, east);
                    MaybeDoor(7, z + 3, CardinalDirection.East, east); // entre les deux salles
                }
                Door(4, 17, CardinalDirection.South, east);
                Door(4, 30, CardinalDirection.North, east);
                MaybeDoor(12, 17, CardinalDirection.South, east);
                MaybeDoor(12, 30, CardinalDirection.North, east);
                foreach (int z in new[] { 19, 24, 28 })
                {
                    PlaceColumn(18, z, east);
                }
            }
        }

        /// <summary>Le hangar : une grande salle ouverte sur les deux coursives, et des salles de service.</summary>
        private void BuildHangar()
        {
            var hangar = new RectInt(10, 17, 21, 14);
            AddRoom(hangar, 14);
            OpenWide(Middle, hangar.yMin, CardinalDirection.South, EdgeKind.None);
            OpenWide(Middle, hangar.yMax - 1, CardinalDirection.North, EdgeKind.None);
            foreach (bool east in new[] { false, true })
            {
                AddCorridor(Flip(new RectInt(7, 17, 3, 14), east), 2);
                foreach (int z in new[] { 17, 24 })
                {
                    AddRoom(Flip(new RectInt(0, z, 7, 7), east), 4);
                    Door(6, z + 3, CardinalDirection.East, east);
                }
                foreach (int z in new[] { 23, 24 })
                {
                    Door(10, z, CardinalDirection.West, east);
                }
                MaybeDoor(3, 23, CardinalDirection.North, east);
                PlaceColumn(14, 20, east);
                PlaceColumn(14, 27, east);
            }
        }

        /// <summary>Deux coursives, deux grandes salles au milieu, des salles plus profondes sur les bords.</summary>
        private void BuildTwinCorridors()
        {
            foreach (int z in new[] { 17, 24 })
            {
                AddRoom(new RectInt(13, z, 15, 7), 7);
            }
            OpenWide(Middle, 17, CardinalDirection.South, EdgeKind.Door);
            OpenWide(Middle, 30, CardinalDirection.North, EdgeKind.Door);
            foreach (bool east in new[] { false, true })
            {
                AddCorridor(Flip(new RectInt(10, 17, 3, 14), east), 2);
                Door(16, 23, CardinalDirection.North, east); // entre les deux grandes salles
                foreach (int z in new[] { 17, 24 })
                {
                    AddRoom(Flip(new RectInt(0, z, 10, 7), east), 5);
                    Door(9, z + 3, CardinalDirection.East, east);
                    MaybeDoor(13, z + 3, CardinalDirection.West, east);
                }
                MaybeDoor(5, 23, CardinalDirection.North, east);
                MaybeDoor(5, 17, CardinalDirection.South, east);
                MaybeDoor(5, 30, CardinalDirection.North, east);
                PlaceColumn(17, 20, east);
                PlaceColumn(17, 27, east);
            }
        }

        /// <summary>La salle du trône : une grande entrée au sud, deux entrées de côté, des colonnes, des braseros et des statues.</summary>
        private void BuildUpperDeck()
        {
            AddRoom(ThroneRoom, 8);
            OpenWide(Middle, ThroneRoom.yMin, CardinalDirection.South, EdgeKind.Door);
            foreach (bool east in new[] { false, true })
            {
                AddCorridor(Flip(new RectInt(7, 34, 3, 12), east), 2);
                foreach (int z in new[] { 34, 40 })
                {
                    AddRoom(Flip(new RectInt(0, z, 7, 6), east), 3);
                    Door(6, z + 3, CardinalDirection.East, east);
                }
                foreach (int z in new[] { 39, 40 })
                {
                    Door(10, z, CardinalDirection.West, east);
                }
                PlaceColumn(14, 37, east);
                PlaceColumn(14, 42, east);
                Decorate(17, 44, east, MapLayout.StatueSymbol);
                Decorate(12, 35, east, MapLayout.BrazierSymbol);
            }
        }

        // ------------------------------------------------------------------
        // Outils : le vaisseau est symétrique, chaque salle a sa jumelle de l'autre côté
        // ------------------------------------------------------------------

        private void AddRoom(RectInt area, int objects)
        {
            draft.AddRoom(area, true);
            furnished.Add((area, objects));
        }

        private void AddCorridor(RectInt area, int objects)
        {
            draft.AddRoom(area, false);
            furnished.Add((area, objects));
        }

        private static RectInt Flip(RectInt area, bool east) => east ? new RectInt(InnerWidth - area.xMax, area.y, area.width, area.height) : area;

        private static int Flip(int x, bool east) => east ? InnerWidth - 1 - x : x;

        private static CardinalDirection Flip(CardinalDirection side, bool east)
        {
            return !east ? side
                : side == CardinalDirection.East ? CardinalDirection.West
                : side == CardinalDirection.West ? CardinalDirection.East
                : side;
        }

        private readonly List<(int x, int z, CardinalDirection side, EdgeKind kind)> passages = new List<(int, int, CardinalDirection, EdgeKind)>();
        private readonly List<(Vector2Int cell, char symbol)> fixtures = new List<(Vector2Int, char)>();

        private void Door(int x, int z, CardinalDirection side, bool east) => passages.Add((Flip(x, east), z, Flip(side, east), EdgeKind.Door));

        /// <summary>Une porte qui existe une fois sur deux : les détours changent d'un vaisseau à l'autre.</summary>
        private void MaybeDoor(int x, int z, CardinalDirection side, bool east)
        {
            if (random.Chance(0.5f))
            {
                Door(x, z, side, east);
            }
        }

        /// <summary>Un passage large de 3 cases (triple porte, ou ouverture).</summary>
        private void OpenWide(int x, int z, CardinalDirection side, EdgeKind kind)
        {
            for (int offset = -1; offset <= 1; offset++)
            {
                passages.Add((x + offset, z, side, kind));
            }
        }

        private void PlaceColumn(int x, int z, bool east) => Decorate(x, z, east, MapLayout.ColumnSymbol);

        private void Decorate(int x, int z, bool east, char symbol) => fixtures.Add((draft.Cell(Flip(x, east), z), symbol));

        // ------------------------------------------------------------------
        // Portes et objets, quand tous les murs sont là
        // ------------------------------------------------------------------

        /// <summary>
        /// Ouvre les portes, puis pose les colonnes, les caisses et les tonneaux. arrivalCell : une case de la zone d'arrivée ;
        /// keepClear : les cases où rien ne doit être posé (autour de la porte des étoiles).
        /// </summary>
        public void Furnish(Vector2Int arrivalCell, Func<Vector2Int, bool> keepClear)
        {
            foreach ((int x, int z, CardinalDirection side, EdgeKind kind) in passages)
            {
                draft.AddPassage(x, z, side, kind);
            }
            draft.ReachStart = arrivalCell;
            foreach (Vector2Int cell in draft.CellsOf(GateHold))
            {
                if (keepClear(cell))
                {
                    draft.Reserved.Add(cell);
                }
            }
            foreach ((Vector2Int cell, char symbol) in fixtures)
            {
                draft.TryPlace(cell, symbol);
            }
            foreach ((RectInt area, int objects) in furnished)
            {
                draft.Scatter(area, objects);
            }
        }
    }
}
