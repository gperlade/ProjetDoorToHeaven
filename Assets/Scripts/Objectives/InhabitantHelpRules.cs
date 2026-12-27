using System;

namespace DoorToHeaven.Objectives
{
    /// <summary>Ce qu'un habitant fait pour l'équipe (étape 149). Sauvegardé : ne pas renuméroter.</summary>
    [Flags]
    public enum InhabitantHelp
    {
        None = 0,
        /// <summary>Il soigne celui qui lui parle et les soldats à côté.</summary>
        Herbs = 1,
        /// <summary>Il montre où sont les ennemis que l'équipe ne voit pas.</summary>
        Intel = 2,
        /// <summary>Il connaît une adresse de la porte.</summary>
        Address = 4,
        /// <summary>Il donne des matériaux cachés.</summary>
        Gift = 8
    }

    /// <summary>
    /// Aide des habitants (étape 149), logique pure testée. Pas de tirage : chacun donne ce qui manque le plus à l'équipe à ce moment-là. Les trois
    /// premières aides ne servent qu'une fois par mission ; ensuite, ce sont des matériaux.
    /// </summary>
    public static class InhabitantHelpRules
    {
        /// <summary>Points de vie rendus à chacun.</summary>
        public const int HerbsHealing = 3;
        /// <summary>Il ne soigne pas une égratignure : l'aide servirait mieux plus tard.</summary>
        public const int MinWound = 2;
        /// <summary>Matériaux d'un villageois, et d'un mineur.</summary>
        public const int GiftTrinium = 3;
        public const int GiftNaquadah = 2;
        /// <summary>Confiance gagnée si le lieu est libéré sans tuer personne, et perdue pour chaque habitant tué par nos explosions.</summary>
        public const int FreedConfidence = 2;
        public const int VictimConfidence = 2;

        /// <summary>L'Archéologue connaît leur langue : il obtient deux aides au lieu d'une.</summary>
        public static int GetHelpCount(bool speaksTheirLanguage) => speaksTheirLanguage ? 2 : 1;

        /// <summary>
        /// Prochaine aide. given : celles déjà données ; worstWound : points de vie qui manquent au plus blessé, à portée de soin ;
        /// hiddenEnemies : ennemis que l'équipe ne voit pas.
        /// </summary>
        public static InhabitantHelp Choose(InhabitantHelp given, int worstWound, int hiddenEnemies)
        {
            if (worstWound >= MinWound && (given & InhabitantHelp.Herbs) == 0)
            {
                return InhabitantHelp.Herbs;
            }
            if (hiddenEnemies > 0 && (given & InhabitantHelp.Intel) == 0)
            {
                return InhabitantHelp.Intel;
            }
            return (given & InhabitantHelp.Address) == 0 ? InhabitantHelp.Address : InhabitantHelp.Gift;
        }

        /// <summary>Matériaux donnés par un habitant.</summary>
        public static (int naquadah, int trinium) GetGift(bool isMiner) => isMiner ? (GiftNaquadah, 0) : (0, GiftTrinium);

        /// <summary>Confiance à la fin de la mission.</summary>
        public static int GetConfidence(bool zoneSecured, int victims) => victims > 0 ? -VictimConfidence * victims : zoneSecured ? FreedConfidence : 0;

        /// <summary>Texte au-dessus du soldat, en majuscules. count : ennemis montrés, ou points de vie rendus.</summary>
        public static string Format(InhabitantHelp help, int count, bool isMiner)
        {
            switch (help)
            {
                case InhabitantHelp.Herbs: return $"IL SOIGNE : +{count} PV";
                case InhabitantHelp.Intel: return count > 1 ? $"IL MONTRE {count} ENNEMIS" : "IL MONTRE UN ENNEMI";
                case InhabitantHelp.Address: return "IL CONNAÎT UNE ADRESSE";
                case InhabitantHelp.Gift: return isMiner ? $"IL DONNE {GiftNaquadah} NAQUADAH" : $"IL DONNE {GiftTrinium} TRINIUM";
                default: return string.Empty;
            }
        }
    }
}
