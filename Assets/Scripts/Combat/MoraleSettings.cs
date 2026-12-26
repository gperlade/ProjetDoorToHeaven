using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Réglages du moral (étape 66), enregistrés dans Assets/Data/Soldiers/MoraleSettings.asset et communs aux deux camps.
    /// Modifiable dans l'Inspector, même pendant le jeu. Décocher « Enabled » coupe tout le système.
    /// </summary>
    [CreateAssetMenu(fileName = "MoraleSettings", menuName = "Door to Heaven/Morale Settings")]
    public sealed class MoraleSettings : ScriptableObject
    {
        [Tooltip("Décoché : personne n'est jamais secoué.")]
        [SerializeField] private bool enabledInGame = true;
        [Tooltip("Distance à laquelle on est touché par la chute d'un camarade, en cases (diagonales comprises).")]
        [SerializeField, Min(0)] private int radius = 10;

        [Header("Soldats")]
        [Tooltip("Chance qu'un soldat sans grade soit secoué quand un camarade tombe, en pourcentage.")]
        [SerializeField, Range(0, 100)] private int soldierChance = 30;
        [Tooltip("Points retirés à cette chance par grade.")]
        [SerializeField, Range(0, 100)] private int chancePerRank = 10;

        [Header("Ennemis")]
        [Tooltip("Chance qu'un ennemi soit secoué quand un des siens tombe, en pourcentage.")]
        [SerializeField, Range(0, 100)] private int enemyChance = 25;
        [Tooltip("La même chance quand c'est un officier qui tombe.")]
        [SerializeField, Range(0, 100)] private int officerChance = 60;

        [Header("Effet")]
        [Tooltip("Points d'action perdus au début du prochain tour.")]
        [SerializeField, Range(0, 2)] private int lostActionPoints = 1;
        [Tooltip("Malus de visée jusqu'à la fin de ce tour, en points.")]
        [SerializeField, Range(0, 50)] private int aimPenalty = 10;

        public bool Enabled => enabledInGame;
        public int Radius => radius;
        public int SoldierChance => soldierChance;
        public int ChancePerRank => chancePerRank;
        public int EnemyChance => enemyChance;
        public int OfficerChance => officerChance;
        public int LostActionPoints => lostActionPoints;
        public int AimPenalty => aimPenalty;

        /// <summary>Active ou coupe le moral (tests).</summary>
        internal void SetEnabled(bool isEnabled) => enabledInGame = isEnabled;

        /// <summary>Chances imposées (tests).</summary>
        internal void SetChances(int soldier, int perRank, int enemy, int officer)
        {
            soldierChance = soldier;
            chancePerRank = perRank;
            enemyChance = enemy;
            officerChance = officer;
        }
    }
}
