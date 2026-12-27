using System;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Grid;
using Vector2Int = UnityEngine.Vector2Int;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Générateur de cartes de mission (étape 40). À partir des réglages et d'une graine, il remplit un plan (MapLayout) :
    /// 1. la porte des étoiles près d'un bord, tournée vers l'intérieur, avec la zone d'arrivée devant elle et le DHD à côté ;
    /// 2. le relief (collines de 1 ou 2 niveaux tirées d'un bruit, lissées, sans plateau minuscule) ;
    /// 3. des rampes pour monter sur chaque plateau ; une partie de la carte inaccessible est aplanie ;
    /// 4. l'eau ou la lave (étape 40c : mares, mer le long d'un bord, coulées de lave), sans couper la carte ;
    /// 5. les arbres (en bosquets) et les rochers, sans jamais fermer un passage ;
    /// 6. les groupes d'ennemis, loin de la zone d'arrivée (plus loin que la vue des soldats) et éloignés entre eux,
    ///    de préférence près d'une couverture.
    /// 7. l'objectif de la mission dans le site (étape 40d : artefact, prisonnier ou générateur ; rien pour une élimination).
    /// Étape 84 : à bord d'un vaisseau goa'uld, les étapes 1 à 5 sont remplacées par le plan des salles (ShipPlanner).
    /// La même graine et les mêmes réglages donnent toujours la même carte. Aucune dépendance à la scène : testable seul.
    /// </summary>
    public static partial class MapGenerator
    {
        /// <summary>Distance entre la rangée de la porte et le bord de la carte derrière elle.</summary>
        public const int GateEdgeMargin = 4;
        /// <summary>Étape 40c : une partie de la carte coupée par l'eau ou la lave, de cette taille au plus (en cases), est noyée ;
        /// une plus grande reçoit un gué.</summary>
        public const int MaxFloodedIsland = 30;
        /// <summary>Écart de hauteur franchissable entre deux cases voisines (même valeur que la grille tactique).</summary>
        public const float MaxStepHeight = 0.6f;

        // Zone d'arrivée devant la porte, en coordonnées de la porte : a = cases devant l'anneau, b = cases sur le côté.
        private const int ZoneFirstRow = 2;
        private const int ZoneLastRow = 5;
        private const int ZoneHalfWidth = 3;
        private const int DialDeviceRow = 3;
        private const int DialDeviceSide = 6;
        // Zone gardée plate (pas de colline) et zone sans obstacle autour de la porte.
        private const int FlatLastRow = 9;
        private const int FlatHalfWidth = 8;
        private const int ClearFirstRow = -1;
        private const int ClearLastRow = 6;
        private const int ClearHalfWidth = 5;

        /// <summary>Positions de départ des soldats 1 à 9 dans la zone d'arrivée (a, b), espacées comme sur ForestTest.</summary>
        private static readonly (int a, int b)[] SoldierPattern =
        {
            (3, -1), (3, 1), (4, -2), (4, 2), (3, -3), (3, 3), (4, 0), (5, -1), (5, 1)
        };

        /// <summary>Défense (étape 49) : rayon de la zone de déploiement autour de l'objectif, en pas.</summary>
        public const int DefenseRadius = 6;

        private static readonly (int dx, int dz)[] Directions = { (0, 1), (1, 0), (0, -1), (-1, 0) };

        /// <summary>Génère une carte. Lève une InvalidOperationException si le plan obtenu n'est pas valide (ne devrait pas arriver).</summary>
        public static MapLayout Generate(MapGenerationSettings settings, int seed)
        {
            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            var generation = new Generation(settings, seed);
            if (settings.Site == SiteKind.GoauldShip)
            {
                generation.BuildShip(); // étape 84 : un intérieur, ni relief ni végétation
            }
            else
            {
                generation.PlaceGate();
                generation.ChooseSite();
                generation.BuildRelief();
                generation.PlaceRamps();
                generation.EnsureEverythingReachable();
                generation.BuildSite();
                generation.PlaceLiquids();
                generation.PlaceObstacles();
                generation.OpenClosedPassages();
                generation.OpenWalledPockets();
            }
            generation.PlaceArrival();
            generation.PlaceEnemies();
            generation.PlaceObjective();
            generation.PlaceDefenders();
            generation.PlaceAmbush();
            generation.PlaceCaches();
            generation.PlaceVillagers();
            generation.PlaceInhabitants();

            List<string> errors = generation.Layout.Validate();
            if (errors.Count > 0)
            {
                throw new InvalidOperationException($"Carte générée invalide (graine {seed}) : {string.Join(" ; ", errors)}");
            }
            return generation.Layout;
        }

        /// <summary>Direction de la rampe pour un pas (dx, dz) vers le haut.</summary>
        private static RampDirection ToRamp(int dx, int dz)
        {
            if (dz > 0) return RampDirection.North;
            if (dx > 0) return RampDirection.East;
            if (dz < 0) return RampDirection.South;
            return RampDirection.West;
        }

        /// <summary>Une génération en cours : le plan et les zones réservées.</summary>
        private sealed partial class Generation
        {
            private readonly MapGenerationSettings settings;
            private readonly MapRandom random;
            private readonly int seed;
            private readonly int width;
            private readonly int depth;
            private readonly bool[,] keepFlat;
            private readonly bool[,] keepClear;
            private readonly bool[,] enemyCells;
            private readonly int[,] distances;
            private float[,] zoneDistances;
            private readonly Queue<Vector2Int> frontier = new Queue<Vector2Int>();
            private readonly List<Vector2Int> zone = new List<Vector2Int>();
            private SitePlanner sitePlanner;

            // Repère de la porte : case du centre, direction « devant » (fx, fz) et « à droite » (rx, rz).
            private int gateX, gateZ, fx, fz, rx, rz;

            public MapLayout Layout { get; }

            public Generation(MapGenerationSettings generationSettings, int generationSeed)
            {
                settings = generationSettings;
                seed = generationSeed;
                random = new MapRandom(generationSeed);
                width = Math.Max(MapGenerationSettings.MinSize, settings.Width);
                depth = Math.Max(MapGenerationSettings.MinSize, settings.Depth);
                Layout = MapLayout.CreateEmpty(width, depth);
                keepFlat = new bool[width, depth];
                keepClear = new bool[width, depth];
                enemyCells = new bool[width, depth];
                distances = new int[width, depth];
            }

            private (int x, int z) GateCell(int a, int b) => (gateX + fx * a + rx * b, gateZ + fz * a + rz * b);

            // ------------------------------------------------------------------
            // 1. Porte, zone d'arrivée, DHD
            // ------------------------------------------------------------------

            public void PlaceGate()
            {
                var facing = (CardinalDirection)random.Next(0, 4);
                (fx, fz) = MapLayout.GetOffset(facing);
                // « À droite » quand on regarde vers l'intérieur de la carte.
                (rx, rz) = (fz, -fx);

                bool alongX = facing == CardinalDirection.North || facing == CardinalDirection.South;
                int side = alongX ? width : depth;
                int across = random.Next(side * 3 / 10, side * 7 / 10 + 1);
                switch (facing)
                {
                    case CardinalDirection.North: gateX = across; gateZ = GateEdgeMargin; break;
                    case CardinalDirection.South: gateX = across; gateZ = depth - 1 - GateEdgeMargin; break;
                    case CardinalDirection.East: gateX = GateEdgeMargin; gateZ = across; break;
                    default: gateX = width - 1 - GateEdgeMargin; gateZ = across; break;
                }
                Layout.SetGate(gateX, gateZ, facing);
                ReserveGateArea();
            }

            /// <summary>Zone plate et zone libre autour de la porte, DHD, cases de la zone d'arrivée.</summary>
            private void ReserveGateArea()
            {
                for (int a = -GateEdgeMargin; a <= FlatLastRow; a++)
                {
                    for (int b = -FlatHalfWidth; b <= FlatHalfWidth; b++)
                    {
                        Mark(keepFlat, GateCell(a, b));
                    }
                }
                for (int a = ClearFirstRow; a <= ClearLastRow; a++)
                {
                    for (int b = -ClearHalfWidth; b <= ClearHalfWidth; b++)
                    {
                        Mark(keepClear, GateCell(a, b));
                    }
                }

                // Le DHD, d'un côté de la zone d'arrivée, avec un peu d'espace autour.
                int dialSide = random.Chance(0.5f) ? DialDeviceSide : -DialDeviceSide;
                (int dialX, int dialZ) = GateCell(DialDeviceRow, dialSide);
                if (Layout.IsInside(dialX, dialZ))
                {
                    Layout.SetDialDevice(dialX, dialZ);
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            Mark(keepClear, (dialX + dx, dialZ + dz));
                        }
                    }
                }

                for (int a = ZoneFirstRow; a <= ZoneLastRow; a++)
                {
                    for (int b = -ZoneHalfWidth; b <= ZoneHalfWidth; b++)
                    {
                        (int x, int z) = GateCell(a, b);
                        if (Layout.IsInside(x, z))
                        {
                            zone.Add(new Vector2Int(x, z));
                        }
                    }
                }
            }

            private void Mark(bool[,] mask, (int x, int z) cell)
            {
                if (Layout.IsInside(cell.x, cell.z))
                {
                    mask[cell.x, cell.z] = true;
                }
            }

            /// <summary>
            /// Étape 84 : l'intérieur d'un vaisseau goa'uld (ShipPlanner) à la place de tout ce qui se trouve sur une planète. La salle du trône
            /// est le site : ses gardes et l'objectif y sont placés, les autres groupes restent dehors.
            /// </summary>
            public void BuildShip()
            {
                (fx, fz) = (0, 1);
                (rx, rz) = (1, 0);
                (gateX, gateZ) = (ShipPlanner.GateCell.x, ShipPlanner.GateCell.y);
                Layout.SetGate(gateX, gateZ, CardinalDirection.North);
                ReserveGateArea();
                var planner = new ShipPlanner(Layout, random);
                planner.BuildRooms();
                planner.Furnish(zone[0], cell => keepClear[cell.x, cell.y]);
                // Les groupes dispersés n'attendent ni dans la salle du trône (elle a ses gardes), ni autour de la soute d'arrivée.
                foreach (UnityEngine.RectInt area in new[] { Layout.SiteArea, ShipPlanner.LowerDeck })
                {
                    foreach (Vector2Int cell in area.allPositionsWithin)
                    {
                        keepClear[cell.x, cell.y] = true;
                    }
                }
            }

            // ------------------------------------------------------------------
            // 1 bis. Site principal (étape 40b) : choisi avant le relief pour rester plat
            // ------------------------------------------------------------------

            /// <summary>Emplacement du site principal, loin de la porte (rien si les réglages n'en demandent pas).</summary>
            public void ChooseSite()
            {
                sitePlanner = new SitePlanner(Layout, random, keepFlat, keepClear, (fromX, fromZ, toX, toZ) => CanStep(fromX, fromZ, toX, toZ))
                {
                    VillageStoneShare = settings.VillageStoneShare,
                    VillageAdobeShare = settings.VillageAdobeShare,
                    VillageWoodShare = settings.VillageWoodShare
                };
                sitePlanner.ChooseSite(settings.Site, new Vector2Int(gateX, gateZ));
            }

            /// <summary>
            /// Bâtiments, murs, objets et chemins du site, éléments isolés ailleurs, puis chemin de la zone d'arrivée au site.
            /// Une carte sans site (réglages des tests) n'en reçoit aucun : ses tirages restent ceux d'avant l'étape 40b.
            /// </summary>
            public void BuildSite()
            {
                if (sitePlanner == null || sitePlanner.Kind == SiteKind.None)
                {
                    return;
                }
                sitePlanner.BuildSite();
                sitePlanner.PlaceIsolatedStructures(Math.Max(0, settings.IsolatedStructureCount));
                sitePlanner.PlaceDepot(settings.DepotClusterCount); // étape 93
                (int x, int z) = GateCell(ZoneLastRow + 1, 0);
                sitePlanner.CarveMainPath(new Vector2Int(x, z));
            }

            // ------------------------------------------------------------------
            // 2. Relief
            // ------------------------------------------------------------------

            public void BuildRelief()
            {
                int maxLevel = Math.Max(0, Math.Min(MapLayout.MaxLevel, settings.MaxLevel));
                if (maxLevel == 0 || settings.HillCoverage <= 0f)
                {
                    return;
                }

                float scale = Math.Max(2f, settings.ReliefScale);
                var noise = new float[width, depth];
                var values = new List<float>(width * depth);
                for (int z = 0; z < depth; z++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        float value = 0.65f * ValueNoise(x / scale, z / scale, 11) + 0.35f * ValueNoise(x * 2f / scale, z * 2f / scale, 12);
                        noise[x, z] = value;
                        if (!keepFlat[x, z])
                        {
                            values.Add(value);
                        }
                    }
                }
                if (values.Count == 0)
                {
                    return;
                }
                values.Sort();

                // Seuils : la part demandée de la carte monte au niveau 1, une partie de celle-ci au niveau 2, etc.
                var thresholds = new float[maxLevel + 1];
                int start = Clamp((int)((1f - Clamp01(settings.HillCoverage)) * values.Count), 0, values.Count - 1);
                thresholds[1] = values[start];
                for (int level = 2; level <= maxLevel; level++)
                {
                    int above = values.Count - start;
                    start = Clamp(start + (int)((1f - Clamp01(settings.HighGroundShare)) * above), start, values.Count - 1);
                    thresholds[level] = values[start];
                }

                for (int z = 0; z < depth; z++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        int level = 0;
                        if (!keepFlat[x, z])
                        {
                            while (level < maxLevel && noise[x, z] >= thresholds[level + 1])
                            {
                                level++;
                            }
                        }
                        Layout.SetLevel(x, z, level);
                    }
                }

                // Lissage niveau par niveau : pas de crête ni de creux d'une case.
                for (int level = 1; level <= maxLevel; level++)
                {
                    var mask = new bool[width, depth];
                    for (int z = 0; z < depth; z++)
                    {
                        for (int x = 0; x < width; x++)
                        {
                            mask[x, z] = Layout.GetLevel(x, z) >= level;
                        }
                    }
                    mask = Smooth(Smooth(mask));
                    for (int z = 0; z < depth; z++)
                    {
                        for (int x = 0; x < width; x++)
                        {
                            int current = Layout.GetLevel(x, z);
                            bool raised = mask[x, z] && !keepFlat[x, z] && current >= level - 1;
                            Layout.SetLevel(x, z, raised ? Math.Max(current, level) : Math.Min(current, level - 1));
                        }
                    }
                }

                // Plateaux trop petits aplanis, du plus haut au plus bas.
                for (int level = maxLevel; level >= 1; level--)
                {
                    foreach (List<Vector2Int> plateau in FindRegions(cell => Layout.GetLevel(cell.x, cell.y) >= level))
                    {
                        if (plateau.Count < settings.MinPlateauArea)
                        {
                            foreach (Vector2Int cell in plateau)
                            {
                                Layout.SetLevel(cell.x, cell.y, level - 1);
                            }
                        }
                    }
                }
            }

            /// <summary>Lissage « automate cellulaire » : une case suit la majorité de ses 8 voisines.</summary>
            private bool[,] Smooth(bool[,] mask)
            {
                var result = new bool[width, depth];
                for (int z = 0; z < depth; z++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        int count = 0;
                        for (int dz = -1; dz <= 1; dz++)
                        {
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                if ((dx != 0 || dz != 0) && Layout.IsInside(x + dx, z + dz) && mask[x + dx, z + dz])
                                {
                                    count++;
                                }
                            }
                        }
                        result[x, z] = count >= 5 || (count >= 3 && mask[x, z]);
                    }
                }
                return result;
            }

            /// <summary>Bruit de valeur (valeurs fixes aux coins d'une grille, interpolées en douceur) : collines et bosquets.</summary>
            private float ValueNoise(float x, float z, int salt)
            {
                int x0 = (int)Math.Floor(x);
                int z0 = (int)Math.Floor(z);
                float tx = SmoothStep(x - x0);
                float tz = SmoothStep(z - z0);
                float v00 = MapRandom.Hash01(x0, z0, seed, salt);
                float v10 = MapRandom.Hash01(x0 + 1, z0, seed, salt);
                float v01 = MapRandom.Hash01(x0, z0 + 1, seed, salt);
                float v11 = MapRandom.Hash01(x0 + 1, z0 + 1, seed, salt);
                float bottom = v00 + (v10 - v00) * tx;
                float top = v01 + (v11 - v01) * tx;
                return bottom + (top - bottom) * tz;
            }

            // ------------------------------------------------------------------
            // 3. Rampes et accès
            // ------------------------------------------------------------------

            public void PlaceRamps()
            {
                int maxLevel = Math.Min(MapLayout.MaxLevel, Math.Max(0, settings.MaxLevel));
                for (int iteration = 0; iteration < 8; iteration++)
                {
                    bool changed = false;
                    for (int level = 1; level <= maxLevel; level++)
                    {
                        foreach (List<Vector2Int> plateau in FindRegions(cell => Layout.GetLevel(cell.x, cell.y) >= level
                            && Layout.GetRamp(cell.x, cell.y) == RampDirection.None))
                        {
                            if (HasRampInto(plateau, level))
                            {
                                continue;
                            }
                            List<(int x, int z, RampDirection direction)> candidates = FindRampCandidates(plateau, level);
                            if (candidates.Count == 0)
                            {
                                // Aucun accès possible : le plateau descend d'un niveau.
                                foreach (Vector2Int cell in plateau)
                                {
                                    Layout.SetLevel(cell.x, cell.y, Layout.GetLevel(cell.x, cell.y) - 1);
                                }
                                changed = true;
                                continue;
                            }
                            int wanted = Math.Min(3, 1 + plateau.Count / 70);
                            var chosen = new List<(int x, int z)>();
                            for (int attempt = 0; attempt < candidates.Count * 2 && chosen.Count < wanted; attempt++)
                            {
                                var candidate = candidates[random.Next(0, candidates.Count)];
                                if (!CanStillPlaceRamp(candidate.x, candidate.z, candidate.direction) || IsNear(chosen, candidate.x, candidate.z, 6))
                                {
                                    continue;
                                }
                                Layout.SetRamp(candidate.x, candidate.z, candidate.direction);
                                chosen.Add((candidate.x, candidate.z));
                            }
                        }
                    }
                    if (!changed)
                    {
                        return;
                    }
                }
            }

            private bool HasRampInto(List<Vector2Int> plateau, int level)
            {
                foreach (Vector2Int cell in plateau)
                {
                    foreach ((int dx, int dz) in Directions)
                    {
                        int x = cell.x - dx, z = cell.y - dz;
                        if (Layout.IsInside(x, z) && Layout.GetRamp(x, z) == ToRamp(dx, dz) && Layout.GetLevel(x, z) == level - 1
                            && Layout.GetLevel(cell.x, cell.y) == level)
                        {
                            return true;
                        }
                    }
                }
                return false;
            }

            private List<(int x, int z, RampDirection direction)> FindRampCandidates(List<Vector2Int> plateau, int level)
            {
                var candidates = new List<(int x, int z, RampDirection direction)>();
                foreach (Vector2Int high in plateau)
                {
                    if (Layout.GetLevel(high.x, high.y) != level)
                    {
                        continue;
                    }
                    foreach ((int dx, int dz) in Directions)
                    {
                        // La rampe est juste devant la falaise, la case du bas juste avant la rampe.
                        int rampX = high.x - dx, rampZ = high.y - dz;
                        RampDirection direction = ToRamp(dx, dz);
                        if (CanStillPlaceRamp(rampX, rampZ, direction))
                        {
                            candidates.Add((rampX, rampZ, direction));
                        }
                    }
                }
                return candidates;
            }

            /// <summary>Une rampe est possible ici : bas et haut de la rampe libres, niveaux N et N+1, rien de réservé.</summary>
            private bool CanStillPlaceRamp(int x, int z, RampDirection direction)
            {
                var (dx, dz) = MapLayout.GetRampOffset(direction);
                int lowX = x - dx, lowZ = z - dz, highX = x + dx, highZ = z + dz;
                if (!Layout.IsInside(lowX, lowZ) || !Layout.IsInside(highX, highZ) || !Layout.IsInside(x, z))
                {
                    return false;
                }
                int baseLevel = Layout.GetLevel(lowX, lowZ);
                if (Layout.GetLevel(x, z) != baseLevel || Layout.GetLevel(highX, highZ) != baseLevel + 1)
                {
                    return false;
                }
                if (Layout.GetRamp(x, z) != RampDirection.None || Layout.GetRamp(lowX, lowZ) != RampDirection.None
                    || Layout.GetRamp(highX, highZ) != RampDirection.None)
                {
                    return false;
                }
                if (keepClear[x, z] || keepClear[lowX, lowZ] || Layout.IsGateFootprint(lowX, lowZ) || IsRampEnd(x, z))
                {
                    return false;
                }
                return true;
            }

            /// <summary>Vrai si la case est le bas ou le haut d'une rampe existante (une autre rampe ne peut pas s'y coller).</summary>
            private bool IsRampEnd(int x, int z)
            {
                foreach ((int dx, int dz) in Directions)
                {
                    int nx = x + dx, nz = z + dz;
                    if (!Layout.IsInside(nx, nz))
                    {
                        continue;
                    }
                    RampDirection ramp = Layout.GetRamp(nx, nz);
                    if (ramp == RampDirection.None)
                    {
                        continue;
                    }
                    var (rdx, rdz) = MapLayout.GetRampOffset(ramp);
                    // La voisine est une rampe qui monte vers cette case, ou qui part de cette case.
                    if ((rdx == -dx && rdz == -dz) || (rdx == dx && rdz == dz))
                    {
                        return true;
                    }
                }
                return false;
            }

            private static bool IsNear(List<(int x, int z)> cells, int x, int z, int distance)
            {
                foreach ((int cx, int cz) in cells)
                {
                    if (Math.Abs(cx - x) + Math.Abs(cz - z) < distance)
                    {
                        return true;
                    }
                }
                return false;
            }

            /// <summary>
            /// Toute case praticable doit pouvoir être atteinte depuis la zone d'arrivée. Une partie isolée prend la hauteur
            /// de ses voisines accessibles (une cuvette fermée est comblée, un plateau sans rampe est aplani).
            /// </summary>
            public void EnsureEverythingReachable()
            {
                // Étape 40c (canyon) : d'abord, chaque partie isolée qui peut l'être est reliée au reste par une nouvelle rampe.
                // Sans ce réglage, aucun tirage n'est fait ici : les cartes d'avant ne changent pas.
                if (settings.ConnectIsolatedHighGround)
                {
                    for (int attempt = 0; attempt < MaxConnectingRamps; attempt++)
                    {
                        ComputeDistances();
                        List<List<Vector2Int>> cut = FindRegions(cell => IsWalkable(cell.x, cell.y) && distances[cell.x, cell.y] < 0);
                        if (cut.Count == 0 || !cut.Exists(TryConnectWithRamp))
                        {
                            break;
                        }
                    }
                }

                for (int iteration = 0; iteration < 20; iteration++)
                {
                    ComputeDistances();
                    List<List<Vector2Int>> isolated = FindRegions(cell => IsWalkable(cell.x, cell.y) && distances[cell.x, cell.y] < 0);
                    if (isolated.Count == 0)
                    {
                        return;
                    }
                    foreach (List<Vector2Int> region in isolated)
                    {
                        int level = MostCommonReachableNeighborLevel(region);
                        foreach (Vector2Int cell in region)
                        {
                            Layout.SetRamp(cell.x, cell.y, RampDirection.None);
                            if (level >= 0)
                            {
                                Layout.SetLevel(cell.x, cell.y, level);
                            }
                        }
                        RemoveBrokenRamps();
                    }
                }
            }

            /// <summary>Nombre de rampes ajoutées au plus pour relier les parties isolées (canyon, étape 40c).</summary>
            private const int MaxConnectingRamps = 40;

            /// <summary>
            /// Étape 40c (canyon) : pose une rampe entre la partie accessible et cette partie isolée, dans un sens ou dans l'autre
            /// (montée vers une hauteur isolée, ou sortie d'une cuvette). Faux si aucune rampe n'est possible.
            /// </summary>
            private bool TryConnectWithRamp(List<Vector2Int> region)
            {
                var inRegion = new bool[width, depth];
                foreach (Vector2Int cell in region)
                {
                    inRegion[cell.x, cell.y] = true;
                }
                var candidates = new List<(int x, int z, RampDirection direction)>();
                for (int z = 0; z < depth; z++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        // (x, z) : le haut de la rampe ; la rampe et son bas sont devant lui, dans la direction opposée.
                        bool highInRegion = inRegion[x, z];
                        bool highReachable = distances[x, z] >= 0;
                        if (!highInRegion && !highReachable)
                        {
                            continue;
                        }
                        foreach ((int dx, int dz) in Directions)
                        {
                            int rampX = x - dx, rampZ = z - dz, lowX = x - 2 * dx, lowZ = z - 2 * dz;
                            if (!Layout.IsInside(lowX, lowZ))
                            {
                                continue;
                            }
                            bool linksBothParts = (highInRegion && distances[lowX, lowZ] >= 0) || (highReachable && inRegion[lowX, lowZ]);
                            RampDirection direction = ToRamp(dx, dz);
                            if (linksBothParts && IsWalkable(x, z) && IsWalkable(rampX, rampZ) && IsWalkable(lowX, lowZ)
                                && CanStillPlaceRamp(rampX, rampZ, direction))
                            {
                                candidates.Add((rampX, rampZ, direction));
                            }
                        }
                    }
                }
                if (candidates.Count == 0)
                {
                    return false;
                }
                (int rampCellX, int rampCellZ, RampDirection rampDirection) = candidates[random.Next(0, candidates.Count)];
                Layout.SetRamp(rampCellX, rampCellZ, rampDirection);
                return true;
            }

            private int MostCommonReachableNeighborLevel(List<Vector2Int> region)
            {
                var counts = new int[MapLayout.MaxLevel + 1];
                bool found = false;
                foreach (Vector2Int cell in region)
                {
                    foreach ((int dx, int dz) in Directions)
                    {
                        int x = cell.x + dx, z = cell.y + dz;
                        if (Layout.IsInside(x, z) && distances[x, z] >= 0)
                        {
                            counts[Layout.GetLevel(x, z)]++;
                            found = true;
                        }
                    }
                }
                if (!found)
                {
                    return -1;
                }
                int best = 0;
                for (int level = 1; level < counts.Length; level++)
                {
                    if (counts[level] > counts[best])
                    {
                        best = level;
                    }
                }
                return best;
            }

            /// <summary>Retire les rampes devenues impossibles après un changement de relief.</summary>
            private void RemoveBrokenRamps()
            {
                for (int z = 0; z < depth; z++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        RampDirection ramp = Layout.GetRamp(x, z);
                        if (ramp == RampDirection.None)
                        {
                            continue;
                        }
                        Layout.SetRamp(x, z, RampDirection.None);
                        var (dx, dz) = MapLayout.GetRampOffset(ramp);
                        bool valid = Layout.IsInside(x - dx, z - dz) && Layout.IsInside(x + dx, z + dz)
                            && Layout.GetLevel(x, z) == Layout.GetLevel(x - dx, z - dz)
                            && Layout.GetLevel(x + dx, z + dz) == Layout.GetLevel(x, z) + 1
                            && Layout.GetRamp(x - dx, z - dz) == RampDirection.None && Layout.GetRamp(x + dx, z + dz) == RampDirection.None;
                        if (valid)
                        {
                            Layout.SetRamp(x, z, ramp);
                        }
                    }
                }
            }

            // ------------------------------------------------------------------
            // 3 ter. Eau et lave (étape 40c)
            // ------------------------------------------------------------------

            /// <summary>
            /// Mares (marais), mer le long d'un bord (littoral) ou coulées de lave (plateau volcanique), au niveau 0, loin de la porte,
            /// hors du site, des chemins, des rampes et des murets. Ensuite, aucune partie de la carte ne doit être coupée du reste :
            /// un petit îlot est noyé, un plus grand reçoit un gué. Sans liquide demandé, aucun tirage n'est fait :
            /// les cartes restent celles d'avant l'étape 40c.
            /// </summary>
            public void PlaceLiquids()
            {
                if (settings.Liquid == LiquidKind.None || settings.LiquidCoverage <= 0f)
                {
                    return;
                }
                char symbol = settings.Liquid == LiquidKind.Lava ? MapLayout.LavaSymbol : MapLayout.WaterSymbol;

                // Cases accessibles avant le liquide : seules celles-ci doivent le rester (les murs sont traités plus tard).
                ComputeDistances();
                var reachableBefore = new bool[width, depth];
                for (int z = 0; z < depth; z++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        reachableBefore[x, z] = distances[x, z] >= 0;
                    }
                }

                bool[,] wanted;
                switch (settings.Liquid)
                {
                    case LiquidKind.Sea: wanted = DrawSea(); break;
                    case LiquidKind.Lava: wanted = DrawLavaFlows(); break;
                    default: wanted = DrawPonds(); break;
                }
                for (int z = 0; z < depth; z++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        if (wanted[x, z] && CanHoldLiquid(x, z))
                        {
                            Layout.SetObject(x, z, symbol);
                        }
                    }
                }
                KeepEverythingReachable(symbol, reachableBefore);
            }

            /// <summary>Case qui peut recevoir de l'eau ou de la lave : plate, au niveau 0, libre, loin de la porte, du site et des chemins.</summary>
            private bool CanHoldLiquid(int x, int z)
            {
                if (Layout.GetLevel(x, z) != 0 || keepFlat[x, z] || keepClear[x, z] || Layout.IsGateFootprint(x, z)
                    || Layout.GetObject(x, z) != MapLayout.EmptySymbol || Layout.GetRamp(x, z) != RampDirection.None || IsRampEnd(x, z)
                    || Layout.IsPath(x, z) || Layout.GetStructureAt(x, z) >= 0 || IsNearSite(x, z))
                {
                    return false;
                }
                foreach ((int dx, int dz) in Directions)
                {
                    if (Layout.GetEdge(x, z, MapLayout.ToDirection(dx, dz)).Kind != EdgeKind.None)
                    {
                        return false; // muret ou mur d'un élément isolé
                    }
                }
                // Une case de sol autour des caisses, tonneaux et colonnes déjà posés (diagonales comprises) : ils ne flottent
                // jamais au milieu d'une mare, et l'îlot qui les porte reste accessible (au besoin par un gué).
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if ((dx == 0 && dz == 0) || !Layout.IsInside(x + dx, z + dz))
                        {
                            continue;
                        }
                        char neighbor = Layout.GetObject(x + dx, z + dz);
                        if (neighbor != MapLayout.EmptySymbol && !MapLayout.IsLiquidSymbol(neighbor))
                        {
                            return false;
                        }
                    }
                }
                return true;
            }

            /// <summary>Dans la zone du site principal, ou à une case de son bord.</summary>
            private bool IsNearSite(int x, int z)
            {
                if (Layout.Site == SiteKind.None)
                {
                    return false;
                }
                var area = Layout.SiteArea;
                return x >= area.xMin - 1 && x < area.xMax + 1 && z >= area.yMin - 1 && z < area.yMax + 1;
            }

            /// <summary>Mares : taches d'un bruit à grosses taches, au-dessus d'un seuil qui couvre la part demandée, aux bords arrondis.</summary>
            private bool[,] DrawPonds()
            {
                const float scale = 7f;
                var noise = new float[width, depth];
                var values = new List<float>();
                for (int z = 0; z < depth; z++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        if (!CanHoldLiquid(x, z))
                        {
                            continue;
                        }
                        float value = 0.7f * ValueNoise(x / scale, z / scale, 41) + 0.3f * ValueNoise(x * 2f / scale, z * 2f / scale, 42);
                        noise[x, z] = value;
                        values.Add(value);
                    }
                }
                var mask = new bool[width, depth];
                int wantedCells = Math.Min(values.Count * 6 / 10, (int)(Clamp01(settings.LiquidCoverage) * width * depth));
                if (wantedCells <= 0)
                {
                    return mask;
                }
                values.Sort();
                float threshold = values[values.Count - wantedCells];
                for (int z = 0; z < depth; z++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        mask[x, z] = CanHoldLiquid(x, z) && noise[x, z] >= threshold;
                    }
                }
                return Smooth(Smooth(mask));
            }

            /// <summary>
            /// Mer : une bande le long d'un bord sur le côté de la porte (ni derrière elle, ni en face), large d'environ la part demandée,
            /// au rivage ondulé.
            /// </summary>
            private bool[,] DrawSea()
            {
                var mask = new bool[width, depth];
                // Bords sur le côté de la porte : ceux vers lesquels pointe la direction « à droite » (rx, rz), ou l'opposé.
                int side = random.Chance(0.5f) ? 1 : -1;
                int edgeX = rx * side, edgeZ = rz * side;
                bool alongZ = edgeX != 0; // bord est ou ouest : la bande longe l'axe z
                int across = alongZ ? width : depth;
                float baseWidth = Math.Max(2f, Clamp01(settings.LiquidCoverage) * across);
                for (int z = 0; z < depth; z++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        int distanceToEdge = edgeX > 0 ? width - 1 - x : edgeX < 0 ? x : edgeZ > 0 ? depth - 1 - z : z;
                        int along = alongZ ? z : x;
                        float shore = baseWidth + (ValueNoise(along / 6f, 0.5f, 43) - 0.5f) * 5f + (ValueNoise(along / 2.5f, 3.5f, 44) - 0.5f) * 2f;
                        mask[x, z] = distanceToEdge < Math.Max(1.5f, shore);
                    }
                }
                return mask;
            }

            /// <summary>Coulées de lave : traînées sinueuses d'une ou deux cases de large, terminées par un bassin.</summary>
            private bool[,] DrawLavaFlows()
            {
                var mask = new bool[width, depth];
                int wantedCells = (int)(Clamp01(settings.LiquidCoverage) * width * depth);
                int painted = 0;
                for (int flow = 0; flow < 16 && painted < wantedCells; flow++)
                {
                    if (!TryPickLiquidCell(out int startX, out int startZ))
                    {
                        break;
                    }
                    double angle = random.NextFloat() * Math.PI * 2.0;
                    double x = startX + 0.5, z = startZ + 0.5;
                    int length = random.Next(10, 22);
                    for (int step = 0; step < length && painted < wantedCells; step++)
                    {
                        painted += PaintLiquid(mask, (int)Math.Floor(x), (int)Math.Floor(z));
                        if (step % 3 != 0)
                        {
                            // Deux cases de large la plupart du temps : la voisine sur le côté de la coulée.
                            painted += PaintLiquid(mask, (int)Math.Floor(x - Math.Sin(angle)), (int)Math.Floor(z + Math.Cos(angle)));
                        }
                        angle += (random.NextFloat() - 0.5f) * 0.8f;
                        x += Math.Cos(angle);
                        z += Math.Sin(angle);
                        if (x < 0 || z < 0 || x >= width || z >= depth)
                        {
                            break;
                        }
                    }
                    // Bassin au bout de la coulée.
                    int poolX = (int)Math.Floor(x), poolZ = (int)Math.Floor(z);
                    int radius = random.Next(1, 3);
                    for (int dz = -radius; dz <= radius; dz++)
                    {
                        for (int dx = -radius; dx <= radius; dx++)
                        {
                            if (dx * dx + dz * dz <= radius * radius + 1)
                            {
                                painted += PaintLiquid(mask, poolX + dx, poolZ + dz);
                            }
                        }
                    }
                }
                return mask;
            }

            private int PaintLiquid(bool[,] mask, int x, int z)
            {
                if (!Layout.IsInside(x, z) || mask[x, z] || !CanHoldLiquid(x, z))
                {
                    return 0;
                }
                mask[x, z] = true;
                return 1;
            }

            private bool TryPickLiquidCell(out int x, out int z)
            {
                for (int attempt = 0; attempt < 60; attempt++)
                {
                    x = random.Next(0, width);
                    z = random.Next(0, depth);
                    if (CanHoldLiquid(x, z))
                    {
                        return true;
                    }
                }
                x = z = 0;
                return false;
            }

            /// <summary>
            /// Les cases accessibles avant le liquide doivent le rester : une partie coupée du reste est noyée si elle est petite
            /// (MaxFloodedIsland cases au plus, toutes plates et libres), sinon un gué d'une case de large la relie au reste.
            /// En dernier recours (ne devrait pas arriver), le liquide est retiré.
            /// </summary>
            private void KeepEverythingReachable(char symbol, bool[,] reachableBefore)
            {
                for (int iteration = 0; iteration < 60; iteration++)
                {
                    ComputeDistances();
                    List<List<Vector2Int>> cut = FindRegions(cell => IsWalkable(cell.x, cell.y) && distances[cell.x, cell.y] < 0
                        && reachableBefore[cell.x, cell.y]);
                    if (cut.Count == 0)
                    {
                        return;
                    }
                    List<Vector2Int> region = cut[0];
                    if (region.Count <= MaxFloodedIsland && region.TrueForAll(cell => CanHoldLiquid(cell.x, cell.y)))
                    {
                        foreach (Vector2Int cell in region)
                        {
                            Layout.SetObject(cell.x, cell.y, symbol);
                        }
                    }
                    else if (!CarveFord(region, symbol))
                    {
                        RemoveLiquidAround(region, symbol);
                    }
                }

                // Filet de sécurité : plus aucun liquide plutôt qu'une partie de la carte inaccessible.
                ComputeDistances();
                bool stillCut = FindRegions(cell => IsWalkable(cell.x, cell.y) && distances[cell.x, cell.y] < 0
                    && reachableBefore[cell.x, cell.y]).Count > 0;
                if (stillCut)
                {
                    for (int z = 0; z < depth; z++)
                    {
                        for (int x = 0; x < width; x++)
                        {
                            if (Layout.GetObject(x, z) == symbol)
                            {
                                Layout.SetObject(x, z, MapLayout.EmptySymbol);
                            }
                        }
                    }
                }
            }

            /// <summary>
            /// Gué : le plus court chemin à travers le liquide entre la partie accessible et la région coupée ; ses cases redeviennent
            /// du sol. Faux si aucun chemin n'existe.
            /// </summary>
            private bool CarveFord(List<Vector2Int> region, char symbol)
            {
                var inRegion = new bool[width, depth];
                foreach (Vector2Int cell in region)
                {
                    inRegion[cell.x, cell.y] = true;
                }
                var visited = new bool[width, depth];
                var previous = new Vector2Int[width, depth];
                var queue = new Queue<Vector2Int>();
                for (int z = 0; z < depth; z++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        if (distances[x, z] >= 0)
                        {
                            visited[x, z] = true;
                            queue.Enqueue(new Vector2Int(x, z));
                        }
                    }
                }
                while (queue.Count > 0)
                {
                    Vector2Int current = queue.Dequeue();
                    foreach ((int dx, int dz) in Directions)
                    {
                        int nx = current.x + dx, nz = current.y + dz;
                        if (!Layout.IsInside(nx, nz) || visited[nx, nz] || !CanStep(current.x, current.y, nx, nz, ignoreObstacles: true))
                        {
                            continue;
                        }
                        if (inRegion[nx, nz])
                        {
                            // Région atteinte : le chemin de liquide parcouru devient un gué.
                            Vector2Int cell = current;
                            while (Layout.GetObject(cell.x, cell.y) == symbol)
                            {
                                Layout.SetObject(cell.x, cell.y, MapLayout.EmptySymbol);
                                cell = previous[cell.x, cell.y];
                            }
                            return true;
                        }
                        if (Layout.GetObject(nx, nz) != symbol)
                        {
                            continue;
                        }
                        visited[nx, nz] = true;
                        previous[nx, nz] = current;
                        queue.Enqueue(new Vector2Int(nx, nz));
                    }
                }
                return false;
            }

            private void RemoveLiquidAround(List<Vector2Int> region, char symbol)
            {
                foreach (Vector2Int cell in region)
                {
                    foreach ((int dx, int dz) in Directions)
                    {
                        int x = cell.x + dx, z = cell.y + dz;
                        if (Layout.IsInside(x, z) && Layout.GetObject(x, z) == symbol)
                        {
                            Layout.SetObject(x, z, MapLayout.EmptySymbol);
                        }
                    }
                }
            }

            // ------------------------------------------------------------------
            // 4. Arbres et rochers
            // ------------------------------------------------------------------

            public void PlaceObstacles()
            {
                float forestScale = Math.Max(2f, settings.ForestScale);
                float patchiness = Clamp01(settings.ForestPatchiness);
                for (int z = 0; z < depth; z++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        if (!CanHoldObstacle(x, z))
                        {
                            continue;
                        }
                        // Bosquets : densité forte là où le bruit est haut, clairières ailleurs.
                        float grove = 0.7f * ValueNoise(x / forestScale, z / forestScale, 21)
                            + 0.3f * ValueNoise(x * 2f / forestScale, z * 2f / forestScale, 22);
                        float groveFactor = Clamp01((grove - 0.5f) / 0.16f) * 6f;
                        float treeChance = settings.TreeDensity * (1f - patchiness + patchiness * groveFactor);
                        float rockChance = settings.RockDensity * (IsCliffEdge(x, z) ? 2f : 1f);
                        float roll = random.NextFloat();
                        if (roll < treeChance)
                        {
                            Layout.SetObject(x, z, MapLayout.TreeSymbol);
                        }
                        else if (roll < treeChance + rockChance)
                        {
                            Layout.SetObject(x, z, MapLayout.RockSymbol);
                        }
                    }
                }
            }

            private bool CanHoldObstacle(int x, int z)
            {
                return !keepClear[x, z] && !Layout.IsGateFootprint(x, z) && Layout.GetObject(x, z) == MapLayout.EmptySymbol
                    && Layout.GetRamp(x, z) == RampDirection.None && !IsRampEnd(x, z);
            }

            /// <summary>Vrai si une voisine est plus haute ou plus basse (bord d'un plateau, pied d'une falaise).</summary>
            private bool IsCliffEdge(int x, int z)
            {
                foreach ((int dx, int dz) in Directions)
                {
                    int nx = x + dx, nz = z + dz;
                    if (Layout.IsInside(nx, nz) && Layout.GetRamp(nx, nz) == RampDirection.None && Layout.GetLevel(nx, nz) != Layout.GetLevel(x, z))
                    {
                        return true;
                    }
                }
                return false;
            }

            /// <summary>Retire les obstacles qui enferment des cases (bosquet fermé) jusqu'à ce que tout soit accessible.</summary>
            public void OpenClosedPassages()
            {
                for (int iteration = 0; iteration < 60; iteration++)
                {
                    ComputeDistances();
                    var toRemove = new List<Vector2Int>();
                    var fallback = new List<Vector2Int>();
                    for (int z = 0; z < depth; z++)
                    {
                        for (int x = 0; x < width; x++)
                        {
                            if (!IsWalkable(x, z) || distances[x, z] >= 0)
                            {
                                continue;
                            }
                            // Case isolée : ses obstacles voisins ; d'abord ceux qui touchent aussi la partie accessible.
                            foreach ((int dx, int dz) in Directions)
                            {
                                int nx = x + dx, nz = z + dz;
                                if (!Layout.IsInside(nx, nz) || !IsRemovableObstacle(nx, nz))
                                {
                                    continue;
                                }
                                var cell = new Vector2Int(nx, nz);
                                if (TouchesReachable(nx, nz))
                                {
                                    toRemove.Add(cell);
                                }
                                else
                                {
                                    fallback.Add(cell);
                                }
                            }
                        }
                    }
                    if (toRemove.Count == 0 && fallback.Count == 0)
                    {
                        return;
                    }
                    foreach (Vector2Int cell in toRemove.Count > 0 ? toRemove : fallback)
                    {
                        Layout.SetObject(cell.x, cell.y, MapLayout.EmptySymbol);
                    }
                }
            }

            private bool IsRemovableObstacle(int x, int z)
            {
                char symbol = Layout.GetObject(x, z);
                return symbol == MapLayout.TreeSymbol || symbol == MapLayout.RockSymbol || MapLayout.IsPropSymbol(symbol);
            }

            /// <summary>
            /// Filet de sécurité (étape 40b) : une case qu'un mur sépare du reste de la carte est rouverte — le muret disparaît,
            /// le mur ou la fenêtre devient une porte. Puis les obstacles qui enfermeraient encore des cases sont retirés.
            /// </summary>
            public void OpenWalledPockets()
            {
                for (int iteration = 0; iteration < 60; iteration++)
                {
                    ComputeDistances();
                    if (!OpenOneWalledPocket())
                    {
                        break;
                    }
                }
                OpenClosedPassages();
            }

            private bool OpenOneWalledPocket()
            {
                for (int z = 0; z < depth; z++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        if (!IsWalkable(x, z) || distances[x, z] >= 0)
                        {
                            continue;
                        }
                        foreach ((int dx, int dz) in Directions)
                        {
                            int nx = x + dx, nz = z + dz;
                            if (!Layout.IsInside(nx, nz) || distances[nx, nz] < 0 || !Layout.IsEdgeBlocking(x, z, dx, dz)
                                || Math.Abs(Height(x, z) - Height(nx, nz)) > MaxStepHeight + 0.001f)
                            {
                                continue;
                            }
                            CardinalDirection side = MapLayout.ToDirection(dx, dz);
                            MapEdge edge = Layout.GetEdge(x, z, side);
                            Layout.SetEdge(x, z, side, edge.Kind == EdgeKind.LowWall ? EdgeKind.None : EdgeKind.Door, edge.Style, edge.Structure);
                            return true;
                        }
                    }
                }
                return false;
            }

            private bool TouchesReachable(int x, int z)
            {
                foreach ((int dx, int dz) in Directions)
                {
                    int nx = x + dx, nz = z + dz;
                    if (Layout.IsInside(nx, nz) && distances[nx, nz] >= 0 && CanStep(nx, nz, x, z, ignoreObstacles: true))
                    {
                        return true;
                    }
                }
                return false;
            }

            // ------------------------------------------------------------------
            // 5. Zone d'arrivée, soldats, ennemis
            // ------------------------------------------------------------------

            public void PlaceArrival()
            {
                foreach (Vector2Int cell in zone)
                {
                    Layout.AddDeploymentCell(cell.x, cell.y);
                }
                int count = Math.Max(1, Math.Min(SoldierPattern.Length, settings.SquadSize));
                for (int i = 0; i < count; i++)
                {
                    (int x, int z) = GateCell(SoldierPattern[i].a, SoldierPattern[i].b);
                    Layout.AddSoldierStart(i + 1, x, z);
                }
            }

            public void PlaceEnemies()
            {
                List<string[]> groups = settings.EnemyGroups;
                if (groups == null || groups.Count == 0 || settings.Mission == MissionType.Ambush) // embuscade : placés d'après l'équipe (PlaceAmbush)
                {
                    return;
                }
                // Étape 41 : comportement de chaque groupe (numéros 1, 2, 3…, dans l'ordre de la liste).
                for (int i = 0; settings.GroupBehaviors != null && i < Math.Min(groups.Count, settings.GroupBehaviors.Count); i++)
                {
                    Layout.SetGroupBehavior(i + 1, settings.GroupBehaviors[i]);
                }
                ComputeDistances();
                ComputeZoneDistances();

                // Étape 40b (10a) : le premier groupe garde le site principal, les autres restent dispersés, loin de lui.
                var centers = new List<Vector2Int>();
                char letter = 'a';
                int firstDispersedGroup = 0;
                if (Layout.Site != SiteKind.None)
                {
                    string[] guards = groups[0] ?? Array.Empty<string>();
                    List<Vector2Int> guardCells = ChooseSiteGuardCells(guards.Length);
                    for (int i = 0; i < guardCells.Count && letter <= 'z'; i++)
                    {
                        enemyCells[guardCells[i].x, guardCells[i].y] = true;
                        Layout.AddEnemy(letter, guardCells[i].x, guardCells[i].y, 1, guards[i]);
                        letter++;
                    }
                    centers.Add(new Vector2Int((int)Layout.SiteArea.center.x, (int)Layout.SiteArea.center.y));
                    firstDispersedGroup = 1;
                    if (groups.Count <= 1)
                    {
                        return;
                    }
                }

                int minimum = Math.Max(4, settings.MinEnemyDistance);
                List<Vector2Int> candidates = FindGroupCenters(minimum);
                while (candidates.Count < groups.Count * 4 && minimum > 6)
                {
                    minimum = minimum * 4 / 5;
                    candidates = FindGroupCenters(minimum);
                }
                if (candidates.Count == 0)
                {
                    return;
                }

                for (int group = firstDispersedGroup; group < groups.Count && letter <= 'z'; group++)
                {
                    string[] members = groups[group] ?? Array.Empty<string>();
                    List<Vector2Int> cells;
                    if (CannonRules.IsCannonGroup(members))
                    {
                        cells = ChooseCannonCells(members.Length, minimum); // étape 94
                    }
                    else
                    {
                        Vector2Int center = ChooseGroupCenter(candidates, centers);
                        centers.Add(center);
                        cells = ChooseMemberCells(center, members.Length, minimum);
                    }
                    for (int i = 0; i < cells.Count && letter <= 'z'; i++)
                    {
                        enemyCells[cells[i].x, cells[i].y] = true;
                        Layout.AddEnemy(letter, cells[i].x, cells[i].y, group + 1, members[i]);
                        letter++;
                    }
                }
            }

            /// <summary>Cases des gardes du site : accessibles, de préférence à couvert ou à l'intérieur d'un bâtiment, pas collées.</summary>
            private List<Vector2Int> ChooseSiteGuardCells(int count)
            {
                var area = Layout.SiteArea;
                var options = new List<(Vector2Int cell, float score)>();
                for (int z = area.yMin; z < area.yMax; z++)
                {
                    for (int x = area.xMin; x < area.xMax; x++)
                    {
                        if (!IsWalkable(x, z) || distances[x, z] < 0 || enemyCells[x, z])
                        {
                            continue;
                        }
                        float score = CountCover(x, z) * 1.5f + (Layout.GetStructureAt(x, z) >= 0 ? 1f : 0f) + random.NextFloat() * 1.2f;
                        if (Layout.GetRamp(x, z) != RampDirection.None)
                        {
                            continue; // jamais sur une rampe ; le tirage est fait quand même (cartes valides inchangées)
                        }
                        options.Add((new Vector2Int(x, z), score));
                    }
                }
                options.Sort((first, second) => second.score.CompareTo(first.score));
                var chosen = new List<Vector2Int>();
                foreach ((Vector2Int cell, float _) in options)
                {
                    if (chosen.Count >= count)
                    {
                        break;
                    }
                    if (!IsTouching(chosen, cell))
                    {
                        chosen.Add(cell);
                    }
                }
                return chosen;
            }

            private List<Vector2Int> FindGroupCenters(int minimumDistance)
            {
                var result = new List<Vector2Int>();
                for (int z = 2; z < depth - 2; z++)
                {
                    for (int x = 2; x < width - 2; x++)
                    {
                        // Assez loin à pied ET à vol d'oiseau : pas visible depuis la zone d'arrivée au premier tour.
                        if (IsWalkable(x, z) && distances[x, z] >= minimumDistance && zoneDistances[x, z] >= minimumDistance && !keepClear[x, z])
                        {
                            result.Add(new Vector2Int(x, z));
                        }
                    }
                }
                return result;
            }

            /// <summary>Le meilleur de plusieurs tirages : le plus loin des groupes déjà placés (groupes bien répartis).</summary>
            private Vector2Int ChooseGroupCenter(List<Vector2Int> candidates, List<Vector2Int> centers)
            {
                Vector2Int best = candidates[random.Next(0, candidates.Count)];
                if (centers.Count == 0)
                {
                    return best;
                }
                float bestScore = float.MinValue;
                for (int attempt = 0; attempt < 24; attempt++)
                {
                    Vector2Int candidate = candidates[random.Next(0, candidates.Count)];
                    float nearest = float.MaxValue;
                    foreach (Vector2Int center in centers)
                    {
                        float dx = candidate.x - center.x, dz = candidate.y - center.y;
                        nearest = Math.Min(nearest, (float)Math.Sqrt(dx * dx + dz * dz));
                    }
                    float score = nearest + random.NextFloat() * 3f - (nearest < settings.MinGroupSpacing ? 100f : 0f);
                    if (score > bestScore)
                    {
                        bestScore = score;
                        best = candidate;
                    }
                }
                return best;
            }

            /// <summary>Cases des membres d'un groupe autour de son centre, de préférence à côté d'une couverture.</summary>
            private List<Vector2Int> ChooseMemberCells(Vector2Int center, int count, int minimumDistance)
            {
                var chosen = new List<Vector2Int>();
                for (int radius = 4; radius <= 8 && chosen.Count < count; radius += 2)
                {
                    var options = new List<(Vector2Int cell, float score)>();
                    for (int z = center.y - radius; z <= center.y + radius; z++)
                    {
                        for (int x = center.x - radius; x <= center.x + radius; x++)
                        {
                            if (!Layout.IsInside(x, z) || !IsWalkable(x, z) || enemyCells[x, z] || keepClear[x, z]
                                || distances[x, z] < 0 || zoneDistances[x, z] < minimumDistance - 2)
                            {
                                continue;
                            }
                            var cell = new Vector2Int(x, z);
                            if (chosen.Contains(cell))
                            {
                                continue;
                            }
                            float score = CountCover(x, z) * 1.5f - (Math.Abs(x - center.x) + Math.Abs(z - center.y)) * 0.6f + random.NextFloat() * 0.5f;
                            if (Layout.GetRamp(x, z) != RampDirection.None)
                            {
                                // Jamais sur une rampe (la vérification du plan l'interdit). Le tirage est fait quand même :
                                // les cartes déjà valides restent exactement les mêmes.
                                continue;
                            }
                            options.Add((cell, score));
                        }
                    }
                    options.Sort((first, second) => second.score.CompareTo(first.score));
                    foreach ((Vector2Int cell, float _) in options)
                    {
                        if (chosen.Count >= count)
                        {
                            break;
                        }
                        // Pas collés les uns aux autres (une grenade ne les touche pas tous), sauf faute de place.
                        if (radius < 8 && IsTouching(chosen, cell))
                        {
                            continue;
                        }
                        chosen.Add(cell);
                    }
                }
                return chosen;
            }

            /// <summary>
            /// Places des canons de défense (étape 94) : près du site, dehors, de préférence au milieu d'un terrain dégagé. Les cases libres autour se
            /// touchent toutes : un canon ne coupe donc jamais un passage. Moins de cases que demandé si la carte n'en a pas.
            /// </summary>
            private List<Vector2Int> ChooseCannonCells(int count, int minimumDistance)
            {
                const int Spacing = 8;
                const int MinOpenNeighbors = 5;
                UnityEngine.RectInt site = Layout.Site != SiteKind.None ? Layout.SiteArea : new UnityEngine.RectInt(width / 2, depth / 2, 1, 1);
                var options = new List<(Vector2Int cell, float score)>();
                for (int z = 2; z < depth - 2; z++)
                {
                    for (int x = 2; x < width - 2; x++)
                    {
                        if (zoneDistances[x, z] < minimumDistance - 2 || distances[x, z] < 0)
                        {
                            continue;
                        }
                        int open = CountOpenNeighbors(x, z);
                        if (open < MinOpenNeighbors)
                        {
                            continue;
                        }
                        int away = Math.Max(Math.Max(site.xMin - x, x - (site.xMax - 1)), Math.Max(site.yMin - z, z - (site.yMax - 1)));
                        // Près du site, du côté d'où vient l'escouade.
                        options.Add((new Vector2Int(x, z), 1.5f * open - Math.Max(0, away) - 0.15f * zoneDistances[x, z] + 2f * random.NextFloat()));
                    }
                }
                options.Sort((first, second) => second.score.CompareTo(first.score));
                var chosen = new List<Vector2Int>();
                foreach ((Vector2Int cell, float _) in options)
                {
                    if (chosen.Count >= count)
                    {
                        break;
                    }
                    if (chosen.TrueForAll(other => Math.Max(Math.Abs(other.x - cell.x), Math.Abs(other.y - cell.y)) >= Spacing))
                    {
                        chosen.Add(cell);
                    }
                }
                return chosen;
            }

            /// <summary>Les huit cases autour d'une autre, en tournant.</summary>
            private static readonly (int dx, int dz)[] Ring = { (0, 1), (1, 1), (1, 0), (1, -1), (0, -1), (-1, -1), (-1, 0), (-1, 1) };

            /// <summary>
            /// Cases dégagées autour de celle-ci (0 à 8), si elles se suivent toutes : on peut alors toujours la contourner. 0 si elle n'est pas dégagée
            /// elle-même, ou si l'occuper couperait un passage.
            /// </summary>
            private int CountOpenNeighbors(int x, int z)
            {
                if (keepClear[x, z] || !IsOpenGround(x, z, Height(x, z)))
                {
                    return 0;
                }
                int open = 0, breaks = 0;
                bool previous = IsOpenGround(x + Ring[7].dx, z + Ring[7].dz, Height(x, z));
                foreach ((int dx, int dz) in Ring)
                {
                    bool free = IsOpenGround(x + dx, z + dz, Height(x, z));
                    open += free ? 1 : 0;
                    breaks += free != previous ? 1 : 0;
                    previous = free;
                }
                return breaks <= 2 ? open : 0; // deux changements au plus : une seule suite de cases libres
            }

            /// <summary>Case libre à cette hauteur, hors des bâtiments, des rampes et des murets.</summary>
            private bool IsOpenGround(int x, int z, float height)
            {
                if (!Layout.IsInside(x, z) || !IsWalkable(x, z) || enemyCells[x, z] || Layout.GetStructureAt(x, z) >= 0
                    || Layout.GetRamp(x, z) != RampDirection.None || Math.Abs(Height(x, z) - height) > 0.01f)
                {
                    return false;
                }
                foreach ((int dx, int dz) in Directions)
                {
                    if (Layout.GetEdge(x, z, MapLayout.ToDirection(dx, dz)).Kind != EdgeKind.None)
                    {
                        return false;
                    }
                }
                return true;
            }

            private static bool IsTouching(List<Vector2Int> cells, Vector2Int cell)
            {
                foreach (Vector2Int other in cells)
                {
                    if (Math.Abs(other.x - cell.x) <= 1 && Math.Abs(other.y - cell.y) <= 1)
                    {
                        return true;
                    }
                }
                return false;
            }

            /// <summary>Nombre de côtés protégés : obstacle voisin, ou voisine nettement plus haute (falaise). L'eau et la lave ne protègent pas.</summary>
            private int CountCover(int x, int z)
            {
                int count = 0;
                foreach ((int dx, int dz) in Directions)
                {
                    int nx = x + dx, nz = z + dz;
                    if (!Layout.IsInside(nx, nz))
                    {
                        continue;
                    }
                    char neighbor = Layout.GetObject(nx, nz);
                    bool obstacle = neighbor != MapLayout.EmptySymbol && !MapLayout.IsLiquidSymbol(neighbor);
                    if (obstacle || Layout.IsGateFootprint(nx, nz) || Height(nx, nz) > Height(x, z) + MaxStepHeight
                        || Layout.GetEdge(x, z, MapLayout.ToDirection(dx, dz)).Kind != EdgeKind.None)
                    {
                        count++;
                    }
                }
                return count;
            }

            // ------------------------------------------------------------------
            // 6. Objectif de la mission (étape 40d)
            // ------------------------------------------------------------------

            /// <summary>
            /// Pose l'artefact, le prisonnier ou le générateur dans le site, de préférence à l'intérieur d'un bâtiment, sur une case
            /// atteinte par au moins deux côtés, sans rien couper. Fait en dernier : une carte d'élimination reste la même qu'avant.
            /// </summary>
            public void PlaceObjective()
            {
                if (settings.Mission == MissionType.Escort)
                {
                    PlaceEscortRings(); // étape 154 : au bout de la carte, et non dans le site
                    return;
                }
                char symbol = MissionTypeRules.GetObjectiveSymbol(settings.Mission);
                if (symbol == MapLayout.EmptySymbol)
                {
                    return;
                }
                ComputeDistances();
                var before = (int[,])distances.Clone();
                List<Vector2Int> options = FindObjectiveCells(before);
                foreach (Vector2Int cell in options)
                {
                    char previous = Layout.GetObject(cell.x, cell.y);
                    Layout.SetObject(cell.x, cell.y, symbol);
                    ComputeDistances();
                    if (CutsNothing(before, cell))
                    {
                        Layout.SetObjective(cell.x, cell.y, symbol, before[cell.x, cell.y]);
                        return;
                    }
                    Layout.SetObject(cell.x, cell.y, previous);
                }
                throw new InvalidOperationException($"Aucune case possible pour l'objectif de la mission (graine {seed}).");
            }

            /// <summary>
            /// Caches ennemies (étape 71) : une assez près de l'arrivée, une plus loin, dehors et loin de l'objectif. Tirage à part : le
            /// reste de la carte ne change pas. Sans case possible à la bonne distance, la cache n'existe pas.
            /// </summary>
            public void PlaceCaches()
            {
                if (settings.Mission == MissionType.Study)
                {
                    PlaceSlabs();
                    return;
                }
                ComputeDistances();
                var cacheRandom = new MapRandom(unchecked(seed * 73 + 911));
                var options = new List<Vector2Int>();
                foreach (Vector2Int range in Objectives.CacheRules.Distances)
                {
                    options.Clear();
                    for (int z = 1; z < depth - 1; z++)
                    {
                        for (int x = 1; x < width - 1; x++)
                        {
                            if (distances[x, z] >= range.x && distances[x, z] <= range.y && CanHoldCache(new Vector2Int(x, z)))
                            {
                                options.Add(new Vector2Int(x, z));
                            }
                        }
                    }
                    if (options.Count > 0)
                    {
                        Vector2Int cell = options[cacheRandom.Next(0, options.Count)];
                        Layout.AddCacheSpot(cell, distances[cell.x, cell.y]);
                    }
                }
            }

            /// <summary>
            /// Exploration (étape 125) : les dalles isolées, dehors, loin de celle du site et l'une de l'autre. Sur une carte où la place manque,
            /// la distance puis l'écart demandés diminuent : il y a toujours assez de dalles.
            /// </summary>
            private void PlaceSlabs()
            {
                ComputeDistances();
                var slabRandom = new MapRandom(unchecked(seed * 73 + 911));
                var options = new List<Vector2Int>();
                foreach (Vector2Int range in Objectives.StudyRules.Distances)
                {
                    for (int gap = Objectives.StudyRules.MinGap; gap >= Objectives.StudyRules.SmallestGap; gap--)
                    {
                        int nearest = gap == Objectives.StudyRules.MinGap ? range.x : Objectives.StudyRules.Distances[0].x;
                        int farthest = gap == Objectives.StudyRules.MinGap ? range.y : int.MaxValue;
                        options.Clear();
                        for (int z = 1; z < depth - 1; z++)
                        {
                            for (int x = 1; x < width - 1; x++)
                            {
                                var cell = new Vector2Int(x, z);
                                if (distances[x, z] >= nearest && distances[x, z] <= farthest && CanHoldCache(cell, gap, gap) && CountOpenSides(x, z) >= 2)
                                {
                                    options.Add(cell);
                                }
                            }
                        }
                        if (options.Count > 0)
                        {
                            Vector2Int chosen = options[slabRandom.Next(0, options.Count)];
                            Layout.AddCacheSpot(chosen, distances[chosen.x, chosen.y]);
                            break;
                        }
                    }
                }
            }

            /// <summary>
            /// Évacuation (étape 105) : quelques habitants déjà en fuite entre la porte et le village, les autres dans le village, chacun à l'écart des
            /// autres et des ennemis. Tirage à part : le reste de la carte ne change pas.
            /// </summary>
            public void PlaceVillagers()
            {
                if (settings.Mission != MissionType.Evacuation)
                {
                    return;
                }
                ComputeDistances();
                var fleeing = new List<Vector2Int>();
                var village = new List<Vector2Int>();
                for (int z = 1; z < depth - 1; z++)
                {
                    for (int x = 1; x < width - 1; x++)
                    {
                        var cell = new Vector2Int(x, z);
                        if (distances[x, z] <= 0 || Layout.GetRamp(x, z) != RampDirection.None || IsRampEnd(x, z) || Layout.IsDeploymentCell(x, z)
                            || IsAtDoorOrLadder(x, z) || CountOpenSides(x, z) < 3 || IsNearEnemy(cell))
                        {
                            continue;
                        }
                        if (Layout.Site != SiteKind.None && Layout.SiteArea.Contains(cell))
                        {
                            village.Add(cell);
                        }
                        else if (distances[x, z] >= Objectives.EvacuationRules.FleeingMinDistance && distances[x, z] <= Objectives.EvacuationRules.FleeingMaxDistance)
                        {
                            fleeing.Add(cell);
                        }
                    }
                }
                var villagerRandom = new MapRandom(unchecked(seed * 97 + 389));
                DrawVillagers(fleeing, Objectives.EvacuationRules.FleeingCount, villagerRandom);
                DrawVillagers(village, Objectives.EvacuationRules.VillagerCount, villagerRandom);
                DrawVillagers(fleeing, Objectives.EvacuationRules.VillagerCount, villagerRandom);
            }

            /// <summary>Tire des cases dans options jusqu'à ce que la carte ait count habitants en tout.</summary>
            private void DrawVillagers(List<Vector2Int> options, int count, MapRandom villagerRandom)
            {
                while (options.Count > 0 && Layout.VillagerCells.Count < count)
                {
                    int index = villagerRandom.Next(0, options.Count);
                    Vector2Int cell = options[index];
                    options.RemoveAt(index);
                    bool isFree = true;
                    foreach (Vector2Int other in Layout.VillagerCells)
                    {
                        isFree &= Vector2Int.Distance(cell, other) >= Objectives.EvacuationRules.MinGap;
                    }
                    if (isFree)
                    {
                        Layout.AddVillagerCell(cell);
                    }
                }
            }

            /// <summary>
            /// Habitants cachés (étape 149) : un par maison dans un village ; au fond de la carrière ou dans la baraque dans une mine. Toujours contre un
            /// mur ou un obstacle, jamais en travers d'un passage, ni à côté de l'objectif, d'une cache ou d'un ennemi.
            /// </summary>
            public void PlaceInhabitants()
            {
                if (settings.Inhabitants <= 0 || settings.Mission == MissionType.Evacuation || !InhabitantRules.IsInhabited(Layout.Site))
                {
                    return;
                }
                ComputeDistances();
                bool indoors = !InhabitantRules.AreMiners(Layout.Site);
                var options = new List<Vector2Int>();
                for (int z = Layout.SiteArea.yMin; z < Layout.SiteArea.yMax; z++)
                {
                    for (int x = Layout.SiteArea.xMin; x < Layout.SiteArea.xMax; x++)
                    {
                        var cell = new Vector2Int(x, z);
                        if (x > 0 && z > 0 && x < width - 1 && z < depth - 1 && distances[x, z] > 0 && Layout.GetRamp(x, z) == RampDirection.None
                            && !IsRampEnd(x, z) && !Layout.IsPath(x, z) && !Layout.IsDeploymentCell(x, z) && !IsAtDoorOrLadder(x, z)
                            && CountOpenSides(x, z) == 3 && (!indoors || Layout.IsUnderRoof(x, z)) && !IsNearEnemy(cell) && !IsNearObject(cell))
                        {
                            options.Add(cell);
                        }
                    }
                }
                var inhabitantRandom = new MapRandom(unchecked(seed * 107 + 211)); // suite à part : rien d'autre ne change sur la carte
                var houses = new HashSet<int>();
                while (options.Count > 0 && Layout.VillagerCells.Count < settings.Inhabitants)
                {
                    int index = inhabitantRandom.Next(0, options.Count);
                    Vector2Int cell = options[index];
                    options.RemoveAt(index);
                    int house = Layout.GetStructureAt(cell.x, cell.y);
                    bool isFree = house < 0 || !houses.Contains(house);
                    foreach (Vector2Int other in Layout.VillagerCells)
                    {
                        isFree &= Vector2Int.Distance(cell, other) >= InhabitantRules.MinGap;
                    }
                    if (isFree)
                    {
                        houses.Add(house);
                        Layout.AddVillagerCell(cell);
                    }
                }
            }

            /// <summary>Vrai près de l'objectif ou d'une cache.</summary>
            private bool IsNearObject(Vector2Int cell)
            {
                if (Layout.HasObjective && Vector2Int.Distance(cell, Layout.ObjectiveCell) < InhabitantRules.MinObjectGap)
                {
                    return true;
                }
                foreach ((Vector2Int cache, int _) in Layout.CacheSpots)
                {
                    if (Vector2Int.Distance(cell, cache) < InhabitantRules.MinObjectGap)
                    {
                        return true;
                    }
                }
                return false;
            }

            private bool IsNearEnemy(Vector2Int cell)
            {
                foreach (EnemyStart start in Layout.EnemyStarts)
                {
                    if (Vector2Int.Distance(cell, new Vector2Int(start.X, start.Z)) < 4f)
                    {
                        return true;
                    }
                }
                return false;
            }

            private bool CanHoldCache(Vector2Int cell, int objectiveGap = Objectives.CacheRules.MinObjectiveGap, int gap = Objectives.CacheRules.MinGap)
            {
                if (Layout.GetRamp(cell.x, cell.y) != RampDirection.None || Layout.IsUnderRoof(cell.x, cell.y) || enemyCells[cell.x, cell.y]
                    || (Layout.HasObjective && Vector2Int.Distance(cell, Layout.ObjectiveCell) < objectiveGap))
                {
                    return false;
                }
                foreach ((Vector2Int other, int _) in Layout.CacheSpots)
                {
                    if (Vector2Int.Distance(cell, other) < gap)
                    {
                        return false;
                    }
                }
                return true;
            }

            /// <summary>
            /// Défense (étape 49) : l'escouade commence autour de l'objectif. Zone : les cases à DefenseRadius pas au plus ; départs :
            /// les plus proches de l'objectif, jamais collés les uns aux autres si la place le permet.
            /// </summary>
            public void PlaceDefenders()
            {
                if (settings.Mission != MissionType.Defense || !Layout.HasObjective)
                {
                    return;
                }
                SetStartZone(Layout.ObjectiveCell, DefenseRadius, false, 2);
            }

            /// <summary>Cases possibles pour l'objectif, la meilleure d'abord : dans le site, sinon loin de la zone d'arrivée.</summary>
            private List<Vector2Int> FindObjectiveCells(int[,] reach)
            {
                int farthest = 0;
                foreach (int distance in reach)
                {
                    farthest = Math.Max(farthest, distance);
                }
                bool hasSite = Layout.Site != SiteKind.None;
                // Défense (étape 49) : le générateur est dehors, sur une place ouverte de tous les côtés ; ailleurs, plutôt à l'intérieur.
                bool isDefense = settings.Mission == MissionType.Defense;
                float indoors = isDefense ? -10f : 6f;
                var options = new List<(Vector2Int cell, float score)>();
                for (int z = 1; z < depth - 1; z++)
                {
                    for (int x = 1; x < width - 1; x++)
                    {
                        // La zone du site est « à garder libre » (d'arbres) : c'est pourtant là que l'objectif doit aller.
                        bool isInSite = hasSite && Layout.SiteArea.Contains(new Vector2Int(x, z));
                        if (reach[x, z] < 0 || (keepClear[x, z] && !isInSite) || enemyCells[x, z] || Layout.GetRamp(x, z) != RampDirection.None
                            || IsRampEnd(x, z) || Layout.IsDeploymentCell(x, z) || IsAtDoorOrLadder(x, z))
                        {
                            continue;
                        }
                        int sides = CountOpenSides(x, z);
                        if (sides < 2)
                        {
                            continue;
                        }
                        // Dans le site d'abord, et surtout dans un bâtiment ; en dernier recours, n'importe où au loin.
                        float score = 4f * reach[x, z] / Math.Max(1, farthest) + random.NextFloat() * 2f;
                        if (isDefense)
                        {
                            score += 2f * sides;
                        }
                        if (isInSite)
                        {
                            score += 20f + (Layout.GetStructureAt(x, z) >= 0 ? indoors : 0f) - (Layout.IsPath(x, z) ? 2f : 0f);
                        }
                        options.Add((new Vector2Int(x, z), score));
                    }
                }
                options.Sort((first, second) => second.score.CompareTo(first.score));
                var cells = new List<Vector2Int>(options.Count);
                foreach ((Vector2Int cell, float _) in options)
                {
                    cells.Add(cell);
                }
                return cells;
            }

            /// <summary>Vrai si une porte donne sur la case, ou si une échelle y arrive : un objet y fermerait le passage.</summary>
            private bool IsAtDoorOrLadder(int x, int z)
            {
                foreach ((int dx, int dz) in Directions)
                {
                    if (Layout.GetEdge(x, z, MapLayout.ToDirection(dx, dz)).Kind == EdgeKind.Door)
                    {
                        return true;
                    }
                }
                foreach (MapStructure structure in Layout.Structures)
                {
                    if (structure.HasLadder && structure.LadderCell.x == x && structure.LadderCell.y == z)
                    {
                        return true;
                    }
                }
                return false;
            }

            private int CountOpenSides(int x, int z)
            {
                int count = 0;
                foreach ((int dx, int dz) in Directions)
                {
                    if (CanStep(x, z, x + dx, z + dz))
                    {
                        count++;
                    }
                }
                return count;
            }

            /// <summary>Vrai si toutes les cases accessibles avant le sont encore (sauf celle de l'objectif).</summary>
            private bool CutsNothing(int[,] before, Vector2Int objective)
            {
                for (int z = 0; z < depth; z++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        if (before[x, z] >= 0 && distances[x, z] < 0 && (x != objective.x || z != objective.y))
                        {
                            return false;
                        }
                    }
                }
                return true;
            }

            // ------------------------------------------------------------------
            // Déplacements (mêmes règles que la grille tactique : 4 directions, marche de 0,6 m au plus)
            // ------------------------------------------------------------------

            private float Height(int x, int z) => Layout.GetLevel(x, z) + (Layout.GetRamp(x, z) != RampDirection.None ? 0.5f : 0f);

            private bool IsWalkable(int x, int z)
            {
                return Layout.IsInside(x, z) && Layout.GetObject(x, z) == MapLayout.EmptySymbol && !Layout.IsGateFootprint(x, z);
            }

            private bool CanStep(int fromX, int fromZ, int toX, int toZ, bool ignoreObstacles = false)
            {
                if (!Layout.IsInside(toX, toZ) || (!ignoreObstacles && !IsWalkable(toX, toZ)) || Layout.IsGateFootprint(toX, toZ))
                {
                    return false;
                }
                if (Layout.IsEdgeBlocking(fromX, fromZ, toX - fromX, toZ - fromZ))
                {
                    return false; // mur, muret ou fenêtre (étape 40b)
                }
                return Math.Abs(Height(fromX, fromZ) - Height(toX, toZ)) <= MaxStepHeight + 0.001f;
            }

            /// <summary>Distance de marche (en pas) depuis la zone d'arrivée ; −1 pour une case inaccessible.</summary>
            private void ComputeDistances()
            {
                for (int z = 0; z < depth; z++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        distances[x, z] = -1;
                    }
                }
                frontier.Clear();
                foreach (Vector2Int cell in zone)
                {
                    if (IsWalkable(cell.x, cell.y))
                    {
                        distances[cell.x, cell.y] = 0;
                        frontier.Enqueue(cell);
                    }
                }
                while (frontier.Count > 0)
                {
                    Vector2Int current = frontier.Dequeue();
                    foreach ((int dx, int dz) in Directions)
                    {
                        int x = current.x + dx, z = current.y + dz;
                        if (Layout.IsInside(x, z) && distances[x, z] < 0 && CanStep(current.x, current.y, x, z))
                        {
                            distances[x, z] = distances[current.x, current.y] + 1;
                            frontier.Enqueue(new Vector2Int(x, z));
                        }
                    }
                }
            }

            /// <summary>Distance à vol d'oiseau (en cases) jusqu'à la case la plus proche de la zone d'arrivée.</summary>
            private void ComputeZoneDistances()
            {
                zoneDistances = new float[width, depth];
                for (int z = 0; z < depth; z++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        float nearest = float.MaxValue;
                        foreach (Vector2Int cell in zone)
                        {
                            float dx = cell.x - x, dz = cell.y - z;
                            nearest = Math.Min(nearest, dx * dx + dz * dz);
                        }
                        zoneDistances[x, z] = (float)Math.Sqrt(nearest);
                    }
                }
            }

            /// <summary>Groupes de cases voisines (4 directions) qui vérifient la condition.</summary>
            private List<List<Vector2Int>> FindRegions(Func<Vector2Int, bool> belongs)
            {
                var regions = new List<List<Vector2Int>>();
                var seen = new bool[width, depth];
                for (int z = 0; z < depth; z++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        if (seen[x, z] || !belongs(new Vector2Int(x, z)))
                        {
                            continue;
                        }
                        var region = new List<Vector2Int>();
                        frontier.Clear();
                        frontier.Enqueue(new Vector2Int(x, z));
                        seen[x, z] = true;
                        while (frontier.Count > 0)
                        {
                            Vector2Int current = frontier.Dequeue();
                            region.Add(current);
                            foreach ((int dx, int dz) in Directions)
                            {
                                int nx = current.x + dx, nz = current.y + dz;
                                if (Layout.IsInside(nx, nz) && !seen[nx, nz] && belongs(new Vector2Int(nx, nz)))
                                {
                                    seen[nx, nz] = true;
                                    frontier.Enqueue(new Vector2Int(nx, nz));
                                }
                            }
                        }
                        regions.Add(region);
                    }
                }
                return regions;
            }

            private static float SmoothStep(float t) => t * t * (3f - 2f * t);
            private static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
            private static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;
        }
    }
}
