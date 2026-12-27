using System;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Units;

namespace DoorToHeaven.Campaign
{
    /// <summary>Réglages du sarcophage goa'uld (étape 115), créés par CampaignSettings et rangés dans MedicalRules.</summary>
    public sealed class SarcophagusRules
    {
        /// <summary>Chances sur 100 d'en trouver un : seigneur goa'uld vaincu (zone sécurisée), vaisseau abordé.</summary>
        public int LordChance = 25;
        public int ShipChance = 60;
        /// <summary>Jours de recharge après chaque usage.</summary>
        public int RechargeDays = 10;
        /// <summary>Dépendance : chances sur 100 ajoutées par chaque usage déjà fait sur le même soldat (0 au premier).</summary>
        public int AddictionChance = 40;
    }

    /// <summary>Sarcophage de la base, sauvegardé dans la partie.</summary>
    [Serializable]
    public sealed class SarcophagusState
    {
        public bool owned;
        public int rechargeHours;
    }

    /// <summary>Peut-on allonger ce soldat dans le sarcophage ? Sinon, pourquoi.</summary>
    public enum SarcophagusCheck
    {
        Ok = 0,
        /// <summary>Pas de sarcophage, ou ce soldat n'est pas blessé : rien à proposer.</summary>
        NotOffered = 1,
        Recharging = 2,
        NoInfirmary = 3,
        /// <summary>Hôte de la Tok'ra (étape 162) : son symbiote ne se servirait jamais d'une telle machine.</summary>
        Refused = 4
    }

    /// <summary>
    /// Sarcophage goa'uld (étape 115), butin unique installé à l'infirmerie : un blessé en sort aussitôt guéri et reposé. Mais à force, il rend
    /// dépendant : une séquelle de plus, que seule l'infirmerie peut soigner. Il ne ramène pas les morts : la mort reste définitive.
    /// </summary>
    public static class CampaignSarcophagus
    {
        public const string LordKey = "goauld";
        private static readonly Random SharedRandom = new Random();

        /// <summary>Vrai si l'équipe a un sarcophage.</summary>
        public static bool IsOwned(CampaignState state) => state?.sarcophagus != null && state.sarcophagus.owned;

        /// <summary>Chances sur 100 que cette mission en rapporte un (0 : déjà un, défaite, ou rien d'un Goa'uld).</summary>
        public static int GetChance(CampaignState state, MissionReport report, SarcophagusRules rules)
        {
            if (state == null || report == null || rules == null || !report.victory || IsOwned(state))
            {
                return 0;
            }
            if (report.shipTaken)
            {
                return rules.ShipChance;
            }
            bool lord = report.defeatedEnemies.Exists(enemy => enemy.typeKey == LordKey && enemy.count > 0);
            return lord ? rules.LordChance : 0;
        }

        /// <summary>Retour de mission : le butin, et une nouvelle à lire.</summary>
        internal static void ApplyMission(CampaignState state, MissionReport report, SarcophagusRules rules, Random random = null)
        {
            int chance = GetChance(state, report, rules);
            if (chance <= 0 || (random ?? SharedRandom).Next(100) >= chance)
            {
                return;
            }
            Give(state);
            report.sarcophagusFound = true;
        }

        internal static void Give(CampaignState state)
        {
            state.sarcophagus = new SarcophagusState { owned = true };
            state.storyNews ??= new System.Collections.Generic.List<StoryNews>();
            state.storyNews.Add(new StoryNews { type = StoryNewsType.Sarcophagus });
        }

        internal static void Progress(CampaignState state, int hours)
        {
            if (IsOwned(state))
            {
                state.sarcophagus.rechargeHours = Math.Max(0, state.sarcophagus.rechargeHours - hours);
            }
        }

