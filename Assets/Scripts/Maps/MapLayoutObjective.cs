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

        /// <summary>Vrai si la carte a un objectif posé dans le site (toutes les missions sauf l'élimination).</summary>
        public bool HasObjective { get; private set; }
        public Vector2Int ObjectiveCell { get; private set; }
        /// <summary>'A', 'N' ou 'Q' ('.' sans objectif).</summary>
        public char ObjectiveSymbol { get; private set; } = EmptySymbol;
        /// <summary>Distance de marche (en cases) entre la zone d'arrivée et l'objectif ; 0 pour une carte lue dans un fichier.</summary>
        public int ObjectiveDistance { get; private set; }

        public static bool IsObjectiveSymbol(char symbol)
        {
            return symbol == ArtifactSymbol || symbol == DeviceSymbol || symbol == CaptiveSymbol;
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
