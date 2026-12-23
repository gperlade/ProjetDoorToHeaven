using UnityEngine;

namespace DoorToHeaven.Units
{
    /// <summary>
    /// Grade d'un soldat en mission (étape 34), donné par la campagne (CampaignMissionBridge) : abréviation devant son nom
    /// (« Sgt Ren Nakamura ») et insigne sur sa vignette. Hors campagne (scène lancée directement), le soldat n'en a pas.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnitRank : MonoBehaviour
    {
        /// <summary>Grade : 0 = premier grade … 5 = dernier.</summary>
        public int Rank { get; private set; }

        /// <summary>Vrai pour les grades jaffa (insigne doré).</summary>
        public bool IsJaffa { get; private set; }

        public string RankName { get; private set; } = string.Empty;
        public string Abbreviation { get; private set; } = string.Empty;

        public void Configure(int rank, bool jaffa, string rankName, string abbreviation)
        {
            Rank = Mathf.Max(0, rank);
            IsJaffa = jaffa;
            RankName = rankName ?? string.Empty;
            Abbreviation = abbreviation ?? string.Empty;
        }

        /// <summary>Nom affiché avec l'abréviation du grade (« Sgt Ren Nakamura ») ; le nom seul sans grade.</summary>
        public static string GetRankedName(Unit unit)
        {
            if (unit == null)
            {
                return string.Empty;
            }
            return unit.TryGetComponent(out UnitRank rank) && !string.IsNullOrEmpty(rank.Abbreviation)
                ? $"{rank.Abbreviation} {unit.DisplayName}"
                : unit.DisplayName;
        }
    }
}
