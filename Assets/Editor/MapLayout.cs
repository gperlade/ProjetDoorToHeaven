using System;
using System.Collections.Generic;
using System.Text;
using Vector2Int = UnityEngine.Vector2Int;

namespace DoorToHeaven.EditorTools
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

        public EnemyStart(char letter, int x, int z)
        {
            Letter = letter;
            X = x;
            Z = z;
        }
    }

    /// <summary>
    /// Plan d'une carte, lu depuis un fichier texte (voir Assets/Data/Maps/ForestTest.txt).
    ///
    /// Coordonnées : x va de l'ouest (0) vers l'est, z va du sud (0) vers le nord.
    /// Dans le fichier, la première ligne est le nord : elle correspond donc au z le plus grand.
    /// </summary>
    public sealed class MapLayout
    {
        public const int MaxLevel = 3;
        public const char TreeSymbol = 'T';
        public const char RockSymbol = 'R';
        public const char EmptySymbol = '.';
        public const char DeploymentSymbol = 'D';

        private const string HeightsSection = "[HEIGHTS]";
        private const string ObjectsSection = "[OBJECTS]";
        private const string GroupsSection = "[GROUPS]";
        private const string TypesSection = "[TYPES]";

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
        private readonly Dictionary<char, string> enemyTypes = new Dictionary<char, string>();

        public int Width { get; }
        public int Depth { get; }

        private MapLayout(int width, int depth)
        {
            Width = width;
            Depth = depth;
            levels = new int[width, depth];
            ramps = new RampDirection[width, depth];
            objects = new char[width, depth];
        }

        /// <summary>Niveau de la case. Pour une rampe : le niveau du bas.</summary>
        public int GetLevel(int x, int z) => levels[x, z];

        public RampDirection GetRamp(int x, int z) => ramps[x, z];

        /// <summary>Objet posé sur la case : 'T', 'R' ou '.'.</summary>
        public char GetObject(int x, int z) => objects[x, z];

        /// <summary>Positions de départ des soldats (chiffres 1 à 9 du plan), triées par numéro.</summary>
        public IReadOnlyList<SoldierStart> SoldierStarts => soldierStarts;

        /// <summary>Positions de départ des ennemis (lettres a à z du plan), triées par lettre.</summary>
        public IReadOnlyList<EnemyStart> EnemyStarts => enemyStarts;

        /// <summary>Cases de la zone de déploiement (symboles D et positions de départ des soldats), en (x, z).</summary>
        public IReadOnlyList<Vector2Int> DeploymentCells => deploymentCells;

        /// <summary>
        /// Groupe d'un ennemi (section [GROUPS] du plan). Un ennemi absent de la section forme un groupe à lui seul
        /// (numéro 1000 + rang de sa lettre, pour ne jamais rencontrer un numéro du plan).
        /// </summary>
        public int GetEnemyGroup(char letter)
        {
            return enemyGroups.TryGetValue(letter, out int group) ? group : 1000 + (letter - 'a');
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

            if (errors.Count > 0)
            {
                throw BuildException(sourceName, errors);
            }
            return layout;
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
        /// par des espaces). La clé est vérifiée par le constructeur de la scène, qui connaît les types existants.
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

                    if (symbol != EmptySymbol && symbol != TreeSymbol && symbol != RockSymbol && symbol != DeploymentSymbol && !isSoldier && !isEnemy)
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
                        deploymentCells.Add(new Vector2Int(x, z));
                        objects[x, z] = EmptySymbol; // une case de déploiement est vide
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
                        objects[x, z] = EmptySymbol; // un ennemi n'est pas un obstacle
                        continue;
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
                            deploymentCells.Add(new Vector2Int(x, z)); // la position de départ fait partie de la zone
                        }
                        objects[x, z] = EmptySymbol; // un soldat n'est pas un obstacle
                        continue;
                    }

                    objects[x, z] = symbol;
                }
            }

            soldierStarts.Sort((a, b) => a.Number.CompareTo(b.Number));
            enemyStarts.Sort((a, b) => a.Letter.CompareTo(b.Letter));
        }

        private bool IsInside(int x, int z) => x >= 0 && x < Width && z >= 0 && z < Depth;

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
