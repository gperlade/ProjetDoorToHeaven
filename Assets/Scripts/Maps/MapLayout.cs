using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.AI;
using Vector2Int = UnityEngine.Vector2Int;

namespace DoorToHeaven.Maps
{
    /// <summary>Sens de la montée d'une rampe. None = la case n'est pas une rampe.</summary>
    public enum RampDirection
    {
        None,
        North,
        East,
        South,
        West
    }

    /// <summary>Une des 4 directions de la carte (orientation de la porte des étoiles).</summary>
    public enum CardinalDirection
    {
        North,
        East,
        South,
        West
    }

    /// <summary>Position de départ d'un soldat dans le plan.</summary>
    public readonly struct SoldierStart
    {
        public int Number { get; }
        public int X { get; }
        public int Z { get; }

        public SoldierStart(int number, int x, int z)
        {
            Number = number;
            X = x;
            Z = z;
        }
    }

    /// <summary>Position de départ d'un ennemi dans le plan (lettre minuscule a, b, c…).</summary>
    public readonly struct EnemyStart
    {
        public char Letter { get; }
        public int X { get; }
        public int Z { get; }
        /// <summary>Étage : 0 au sol, 1 sur un toit (guetteur, étape 103).</summary>
        public int Level { get; }

        public EnemyStart(char letter, int x, int z, int level = 0)
        {
            Letter = letter;
            X = x;
            Z = z;
            Level = level;
        }
    }

    /// <summary>
    /// Plan d'une carte : relief, objets, positions de départ, groupes et types d'ennemis, porte des étoiles.
    /// Il vient d'un fichier texte (Assets/Data/Maps/ForestTest.txt, lu par Parse) ou du générateur de cartes
    /// (MapGenerator, étape 40, qui le remplit par CreateEmpty et les méthodes Set/Add). ToText l'écrit dans le format du fichier.
    ///
    /// Coordonnées : x va de l'ouest (0) vers l'est, z va du sud (0) vers le nord.
    /// Dans le fichier, la première ligne est le nord : elle correspond donc au z le plus grand.
    /// </summary>
    public sealed partial class MapLayout
    {
        public const int MaxLevel = 3;
        public const char TreeSymbol = 'T';
        public const char RockSymbol = 'R';
        public const char EmptySymbol = '.';
        public const char DeploymentSymbol = 'D';
        /// <summary>Centre de la porte des étoiles (étape 40). L'anneau occupe la rangée de cette case, de GateHalfWidth cases de chaque côté.</summary>
        public const char GateSymbol = 'G';
        /// <summary>Le DHD, le socle qui compose les adresses (étape 40) : un obstacle d'une case.</summary>
        public const char DialDeviceSymbol = 'H';
        /// <summary>Eau profonde (étape 40c : mare, mer) : on ne la traverse pas, mais la vue et les tirs passent ; aucune couverture.</summary>
        public const char WaterSymbol = 'W';
        /// <summary>Lave (étape 40c, plateau volcanique) : mêmes règles que l'eau profonde.</summary>
        public const char LavaSymbol = 'L';
        /// <summary>Demi-largeur de l'anneau de la porte, en cases (7 cases réservées en tout, centre compris).</summary>
        public const int GateHalfWidth = 3;

        private const string HeightsSection = "[HEIGHTS]";
        private const string ObjectsSection = "[OBJECTS]";
        private const string GroupsSection = "[GROUPS]";
        private const string TypesSection = "[TYPES]";
        private const string BehaviorsSection = "[BEHAVIORS]";

        /// <summary>Type d'un ennemi absent de la section [TYPES] (étape 38) : le guerrier jaffa.</summary>
        public const string DefaultEnemyType = "jaffa";

        // Pour une rampe, le niveau stocké est celui du bas de la rampe.
        private readonly int[,] levels;
        private readonly RampDirection[,] ramps;
        private readonly char[,] objects;
        private readonly List<SoldierStart> soldierStarts = new List<SoldierStart>();
        private readonly List<EnemyStart> enemyStarts = new List<EnemyStart>();
        private readonly List<Vector2Int> deploymentCells = new List<Vector2Int>();
        private readonly Dictionary<char, int> enemyGroups = new Dictionary<char, int>();
        private readonly SortedDictionary<int, EnemyGroupBehavior> groupBehaviors = new SortedDictionary<int, EnemyGroupBehavior>();
        private readonly Dictionary<char, string> enemyTypes = new Dictionary<char, string>();
        private readonly bool[,] deploymentMask;

