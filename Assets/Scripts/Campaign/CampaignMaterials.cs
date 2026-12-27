using System;
using System.Collections.Generic;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Matériaux de la base (étape 46), sans Unity : le naquadah (énergie des armes ennemies) et le trinium (métal des armures).
    /// Ils se récupèrent sur les ennemis éliminés quand la zone est sécurisée, et servent à la recherche et à l'atelier.
    /// </summary>
    public static class CampaignMaterials
    {
        public static bool CanPay(CampaignState state, int naquadah, int trinium)
        {
            return state != null && state.naquadah >= naquadah && state.trinium >= trinium;
        }

        public static void Pay(CampaignState state, int naquadah, int trinium)
        {
            state.naquadah = Math.Max(0, state.naquadah - Math.Max(0, naquadah));
            state.trinium = Math.Max(0, state.trinium - Math.Max(0, trinium));
        }

        /// <summary>
        /// Matériaux rapportés d'une mission : rien après une défaite ; en plus, le bonus de recherche (arrondi au supérieur).
        /// Le bilan garde les quantités vraiment reçues, pour le rapport.
        /// </summary>
        public static void Collect(CampaignState state, MissionReport report)
        {
            if (state == null || report == null)
            {
                return;
            }
            state.naquadah += Math.Max(0, report.cacheNaquadah); // étape 71 : ce que l'escouade a dans ses sacs, même après un repli
            state.trinium += Math.Max(0, report.cacheTrinium);
            state.naquadah += Math.Max(0, report.lootNaquadah); // étape 167 : le butin ramassé, même après un repli
            state.trinium += Math.Max(0, report.lootTrinium);
            state.tacticsPoints += Math.Max(0, report.lootTactics);
            state.budget += Math.Max(0, report.lootMoney);
            if (!report.victory)
            {
                report.naquadah = 0;
                report.trinium = 0;
                return;
            }
            int bonus = (state.bonuses != null ? state.bonuses.recoveredMaterials : 0)
                + CampaignDirectives.GetValue(state, DirectiveType.Materials); // étape 98
            report.naquadah = AddPercent(report.naquadah, bonus);
            report.trinium = AddPercent(report.trinium, bonus);
            state.naquadah += report.naquadah;
            state.trinium += report.trinium;
        }

        private static int AddPercent(int amount, int percent)
        {
            return amount <= 0 ? 0 : (amount * (100 + Math.Max(0, percent)) + 99) / 100;
        }

        /// <summary>« 4 naquadah, 6 trinium » (vide s'il n'y en a pas).</summary>
        public static string Format(int naquadah, int trinium)
        {
            var parts = new List<string>(2);
            if (naquadah > 0)
            {
                parts.Add($"{naquadah} naquadah");
            }
            if (trinium > 0)
            {
                parts.Add($"{trinium} trinium");
            }
            return string.Join(", ", parts);
        }

        /// <summary>Prix complet : « 20 000 $, 4 naquadah ».</summary>
        public static string FormatPrice(long cost, int naquadah, int trinium)
        {
            string materials = Format(naquadah, trinium);
            return CampaignRules.FormatBudget(cost) + (materials.Length > 0 ? ", " + materials : string.Empty);
        }

        /// <summary>Stock de la base : « Naquadah : 4 — Trinium : 6 ».</summary>
        public static string FormatStock(CampaignState state)
        {
            return $"Naquadah : {state.naquadah} — Trinium : {state.trinium}";
        }
    }
}
