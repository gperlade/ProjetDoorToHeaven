using System.Collections.Generic;
using Vector2Int = UnityEngine.Vector2Int;

namespace DoorToHeaven.Maps
{
    /// <summary>Étape 40d : l'objectif de la mission dans le plan (artefact, prisonnier ou générateur), une case du site principal.</summary>
    public sealed partial class MapLayout
    {
        /// <summary>Artefact sur son socle (récupération) : couverture partielle.</summary>
        public const char ArtifactSymbol = 'A';
        /// <summary>Générateur au naquadah (sabotage) : couverture totale.</summary>
        public const char DeviceSymbol = 'N';
        /// <summary>Case du prisonnier (sauvetage) : occupée par un personnage, pas par un obstacle.</summary>
        public const char CaptiveSymbol = 'Q';
        /// <summary>Dalle gravée des Anciens (exploration, étape 125) : posée à plat, on marche dessus.</summary>
        public const char SlabSymbol = 'I';

        /// <summary>Vrai si la carte a un objectif posé dans le site (toutes les missions sauf l'élimination).</summary>
        public bool HasObjective { get; private set; }
        public Vector2Int ObjectiveCell { get; private set; }
        /// <summary>'A', 'N', 'Q' ou 'I' ('.' sans objectif).</summary>
        public char ObjectiveSymbol { get; private set; } = EmptySymbol;
        /// <summary>Distance de marche (en cases) entre la zone d'arrivée et l'objectif ; 0 pour une carte lue dans un fichier.</summary>
        public int ObjectiveDistance { get; private set; }

        /// <summary>
        /// Défense (étape 49) : cases autour de l'objectif où l'escouade se place avant l'attaque. Vide pour les autres missions,
        /// qui commencent dans la zone d'arrivée.
        /// </summary>
        public IReadOnlyList<Vector2Int> DefenseCells => defenseCells;

        /// <summary>Zone de déploiement : autour de l'objectif défendu, sinon la zone d'arrivée.</summary>
        public IReadOnlyList<Vector2Int> StartCells => defenseCells.Count > 0 ? (IReadOnlyList<Vector2Int>)defenseCells : deploymentCells;

        private readonly List<Vector2Int> defenseCells = new List<Vector2Int>();

        /// <summary>L'escouade est déjà sur place : zone autour de l'objectif, et soldats sur les premières cases de starts.</summary>
        public void SetDefense(IReadOnlyList<Vector2Int> cells, IReadOnlyList<Vector2Int> starts)
        {
            defenseCells.Clear();
            defenseCells.AddRange(cells);
            for (int i = 0; i < soldierStarts.Count && i < starts.Count; i++)
            {
                soldierStarts[i] = new SoldierStart(soldierStarts[i].Number, starts[i].x, starts[i].y);
            }
        }

        /// <summary>Défense de la base (étape 56) : cases de départ des gardes qui se battent avec l'équipe (vide pour les autres missions).</summary>
        public IReadOnlyList<Vector2Int> GuardStarts => guardStarts;

        private readonly List<Vector2Int> guardStarts = new List<Vector2Int>();

        public void AddGuardStart(Vector2Int cell)
        {
            guardStarts.Add(cell);
        }

        /// <summary>
        /// Caches ennemies (étape 71) : cases et distances de marche depuis l'arrivée. Elles ne gênent pas les déplacements.
        /// Exploration (étape 125) : les dalles isolées, en plus de celle du site ; il n'y a alors pas de cache.
        /// </summary>
        public IReadOnlyList<(Vector2Int cell, int distance)> CacheSpots => cacheSpots;

        private readonly List<(Vector2Int cell, int distance)> cacheSpots = new List<(Vector2Int cell, int distance)>();

        public void AddCacheSpot(Vector2Int cell, int walkingDistance)
        {
            cacheSpots.Add((cell, walkingDistance));
        }

        /// <summary>Habitants à sauver (étape 105) ou cachés dans le site (étape 149), sur leurs cases ; vide pour les autres missions.</summary>
        public IReadOnlyList<Vector2Int> VillagerCells => villagerCells;

        private readonly List<Vector2Int> villagerCells = new List<Vector2Int>();

        public void AddVillagerCell(Vector2Int cell)
        {
            villagerCells.Add(cell);
        }

        public static bool IsObjectiveSymbol(char symbol)
        {
            return symbol == ArtifactSymbol || symbol == DeviceSymbol || symbol == CaptiveSymbol || symbol == SlabSymbol;
        }

        public void SetObjective(int x, int z, char symbol, int walkingDistance)
        {
            HasObjective = true;
            ObjectiveCell = new Vector2Int(x, z);
            ObjectiveSymbol = symbol;
            ObjectiveDistance = walkingDistance;
            objects[x, z] = symbol;
        }
    }
}
