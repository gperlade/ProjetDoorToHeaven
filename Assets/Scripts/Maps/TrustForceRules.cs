using System;
using DoorToHeaven.Campaign;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Hommes du Trust sur une carte (étape 145), logique pure testée : leurs groupes par défaut, et ce que devient le plan de mission. Ils n'ont ni
    /// canon goa'uld, ni prêtre, ni planeur ; ils arrivent en renfort par des anneaux volés, comme dans la série.
    /// </summary>
    public static class TrustForceRules
    {
        /// <summary>Niveaux de menace où ils ont un, puis deux points de vie de plus : ils s'équipent avec ce qu'ils nous volent.</summary>
        public const int ToughLevel = 5;
        public const int VeryToughLevel = 7;

        /// <summary>Le plan mène à une base du Trust : un avant-poste d'humains. Le quartier général est gardé par le directeur.</summary>
        public static void Prepare(MissionPlan plan, bool isHeadquarters)
        {
            plan.trust = true;
            plan.infested = false;
            plan.site = SiteKind.EarthOutpost;
            plan.enemyHealthBonus += plan.threatLevel >= VeryToughLevel ? 2 : plan.threatLevel >= ToughLevel ? 1 : 0;
            plan.siteGuards = isHeadquarters ? new[] { CampaignTrust.DirectorKey, CampaignTrust.CommandoKey, CampaignTrust.CommandoKey } : Array.Empty<string>();
        }

        /// <summary>Groupes du Trust par défaut ; en jeu, ils viennent d'EnemyForces.asset.</summary>
        public static EnemyForceTable CreateDefault()
        {
            const string agent = CampaignTrust.AgentKey, commando = CampaignTrust.CommandoKey, chief = CampaignTrust.ChiefKey;
            return new EnemyForceTable(new[]
            {
                new EnemyForceGroup(new[] { chief, agent }, 1, 3, 1, true),
                new EnemyForceGroup(new[] { chief, agent, agent }, 3, 5, 1, true),
                new EnemyForceGroup(new[] { chief, commando, agent }, 4, 8, 2, true),
                new EnemyForceGroup(new[] { agent, agent }, 1, 5, 3),
                new EnemyForceGroup(new[] { commando, agent }, 3, 7, 2),
                new EnemyForceGroup(new[] { agent, agent, agent }, 4, 8, 2),
                new EnemyForceGroup(new[] { commando, agent, agent }, 6, 8, 3),
                new EnemyForceGroup(new[] { commando, commando }, 7, 8, 1)
            });
        }
    }
}
