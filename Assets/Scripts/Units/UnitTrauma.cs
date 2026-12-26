using UnityEngine;

namespace DoorToHeaven.Units
{
    /// <summary>Séquelle d'un soldat (étape 96). Les numéros sont enregistrés dans les sauvegardes : ne jamais les changer.</summary>
    public enum SoldierTrauma
    {
        None = 0,
        /// <summary>Vieille blessure : une case de moins par déplacement.</summary>
        OldWound = 1,
        /// <summary>Main qui tremble : vise moins bien de loin.</summary>
        ShakyHands = 2,
        /// <summary>Nerfs à vif : plus facilement secoué.</summary>
        FrayedNerves = 3,
        /// <summary>Peur du noir : vise moins bien la nuit.</summary>
        NightTerrors = 4,
        /// <summary>Dépendance au sarcophage goa'uld (étape 115) : jamais tirée au hasard après une mission.</summary>
        Addiction = 5
    }

    /// <summary>Effets et noms des séquelles, au même endroit pour la base et le combat.</summary>
    public static class TraumaEffects
    {
        /// <summary>Séquelles qu'une mission peut laisser (la dépendance n'en est pas une).</summary>
        public const int Count = 4;
        public const int AddictionAim = 10;
        public const int MovePenalty = 1;
        public const int LongRangeAim = 10;
        /// <summary>« De loin » : au-delà de ce nombre de cases.</summary>
        public const int LongRange = 10;
        public const int NightAim = 10;
        public const int ShakenBonus = 25;
        /// <summary>Endurci (séquelle surmontée) : chance d'être secoué en moins.</summary>
        public const int HardenedShaken = 10;

        public static string GetLabel(SoldierTrauma trauma)
        {
            switch (trauma)
            {
                case SoldierTrauma.OldWound: return "Vieille blessure";
                case SoldierTrauma.ShakyHands: return "Main qui tremble";
                case SoldierTrauma.FrayedNerves: return "Nerfs à vif";
                case SoldierTrauma.NightTerrors: return "Peur du noir";
                case SoldierTrauma.Addiction: return "Dépendance au sarcophage";
                default: return string.Empty;
            }
        }

        /// <summary>L'effet en quelques mots, sans majuscule ni point.</summary>
        public static string GetEffect(SoldierTrauma trauma)
        {
            switch (trauma)
            {
                case SoldierTrauma.OldWound: return $"{MovePenalty} case de moins par déplacement";
                case SoldierTrauma.ShakyHands: return $"précision −{LongRangeAim} au-delà de {LongRange} cases";
                case SoldierTrauma.FrayedNerves: return $"{ShakenBonus} % de chances en plus d'être secoué";
                case SoldierTrauma.NightTerrors: return $"précision −{NightAim} la nuit";
                case SoldierTrauma.Addiction: return $"précision −{AddictionAim}";
                default: return string.Empty;
            }
        }
    }

    /// <summary>
    /// Séquelle d'un soldat pendant une mission (étape 96), posée par la campagne (CampaignMissionBridge). Elle ne change pas en mission.
    /// Hors campagne : personne n'en a.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UnitTrauma : MonoBehaviour
    {
        private bool isNight;

        public SoldierTrauma Trauma { get; private set; }
        /// <summary>Séquelle surmontée : le soldat garde son calme.</summary>
        public bool IsHardened { get; private set; }

        public void Configure(SoldierTrauma trauma, bool hardened, bool night)
        {
            Trauma = trauma;
            IsHardened = hardened;
            isNight = night;
        }

        /// <summary>Malus de visée (positif) pour un tir à cette distance, en cases ; 0 sans séquelle.</summary>
        public static int GetAimPenalty(Unit unit, float distance, out string label)
        {
            label = string.Empty;
            if (unit == null || !unit.TryGetComponent(out UnitTrauma trauma))
            {
                return 0;
            }
            int penalty = trauma.Trauma == SoldierTrauma.ShakyHands && distance > TraumaEffects.LongRange ? TraumaEffects.LongRangeAim
                : trauma.Trauma == SoldierTrauma.NightTerrors && trauma.isNight ? TraumaEffects.NightAim
                : trauma.Trauma == SoldierTrauma.Addiction ? TraumaEffects.AddictionAim : 0;
            label = penalty > 0 ? TraumaEffects.GetLabel(trauma.Trauma) : string.Empty;
            return penalty;
        }

        /// <summary>Cases de moins par déplacement.</summary>
        public static int GetMovePenalty(Component unit)
        {
            return unit != null && unit.TryGetComponent(out UnitTrauma trauma) && trauma.Trauma == SoldierTrauma.OldWound ? TraumaEffects.MovePenalty : 0;
        }

        /// <summary>Chance en plus (ou en moins) d'être secoué quand un camarade tombe.</summary>
        public static int GetShakenBonus(Component unit)
        {
            if (unit == null || !unit.TryGetComponent(out UnitTrauma trauma))
            {
                return 0;
            }
            return trauma.Trauma == SoldierTrauma.FrayedNerves ? TraumaEffects.ShakenBonus : trauma.IsHardened ? -TraumaEffects.HardenedShaken : 0;
        }

        /// <summary>« Séquelle, Nerfs à vif : 25 % de chances en plus d'être secoué », « Endurci… », ou vide.</summary>
        public static string Format(Unit unit)
        {
            if (unit == null || !unit.TryGetComponent(out UnitTrauma trauma))
            {
                return string.Empty;
            }
            return trauma.Trauma != SoldierTrauma.None ? $"Séquelle, {TraumaEffects.GetLabel(trauma.Trauma)} : {TraumaEffects.GetEffect(trauma.Trauma)}"
                : trauma.IsHardened ? "Endurci : moins facilement secoué" : string.Empty;
        }
    }
}
