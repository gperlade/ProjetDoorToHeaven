using System;
using UnityEngine;

namespace DoorToHeaven.Campaign
{
    /// <summary>Un grade : nom complet et abréviation placée devant le nom du soldat (« Sergent », « Sgt »).</summary>
    [Serializable]
    public struct RankTitle
    {
        public string name;
        public string abbreviation;

        public RankTitle(string rankName, string rankAbbreviation)
        {
            name = rankName;
            abbreviation = rankAbbreviation;
        }
    }

    /// <summary>
    /// Réglages de la progression des soldats (étape 34, validé le 2026-12-23), modifiables dans l'Inspector
    /// (Assets/Data/Campaign/ProgressionSettings.asset) : expérience gagnée, seuils des grades, noms des grades.
    /// Les améliorations et les compétences de chaque grade sont dans la fiche de chaque classe.
    /// </summary>
    [CreateAssetMenu(fileName = "ProgressionSettings", menuName = "Door to Heaven/Réglages de progression")]
    public sealed class ProgressionSettings : ScriptableObject
    {
        /// <summary>Grades humains (6), du premier au dernier.</summary>
        public static readonly RankTitle[] DefaultEarthRanks =
        {
            new RankTitle("Recrue", "Rec"),
            new RankTitle("Soldat de 1re classe", "1CL"),
            new RankTitle("Caporal", "Cal"),
            new RankTitle("Sergent", "Sgt"),
            new RankTitle("Lieutenant", "Lt"),
            new RankTitle("Capitaine", "Cne")
        };

        /// <summary>
        /// Grades jaffa (6). Seul le dernier, Prima (Premier Prime), vient de la série ; les autres sont inventés pour le jeu.
        /// </summary>
        public static readonly RankTitle[] DefaultJaffaRanks =
        {
            new RankTitle("Novice", "Nov"),
            new RankTitle("Guerrier", "Gue"),
            new RankTitle("Garde du temple", "Gar"),
            new RankTitle("Maître d'armes", "Mtr"),
            new RankTitle("Second Prime", "2nd"),
            new RankTitle("Prima", "Prima")
        };

        [Header("Expérience gagnée")]
        [Tooltip("Expérience par ennemi éliminé (5 depuis l'étape 38 ; 10 avant).")]
        [SerializeField, Min(0)] private int xpPerKill = 5;
        [Tooltip("Expérience de chaque survivant d'une mission (réussie ou non).")]
        [SerializeField, Min(0)] private int xpPerMission = 10;
        [Tooltip("Expérience en plus pour chaque survivant d'une mission réussie.")]
        [SerializeField, Min(0)] private int xpVictoryBonus = 5;

        [Header("Grades")]
        [Tooltip("Expérience totale nécessaire pour chaque promotion : 2e grade, 3e grade… (une valeur par promotion, en ordre croissant).")]
        [SerializeField] private int[] rankThresholds = { 20, 60, 120, 200, 300 };
        [Tooltip("Grades des soldats de la Terre (un de plus que de seuils).")]
        [SerializeField] private RankTitle[] earthRanks = (RankTitle[])DefaultEarthRanks.Clone();
        [Tooltip("Grades des Jaffa (un de plus que de seuils). Le dernier est Prima (Premier Prime).")]
        [SerializeField] private RankTitle[] jaffaRanks = (RankTitle[])DefaultJaffaRanks.Clone();

        public int XpPerKill => xpPerKill;
        public int XpPerMission => xpPerMission;
        public int XpVictoryBonus => xpVictoryBonus;
        public int[] RankThresholds => rankThresholds;
        public RankTitle[] EarthRanks => earthRanks;
        public RankTitle[] JaffaRanks => jaffaRanks;
    }
}