        public static SarcophagusCheck Check(CampaignState state, SoldierRecord soldier, MedicalRules medical)
        {
            if (!IsOwned(state) || medical?.Sarcophagus == null || soldier == null || soldier.status != SoldierStatus.Wounded || soldier.awakening || soldier.treating)
            {
                return SarcophagusCheck.NotOffered;
            }
            if (CampaignHosts.IsHost(soldier))
            {
                return SarcophagusCheck.Refused; // étape 162
            }
            if (state.sarcophagus.rechargeHours > 0)
            {
                return SarcophagusCheck.Recharging;
            }
            return CampaignMedical.GetBeds(state, medical) > 0 ? SarcophagusCheck.Ok : SarcophagusCheck.NoInfirmary;
        }

        /// <summary>Risque de dépendance de son prochain passage, en %.</summary>
        public static int GetRisk(SoldierRecord soldier, SarcophagusRules rules)
        {
            return soldier == null || rules == null ? 0 : Math.Min(100, Math.Max(0, soldier.sarcophagusUses) * rules.AddictionChance);
        }

        /// <summary>Guérison immédiate, repos compris ; la machine se recharge ensuite.</summary>
        public static SarcophagusCheck TryUse(CampaignState state, SoldierRecord soldier, MedicalRules medical, Random random = null)
        {
            SarcophagusCheck check = Check(state, soldier, medical);
            if (check != SarcophagusCheck.Ok)
            {
                return check;
            }
            int risk = GetRisk(soldier, medical.Sarcophagus);
            soldier.sarcophagusUses++;
            soldier.woundPoints = 0;
            soldier.fatigueHours = 0;
            soldier.status = SoldierStatus.Active;
            state.sarcophagus.rechargeHours = Math.Max(1, medical.Sarcophagus.RechargeDays) * BaseConstruction.HoursPerDay;
            if (risk > 0 && (random ?? SharedRandom).Next(100) < risk)
            {
                soldier.trauma = SoldierTrauma.Addiction; // même endurci : c'est la machine, pas la guerre
            }
            return SarcophagusCheck.Ok;
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        /// <summary>Texte du bouton de la fiche.</summary>
        public static string FormatButton(CampaignState state, SoldierRecord soldier, MedicalRules medical)
        {
            switch (Check(state, soldier, medical))
            {
                case SarcophagusCheck.Recharging: return "SARCOPHAGE\n<size=16>recharge : " + CampaignMedical.FormatDuration(state.sarcophagus.rechargeHours) + "</size>";
                case SarcophagusCheck.NoInfirmary: return "SARCOPHAGE\n<size=16>infirmerie arrêtée</size>";
                case SarcophagusCheck.Refused: return "SARCOPHAGE\n<size=16>un Tok'ra refuse</size>";
                default:
                    int risk = GetRisk(soldier, medical?.Sarcophagus);
                    return "SARCOPHAGE\n<size=16>" + (risk > 0 ? $"guéri ; dépendance {risk} %" : "guéri tout de suite") + "</size>";
            }
        }

        public static string FormatReport(MissionReport report)
        {
            return report != null && report.sarcophagusFound ? "<b>Un sarcophage goa'uld a été rapporté à la base.</b>" : string.Empty;
        }

        public static bool IsNews(StoryNews news) => news.type == StoryNewsType.Sarcophagus;

        public static string FormatNewsTitle() => "LE SARCOPHAGE";

        public static string FormatNewsBody(SarcophagusRules rules)
        {
            rules ??= new SarcophagusRules();
            return "L'équipe a rapporté un sarcophage goa'uld en état de marche. Il est installé à l'infirmerie.\n\n"
                + "Un blessé qu'on y allonge en sort guéri et reposé, tout de suite : bouton SARCOPHAGE de sa fiche (PERSONNEL). "
                + $"La machine se recharge ensuite pendant {rules.RechargeDays} jours.\n\n"
                + "Les Tok'ra refusent de s'en servir, et ils ont leurs raisons. Le premier passage est sans danger ; ensuite, le même soldat risque "
                + $"de devenir <b>dépendant</b> ({rules.AddictionChance} % au deuxième, {Math.Min(100, 2 * rules.AddictionChance)} % au troisième) : "
                + $"{TraumaEffects.GetEffect(SoldierTrauma.Addiction)}, jusqu'à une vraie cure.";
        }
    }
}