        public int Width { get; }
        public int Depth { get; }

        /// <summary>Vrai si la carte a une porte des étoiles (cartes générées ; la carte ForestTest n'en a pas).</summary>
        public bool HasGate { get; private set; }
        /// <summary>Case du centre de la porte (valide si HasGate).</summary>
        public Vector2Int GateCell { get; private set; }
        /// <summary>Côté vers lequel la porte est tournée : celui de la zone d'arrivée.</summary>
        public CardinalDirection GateFacing { get; private set; }

        public bool HasDialDevice { get; private set; }
        public Vector2Int DialDeviceCell { get; private set; }

        private MapLayout(int width, int depth)
        {
            Width = width;
            Depth = depth;
            levels = new int[width, depth];
            ramps = new RampDirection[width, depth];
            objects = new char[width, depth];
            deploymentMask = new bool[width, depth];
            InitializeStructures(width, depth);
            for (int z = 0; z < depth; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    objects[x, z] = EmptySymbol;
                }
            }
        }

        /// <summary>Plan vide (sol plat, aucun objet) : point de départ du générateur de cartes.</summary>
        public static MapLayout CreateEmpty(int width, int depth)
        {
            if (width < 1 || depth < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(width), "La carte doit avoir au moins une case.");
            }
            return new MapLayout(width, depth);
        }

        /// <summary>Niveau de la case. Pour une rampe : le niveau du bas.</summary>
        public int GetLevel(int x, int z) => levels[x, z];

        public RampDirection GetRamp(int x, int z) => ramps[x, z];

        /// <summary>Objet posé sur la case : 'T', 'R', 'H' ou '.'.</summary>
        public char GetObject(int x, int z) => objects[x, z];

        /// <summary>Positions de départ des soldats (chiffres 1 à 9 du plan), triées par numéro.</summary>
        public IReadOnlyList<SoldierStart> SoldierStarts => soldierStarts;

        /// <summary>Positions de départ des ennemis (lettres a à z du plan), triées par lettre.</summary>
        public IReadOnlyList<EnemyStart> EnemyStarts => enemyStarts;

        /// <summary>Cases de la zone de déploiement (symboles D et positions de départ des soldats), en (x, z).</summary>
        public IReadOnlyList<Vector2Int> DeploymentCells => deploymentCells;

        public bool IsInside(int x, int z) => x >= 0 && x < Width && z >= 0 && z < Depth;

        public bool IsDeploymentCell(int x, int z) => IsInside(x, z) && deploymentMask[x, z];

        /// <summary>
        /// Groupe d'un ennemi (section [GROUPS] du plan). Un ennemi absent de la section forme un groupe à lui seul
        /// (numéro 1000 + rang de sa lettre, pour ne jamais rencontrer un numéro du plan).
        /// </summary>
        public int GetEnemyGroup(char letter)
        {
            return enemyGroups.TryGetValue(letter, out int group) ? group : 1000 + (letter - 'a');
        }

        /// <summary>Comportement d'un groupe (section [BEHAVIORS], étape 41) : Assaut s'il n'est pas dans la section.</summary>
        public EnemyGroupBehavior GetGroupBehavior(int group)
        {
            return groupBehaviors.TryGetValue(group, out EnemyGroupBehavior behavior) ? behavior : EnemyGroupBehavior.Assault;
        }

        public void SetGroupBehavior(int group, EnemyGroupBehavior behavior)
        {
            groupBehaviors[group] = behavior;
        }

        /// <summary>
        /// Clé du type d'un ennemi (section [TYPES] du plan, étape 38) : « jaffa », « officier », « zat », « unas »,
        /// « goauld » ou « kull ». Un ennemi absent de la section est un guerrier jaffa.
        /// </summary>
        public string GetEnemyTypeKey(char letter)
        {
            return enemyTypes.TryGetValue(letter, out string key) ? key : DefaultEnemyType;
        }

        /// <summary>Décalage (dx, dz) d'une case vers le haut de la rampe.</summary>
        public static (int dx, int dz) GetRampOffset(RampDirection direction)
        {
            switch (direction)
            {
                case RampDirection.North: return (0, 1);
                case RampDirection.East: return (1, 0);
                case RampDirection.South: return (0, -1);
                case RampDirection.West: return (-1, 0);
                default: return (0, 0);
            }
        }

        /// <summary>Décalage (dx, dz) d'une case dans cette direction.</summary>
        public static (int dx, int dz) GetOffset(CardinalDirection direction)
        {
            switch (direction)
            {
                case CardinalDirection.North: return (0, 1);
                case CardinalDirection.East: return (1, 0);
                case CardinalDirection.South: return (0, -1);
                default: return (-1, 0);
            }
        }

        /// <summary>
        /// Vrai si la case fait partie de la rangée réservée à l'anneau de la porte (centre ± GateHalfWidth,
        /// perpendiculairement à son orientation). Aucun objet ni personnage n'y est placé.
        /// </summary>
        public bool IsGateFootprint(int x, int z)
        {
            if (!HasGate)
            {
                return false;
            }
            bool facesNorthOrSouth = GateFacing == CardinalDirection.North || GateFacing == CardinalDirection.South;
            return facesNorthOrSouth
                ? z == GateCell.y && Math.Abs(x - GateCell.x) <= GateHalfWidth
                : x == GateCell.x && Math.Abs(z - GateCell.y) <= GateHalfWidth;
        }

        // ------------------------------------------------------------------
        // Remplissage par le générateur
        // ------------------------------------------------------------------

        public void SetLevel(int x, int z, int level)
        {
            levels[x, z] = Math.Max(0, Math.Min(MaxLevel, level));
        }

        /// <summary>Fait de la case une rampe (ou plus une rampe avec None). Son niveau doit être celui du bas de la rampe.</summary>
        public void SetRamp(int x, int z, RampDirection direction)
        {
            ramps[x, z] = direction;
        }

        /// <summary>Pose un objet ('T', 'R', 'H') ou vide la case ('.').</summary>
        public void SetObject(int x, int z, char symbol)
        {
            objects[x, z] = symbol;
        }

        public void AddDeploymentCell(int x, int z)
        {
            if (!deploymentMask[x, z])
            {
                deploymentMask[x, z] = true;
                deploymentCells.Add(new Vector2Int(x, z));
            }
        }

        /// <summary>Position de départ d'un soldat (numéro 1 à 9) ; la case fait aussi partie de la zone de déploiement.</summary>
        public void AddSoldierStart(int number, int x, int z)
        {
            soldierStarts.Add(new SoldierStart(number, x, z));
            soldierStarts.Sort((a, b) => a.Number.CompareTo(b.Number));
            AddDeploymentCell(x, z);
        }

        /// <summary>Change la case de départ d'un ennemi (guetteur sur un toit, étape 103).</summary>
        public void MoveEnemy(char letter, int x, int z, int level)
        {
            int index = enemyStarts.FindIndex(start => start.Letter == letter);
            if (index >= 0)
            {
                enemyStarts[index] = new EnemyStart(letter, x, z, level);
            }
        }

        /// <summary>Ennemi (lettre a à z), avec son groupe (1 à 999) et la clé de son type.</summary>
        public void AddEnemy(char letter, int x, int z, int group, string typeKey)
        {
            enemyStarts.Add(new EnemyStart(letter, x, z));
            enemyStarts.Sort((a, b) => a.Letter.CompareTo(b.Letter));
            if (group >= 1 && group < 1000)
            {
                enemyGroups[letter] = group;
            }
            if (!string.IsNullOrEmpty(typeKey))
            {
                enemyTypes[letter] = typeKey;
            }
        }

        public void SetGate(int x, int z, CardinalDirection facing)
        {
            HasGate = true;
            GateCell = new Vector2Int(x, z);
            GateFacing = facing;
        }

        public void SetDialDevice(int x, int z)
        {
            HasDialDevice = true;
            DialDeviceCell = new Vector2Int(x, z);
            objects[x, z] = DialDeviceSymbol;
        }

        /// <summary>
        /// Vérifie le plan (mêmes règles que la lecture du fichier) : rampes, objets et personnages posés sur des cases possibles,
        /// porte sur un sol plat et libre. Retourne la liste des erreurs (vide si le plan est correct).
        /// </summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            for (int z = 0; z < Depth; z++)
            {
                for (int x = 0; x < Width; x++)
                {
                    RampDirection ramp = ramps[x, z];
                    if (ramp != RampDirection.None)
                    {
                        var (dx, dz) = GetRampOffset(ramp);
                        int lowX = x - dx, lowZ = z - dz, highX = x + dx, highZ = z + dz;
                        if (!IsInside(lowX, lowZ) || !IsInside(highX, highZ))
                        {
                            errors.Add($"case ({x}, {z}) : la rampe touche le bord de la carte");
                        }
                        else if (ramps[lowX, lowZ] != RampDirection.None || ramps[highX, highZ] != RampDirection.None)
                        {
                            errors.Add($"case ({x}, {z}) : une rampe ne peut pas être collée à une autre rampe dans son sens de montée");
                        }
                        else if (levels[x, z] != levels[lowX, lowZ] || levels[highX, highZ] != levels[lowX, lowZ] + 1)
                        {
                            errors.Add($"case ({x}, {z}) : la rampe doit relier un niveau N à N+1");
                        }
                        if (objects[x, z] != EmptySymbol)
                        {
                            errors.Add($"case ({x}, {z}) : un objet ne peut pas être posé sur une rampe");
                        }
                    }

                    char symbol = objects[x, z];
                    if (symbol != EmptySymbol && symbol != TreeSymbol && symbol != RockSymbol && symbol != DialDeviceSymbol && !IsPropSymbol(symbol)
                        && !IsLiquidSymbol(symbol) && !IsObjectiveSymbol(symbol))
                    {
                        errors.Add($"case ({x}, {z}) : objet inconnu '{symbol}'");
                    }
                    if (IsLiquidSymbol(symbol) && levels[x, z] != 0)
                    {
                        errors.Add($"case ({x}, {z}) : l'eau et la lave restent au niveau 0");
                    }
                    if (symbol != EmptySymbol && IsGateFootprint(x, z))
                    {
                        errors.Add($"case ({x}, {z}) : un objet est posé sur l'emplacement de la porte");
                    }
                }
            }

            foreach (SoldierStart start in soldierStarts)
            {
                CheckUnitCell(start.X, start.Z, $"le soldat n° {start.Number}", errors);
            }
            foreach (EnemyStart start in enemyStarts)
            {
                CheckUnitCell(start.X, start.Z, $"l'ennemi '{start.Letter}'", errors);
            }
            CheckGate(errors);
            return errors;
        }

        private void CheckUnitCell(int x, int z, string who, List<string> errors)
        {
            if (!IsInside(x, z))
            {
                errors.Add($"{who} est hors de la carte");
            }
            else if (ramps[x, z] != RampDirection.None || objects[x, z] != EmptySymbol || IsGateFootprint(x, z))
            {
                errors.Add($"{who} est sur une case occupée (rampe, objet ou porte) ({x}, {z})");
            }
        }

        private void CheckGate(List<string> errors)
        {
            if (!HasGate)
            {
                return;
            }
            int gateLevel = IsInside(GateCell.x, GateCell.y) ? levels[GateCell.x, GateCell.y] : 0;
            bool facesNorthOrSouth = GateFacing == CardinalDirection.North || GateFacing == CardinalDirection.South;
            for (int offset = -GateHalfWidth; offset <= GateHalfWidth; offset++)
            {
                int x = facesNorthOrSouth ? GateCell.x + offset : GateCell.x;
                int z = facesNorthOrSouth ? GateCell.y : GateCell.y + offset;
                if (!IsInside(x, z))
                {
                    errors.Add("la porte touche le bord de la carte");
                    return;
                }
                if (ramps[x, z] != RampDirection.None || levels[x, z] != gateLevel)
                {
                    errors.Add("la porte doit être posée sur un sol plat, sans rampe");
                    return;
                }
            }
        }

        // ------------------------------------------------------------------
        // Écriture au format du fichier
        // ------------------------------------------------------------------

        /// <summary>Écrit le plan au format des fichiers de carte (lisible par Parse) : utile pour examiner une carte générée.</summary>
        public string ToText(string title = null)
        {
            var text = new StringBuilder();
            if (!string.IsNullOrEmpty(title))
            {
                text.Append("# ").AppendLine(title);
            }
            text.AppendLine(HeightsSection);
            for (int z = Depth - 1; z >= 0; z--)
            {
                for (int x = 0; x < Width; x++)
                {
                    text.Append(ramps[x, z] != RampDirection.None ? RampToSymbol(ramps[x, z]) : (char)('0' + levels[x, z]));
                }
                text.AppendLine();
            }

            text.AppendLine().AppendLine(ObjectsSection);
            var unitSymbols = new Dictionary<(int, int), char>();
            foreach (SoldierStart start in soldierStarts)
            {
                unitSymbols[(start.X, start.Z)] = (char)('0' + start.Number);
            }
            foreach (EnemyStart start in enemyStarts)
            {
                unitSymbols[(start.X, start.Z)] = start.Letter;
            }
            for (int z = Depth - 1; z >= 0; z--)
            {
                for (int x = 0; x < Width; x++)
                {
                    char symbol;
                    if (unitSymbols.TryGetValue((x, z), out char unit))
                    {
                        symbol = unit;
                    }
                    else if (HasGate && GateCell.x == x && GateCell.y == z)
                    {
                        symbol = GateSymbol;
                    }
                    else if (objects[x, z] != EmptySymbol)
                    {
                        symbol = objects[x, z];
                    }
                    else
                    {
                        symbol = deploymentMask[x, z] ? DeploymentSymbol : EmptySymbol;
                    }
                    text.Append(symbol);
                }
                text.AppendLine();
            }

            var groups = new SortedDictionary<int, List<char>>();
            var types = new SortedDictionary<string, List<char>>(StringComparer.Ordinal);
            foreach (EnemyStart start in enemyStarts)
            {
                if (enemyGroups.TryGetValue(start.Letter, out int group))
                {
                    if (!groups.TryGetValue(group, out List<char> members))
                    {
                        groups[group] = members = new List<char>();
                    }
                    members.Add(start.Letter);
                }
                if (enemyTypes.TryGetValue(start.Letter, out string key))
                {
                    if (!types.TryGetValue(key, out List<char> members))
                    {
                        types[key] = members = new List<char>();
                    }
                    members.Add(start.Letter);
                }
            }
            if (groups.Count > 0)
            {
                text.AppendLine().AppendLine(GroupsSection);
                foreach (KeyValuePair<int, List<char>> pair in groups)
                {
                    text.Append(pair.Key).Append(" : ").AppendLine(string.Join(" ", pair.Value));
                }
            }
            if (groupBehaviors.Count > 0 && groups.Count > 0)
            {
                text.AppendLine().AppendLine(BehaviorsSection);
                foreach (KeyValuePair<int, List<char>> pair in groups)
                {
                    text.Append(pair.Key).Append(" : ").AppendLine(EnemyGroupRules.GetKey(GetGroupBehavior(pair.Key)));
                }
            }
            if (types.Count > 0)
            {
                text.AppendLine().AppendLine(TypesSection);
                foreach (KeyValuePair<string, List<char>> pair in types)
                {
                    text.Append(pair.Key).Append(" : ").AppendLine(string.Join(" ", pair.Value));
                }
            }
            return text.ToString();
        }

        // ------------------------------------------------------------------
        // Lecture d'un fichier
        // ------------------------------------------------------------------

        /// <summary>Lit un plan donné en un seul texte (fichier TextAsset du jeu).</summary>
        public static MapLayout Parse(string text, string sourceName)
        {
            string[] lines = (text ?? string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            return Parse(lines, sourceName);
        }

        /// <summary>
        /// Lit et vérifie un plan. En cas de problème, lève une FormatException
        /// qui liste toutes les erreurs trouvées, avec leur numéro de ligne.
        /// </summary>
        public static MapLayout Parse(string[] fileLines, string sourceName)
        {
            var heightRows = new List<(int lineNumber, string text)>();
            var objectRows = new List<(int lineNumber, string text)>();
            var groupRows = new List<(int lineNumber, string text)>();
            var typeRows = new List<(int lineNumber, string text)>();
            var behaviorRows = new List<(int lineNumber, string text)>();
            List<(int, string)> currentSection = null;
            var errors = new List<string>();

            for (int i = 0; i < fileLines.Length; i++)
            {
                string line = fileLines[i].Trim();
                int lineNumber = i + 1;

                if (line.Length == 0 || line.StartsWith("#"))
                {
                    continue;
                }

                if (line == HeightsSection)
                {
                    currentSection = heightRows;
                }
                else if (line == ObjectsSection)
                {
                    currentSection = objectRows;
                }
                else if (line == GroupsSection)
                {
                    currentSection = groupRows;
                }
                else if (line == TypesSection)
                {
                    currentSection = typeRows;
                }
                else if (line == BehaviorsSection)
                {
                    currentSection = behaviorRows;
                }
                else if (currentSection == null)
                {
                    errors.Add($"ligne {lineNumber} : texte avant la section {HeightsSection}");
                }
                else
                {
                    currentSection.Add((lineNumber, line));
                }
            }

            if (heightRows.Count == 0)
            {
                errors.Add($"section {HeightsSection} absente ou vide");
                throw BuildException(sourceName, errors);
            }

            int width = heightRows[0].text.Length;
            int depth = heightRows.Count;
            CheckRowSizes(heightRows, width, HeightsSection, errors);

            // Les sections [GROUPS] et [TYPES] ne sont pas des grilles : elles ne sont pas comptées avec les autres.
            if (objectRows.Count != depth)
            {
                errors.Add($"la section {ObjectsSection} a {objectRows.Count} lignes au lieu de {depth}");
            }
            CheckRowSizes(objectRows, width, ObjectsSection, errors);

            if (errors.Count > 0)
            {
                throw BuildException(sourceName, errors);
            }

            var layout = new MapLayout(width, depth);
            layout.ReadHeights(heightRows, errors);
            if (errors.Count == 0)
            {
                layout.ResolveRampLevels(heightRows, errors);
            }
            layout.ReadObjects(objectRows, errors);
            layout.ReadGroups(groupRows, errors);
            layout.ReadTypes(typeRows, errors);
            layout.ReadBehaviors(behaviorRows, errors);
            if (errors.Count == 0 && layout.HasGate)
            {
                layout.GateFacing = layout.ComputeGateFacing();
                layout.CheckGate(errors);
                for (int z = 0; z < depth; z++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        if (layout.objects[x, z] != EmptySymbol && layout.IsGateFootprint(x, z))
                        {
                            errors.Add($"case ({x}, {z}) : un objet est posé sur l'emplacement de la porte");
                        }
                    }
                }
            }

            if (errors.Count > 0)
            {
                throw BuildException(sourceName, errors);
            }
            return layout;
        }

        /// <summary>
        /// Orientation de la porte d'un plan écrit à la main : vers le centre de la zone de déploiement
        /// (direction principale), vers le nord s'il n'y a pas de zone.
        /// </summary>
        private CardinalDirection ComputeGateFacing()
        {
            if (deploymentCells.Count == 0)
            {
                return CardinalDirection.North;
            }
            float sumX = 0f, sumZ = 0f;
            foreach (Vector2Int cell in deploymentCells)
            {
                sumX += cell.x;
                sumZ += cell.y;
            }
            float dx = sumX / deploymentCells.Count - GateCell.x;
            float dz = sumZ / deploymentCells.Count - GateCell.y;
            if (Math.Abs(dz) >= Math.Abs(dx))
            {
                return dz >= 0f ? CardinalDirection.North : CardinalDirection.South;
            }
            return dx >= 0f ? CardinalDirection.East : CardinalDirection.West;
        }

        /// <summary>Section [GROUPS] : une ligne par groupe, « 1 : a b » (numéro, deux-points, lettres séparées par des espaces).</summary>
        private void ReadGroups(List<(int lineNumber, string text)> rows, List<string> errors)
        {
            foreach (var row in rows)
            {
                string location = $"ligne {row.lineNumber} ({GroupsSection})";
                string[] parts = row.text.Split(':');
                if (parts.Length != 2 || !int.TryParse(parts[0].Trim(), out int group) || group < 1 || group >= 1000)
                {
                    errors.Add($"{location} : format attendu « 1 : a b » (numéro de 1 à 999)");
                    continue;
                }

                string[] letters = parts[1].Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (letters.Length == 0)
                {
                    errors.Add($"{location} : le groupe {group} n'a aucun ennemi");
                }
                foreach (string entry in letters)
                {
                    char letter = entry[0];
                    if (entry.Length != 1 || !enemyStarts.Exists(start => start.Letter == letter))
                    {
                        errors.Add($"{location} : '{entry}' n'est pas un ennemi du plan");
                    }
                    else if (enemyGroups.ContainsKey(letter))
                    {
                        errors.Add($"{location} : l'ennemi '{letter}' est déjà dans un groupe");
                    }
                    else
                    {
                        enemyGroups.Add(letter, group);
                    }
                }
            }
        }

        /// <summary>
        /// Section [TYPES] (étape 38) : une ligne par type, « officier : a » (clé du type, deux-points, lettres séparées
        /// par des espaces). La clé est vérifiée par le constructeur de la carte, qui connaît les types existants.
        /// </summary>
        private void ReadTypes(List<(int lineNumber, string text)> rows, List<string> errors)
        {
            foreach (var row in rows)
            {
                string location = $"ligne {row.lineNumber} ({TypesSection})";
                string[] parts = row.text.Split(':');
                string key = parts.Length == 2 ? parts[0].Trim().ToLowerInvariant() : string.Empty;
                if (key.Length == 0 || key.IndexOf(' ') >= 0)
                {
                    errors.Add($"{location} : format attendu « officier : a b » (type, deux-points, lettres)");
                    continue;
                }

                string[] letters = parts[1].Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (letters.Length == 0)
                {
                    errors.Add($"{location} : le type « {key} » n'a aucun ennemi");
                }
                foreach (string entry in letters)
                {
                    char letter = entry[0];
                    if (entry.Length != 1 || !enemyStarts.Exists(start => start.Letter == letter))
                    {
                        errors.Add($"{location} : '{entry}' n'est pas un ennemi du plan");
                    }
                    else if (enemyTypes.ContainsKey(letter))
                    {
                        errors.Add($"{location} : l'ennemi '{letter}' a déjà un type");
                    }
                    else
                    {
                        enemyTypes.Add(letter, key);
                    }
                }
            }
        }

        /// <summary>Section [BEHAVIORS] (étape 41) : une ligne par groupe, « 2 : patrouille » (assaut, poste, patrouille, sentinelle, renforts).</summary>
        private void ReadBehaviors(List<(int lineNumber, string text)> rows, List<string> errors)
        {
            foreach (var row in rows)
            {
                string[] parts = row.text.Split(':');
                if (parts.Length != 2 || !int.TryParse(parts[0].Trim(), out int group) || !enemyGroups.ContainsValue(group)
                    || !EnemyGroupRules.TryParse(parts[1], out EnemyGroupBehavior behavior))
                {
                    errors.Add($"ligne {row.lineNumber} ({BehaviorsSection}) : format attendu « 2 : patrouille » (numéro d'un groupe du plan, puis "
                        + "assaut, poste, patrouille, sentinelle ou renforts)");
                    continue;
                }
                groupBehaviors[group] = behavior;
            }
        }

        private static void CheckRowSizes(List<(int lineNumber, string text)> rows, int width, string section, List<string> errors)
        {
            foreach (var row in rows)
            {
                if (row.text.Length != width)
                {
                    errors.Add($"ligne {row.lineNumber} ({section}) : {row.text.Length} caractères au lieu de {width}");
                }
            }
        }

        // Ligne du fichier -> coordonnée z (la première ligne est le nord).
        private int RowToZ(int rowIndex) => Depth - 1 - rowIndex;

        private void ReadHeights(List<(int lineNumber, string text)> rows, List<string> errors)
        {
            for (int row = 0; row < Depth; row++)
            {
                int z = RowToZ(row);
                for (int x = 0; x < Width; x++)
                {
                    char symbol = rows[row].text[x];
                    RampDirection ramp = SymbolToRamp(symbol);

                    if (ramp != RampDirection.None)
                    {
                        ramps[x, z] = ramp;
                    }
                    else if (symbol >= '0' && symbol <= '0' + MaxLevel)
                    {
                        levels[x, z] = symbol - '0';
                    }
                    else
                    {
                        errors.Add($"ligne {rows[row].lineNumber}, colonne {x + 1} : symbole de hauteur inconnu '{symbol}'");
                    }
                }
            }
        }

        /// <summary>
        /// Vérifie chaque rampe : la case derrière elle (niveau N) et la case devant elle (niveau N+1)
        /// doivent exister et ne pas être des rampes. La rampe prend le niveau N comme base.
        /// </summary>
        private void ResolveRampLevels(List<(int lineNumber, string text)> rows, List<string> errors)
        {
            for (int z = 0; z < Depth; z++)
            {
                for (int x = 0; x < Width; x++)
                {
                    RampDirection ramp = ramps[x, z];
                    if (ramp == RampDirection.None)
                    {
                        continue;
                    }

                    var (dx, dz) = GetRampOffset(ramp);
                    int lowX = x - dx, lowZ = z - dz;
                    int highX = x + dx, highZ = z + dz;
                    string location = $"ligne {rows[Depth - 1 - z].lineNumber}, colonne {x + 1}";

                    if (!IsInside(lowX, lowZ) || !IsInside(highX, highZ))
                    {
                        errors.Add($"{location} : la rampe touche le bord de la carte");
                        continue;
                    }
                    if (ramps[lowX, lowZ] != RampDirection.None || ramps[highX, highZ] != RampDirection.None)
                    {
                        errors.Add($"{location} : une rampe ne peut pas être collée à une autre rampe dans son sens de montée");
                        continue;
                    }
                    if (levels[highX, highZ] != levels[lowX, lowZ] + 1)
                    {
                        errors.Add($"{location} : la rampe doit relier un niveau N à N+1 (trouvé {levels[lowX, lowZ]} -> {levels[highX, highZ]})");
                        continue;
                    }

                    levels[x, z] = levels[lowX, lowZ];
                }
            }
        }

        private void ReadObjects(List<(int lineNumber, string text)> rows, List<string> errors)
        {
            int rowCount = Math.Min(rows.Count, Depth);
            for (int row = 0; row < rowCount; row++)
            {
                int z = RowToZ(row);
                for (int x = 0; x < Width && x < rows[row].text.Length; x++)
                {
                    char symbol = rows[row].text[x];
                    string location = $"ligne {rows[row].lineNumber}, colonne {x + 1}";
                    bool isSoldier = symbol >= '1' && symbol <= '9';
                    bool isEnemy = symbol >= 'a' && symbol <= 'z';

                    if (symbol != EmptySymbol && symbol != TreeSymbol && symbol != RockSymbol && symbol != DeploymentSymbol && !IsPropSymbol(symbol)
                        && !IsLiquidSymbol(symbol) && !IsObjectiveSymbol(symbol) && symbol != GateSymbol && symbol != DialDeviceSymbol && !isSoldier && !isEnemy)
                    {
                        errors.Add($"{location} : symbole d'objet inconnu '{symbol}'");
                        continue;
                    }
                    if (symbol != EmptySymbol && ramps[x, z] != RampDirection.None)
                    {
                        errors.Add($"{location} : un objet, un soldat ou un ennemi ne peut pas être posé sur une rampe");
                    }

                    if (symbol == DeploymentSymbol)
                    {
                        AddDeploymentCell(x, z);
                        continue; // une case de déploiement est vide
                    }

                    if (symbol == GateSymbol)
                    {
                        if (HasGate)
                        {
                            errors.Add($"{location} : la porte (G) est placée plusieurs fois");
                        }
                        else
                        {
                            SetGate(x, z, CardinalDirection.North); // orientation calculée après la lecture (zone de déploiement)
                        }
                        continue; // l'anneau est posé par le constructeur de la carte : la case reste vide
                    }

                    if (symbol == DialDeviceSymbol)
                    {
                        if (HasDialDevice)
                        {
                            errors.Add($"{location} : le DHD (H) est placé plusieurs fois");
                        }
                        else
                        {
                            SetDialDevice(x, z);
                        }
                        continue;
                    }

                    if (IsObjectiveSymbol(symbol))
                    {
                        if (HasObjective)
                        {
                            errors.Add($"{location} : l'objectif de la mission (A, N ou Q) est placé plusieurs fois");
                        }
                        else
                        {
                            SetObjective(x, z, symbol, 0);
                        }
                        continue;
                    }

                    if (isEnemy)
                    {
                        if (enemyStarts.Exists(start => start.Letter == symbol))
                        {
                            errors.Add($"{location} : l'ennemi '{symbol}' est placé plusieurs fois");
                        }
                        else
                        {
                            enemyStarts.Add(new EnemyStart(symbol, x, z));
                        }
                        continue; // un ennemi n'est pas un obstacle
                    }

                    if (isSoldier)
                    {
                        int number = symbol - '0';
                        if (soldierStarts.Exists(start => start.Number == number))
                        {
                            errors.Add($"{location} : le soldat n° {number} est placé plusieurs fois");
                        }
                        else
                        {
                            soldierStarts.Add(new SoldierStart(number, x, z));
                            AddDeploymentCell(x, z); // la position de départ fait partie de la zone
                        }
                        continue; // un soldat n'est pas un obstacle
                    }

                    objects[x, z] = symbol;
                }
            }

            soldierStarts.Sort((a, b) => a.Number.CompareTo(b.Number));
            enemyStarts.Sort((a, b) => a.Letter.CompareTo(b.Letter));
        }

        private static RampDirection SymbolToRamp(char symbol)
        {
            switch (symbol)
            {
                case '^': return RampDirection.North;
                case '>': return RampDirection.East;
                case 'v': return RampDirection.South;
                case '<': return RampDirection.West;
                default: return RampDirection.None;
            }
        }

        private static char RampToSymbol(RampDirection direction)
        {
            switch (direction)
            {
                case RampDirection.North: return '^';
                case RampDirection.East: return '>';
                case RampDirection.South: return 'v';
                default: return '<';
            }
        }

        private static FormatException BuildException(string sourceName, List<string> errors)
        {
            var message = new StringBuilder();
            message.AppendLine($"Plan de carte invalide : {sourceName}");
            foreach (string error in errors)
            {
                message.AppendLine(" - " + error);
            }
            return new FormatException(message.ToString());
        }
    }
}
