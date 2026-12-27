using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Info-bulles de l'écran de la base (étape 152) : à quoi sert chaque bouton, d'où viennent le budget, l'énergie, les matériaux et la confiance.
    /// Appelé par BaseScreenView, une fois tous les boutons créés.
    /// </summary>
    public static class BaseHints
    {
        /// <summary>Titre et explication de chaque bouton, par le nom de son objet.</summary>
        internal static readonly IReadOnlyDictionary<string, (string title, string body)> Buttons = new Dictionary<string, (string, string)>
        {
            { "DialGateButton", ("COMPOSER LA PORTE", "Choisir une planète, l'équipe et son équipement, puis partir en mission.") },
            { "BuildButton", ("CONSTRUIRE", "Ajouter une salle, ou creuser un nouvel emplacement. Une salle placée à côté de celle qui lui est utile travaille plus vite.") },
            { "PersonnelButton", ("PERSONNEL", "Les soldats : fiches, promotions, soins, séquelles, recrues du mois et mémorial.") },
            { "TechnologyButton", ("RECHERCHE", "Les projets du laboratoire et du centre d'entraînement. Un projet à la fois pour chacun.") },
            { "WorkshopButton", ("ATELIER", "Fabriquer des armes, des armures et des engins, avec du naquadah et du trinium.") },
            { "TradeButton", ("COMPTOIR", "Échanger des matériaux et du matériel contre de l'argent, ou l'inverse.") },
            { "ExpeditionButton", ("EXPÉDITIONS", "Envoyer deux soldats quelques jours, sans combat à mener : matériaux, adresses, expérience. Ils peuvent tomber dans une embuscade.") },
            { "AllianceButton", ("ALLIANCES", "Les Tok'ra, les Jaffas libres et les Asgard, ce qu'ils nous apportent, et les mondes qui ont signé un traité.") },
            { "StoryJournalButton", ("JOURNAL", "L'histoire de la campagne, les fiches des ennemis déjà vaincus, et le bilan en chiffres.") },
            { "MenuButton", ("MENU", "Sauvegarder, charger, régler les options, relire les conseils ou revenir au menu principal.") }
        };

        private static readonly string[] SpeedTexts =
        {
            "Arrêter le temps.", "Une heure de jeu passe lentement : de quoi suivre un événement proche.", "Le temps passe vite.",
            "Le temps passe très vite. Il s'arrête tout seul dès qu'un événement vous attend."
        };

        public static void Attach(BaseScreenView screen, CampaignSettings settings, Text budget, Text stats)
        {
            foreach (Button button in screen.GetComponentsInChildren<Button>(true))
            {
                Button hovered = button;
                if (Buttons.TryGetValue(button.name, out (string title, string body) hint))
                {
                    HoverTip.Attach(button, () => ActionHints.Compose(hint.title, hint.body, string.Empty, hovered.interactable ? string.Empty : GetReason(hovered.name, settings)));
                }
                else if (button.name.StartsWith("SpeedButton_", StringComparison.Ordinal) && int.TryParse(button.name.Substring(12), out int speed) && speed >= 0 && speed < SpeedTexts.Length)
                {
                    HoverTip.Attach(button, () => ActionHints.Compose(BaseClock.SpeedLabels[speed], SpeedTexts[speed], string.Empty, string.Empty));
                }
            }
            HoverTip.Attach(budget, () => FormatBudget(CampaignSession.Current, settings));
            HoverTip.Attach(stats, () => FormatStats(CampaignSession.Current, settings));
        }

        private static string GetReason(string buttonName, CampaignSettings settings)
        {
            CampaignState state = CampaignSession.Current;
            return buttonName != "DialGateButton" || state == null ? string.Empty
                : !CampaignArmory.HasAvailableSoldier(state) ? "aucun soldat n'est disponible. Faites avancer le temps, ou recrutez."
                : "la salle de la porte n'a pas d'énergie.";
        }

        internal static string FormatBudget(CampaignState state, CampaignSettings settings)
        {
            return state == null ? string.Empty : "<b>BUDGET</b>\n" + CampaignFunding.FormatForecast(state, settings.FundingRules)
                + $"\n<size=14><color=#A8B4C0>{settings.FundingRules.NegativeReportsForDefeat} bilans de suite sous zéro mettent fin à la campagne.</color></size>";
        }

        internal static string FormatStats(CampaignState state, CampaignSettings settings)
        {
            if (state == null)
            {
                return string.Empty;
            }
            FundingRules funding = settings.FundingRules;
            TreatyRules treaties = funding.Treaties;
            string gifts = CampaignMaterials.Format(CampaignTreaties.GetTotal(state, TreatyGift.Naquadah, treaties), CampaignTreaties.GetTotal(state, TreatyGift.Trinium, treaties));
            return "<b>ÉNERGIE</b> : les générateurs en produisent, chaque salle en consomme. S'il en manque, des salles s'arrêtent.\n"
                + "<b>LITS</b> : un par soldat, dans les casernes. Pas de lit libre, pas de recrue.\n"
                + "<b>NAQUADAH, TRINIUM</b> : rapportés des missions, ils servent à la recherche et à l'atelier." + (gifts.Length > 0 ? $" Nos alliés envoient {gifts} par mois." : string.Empty) + "\n"
                + $"<b>CONFIANCE</b> : chaque point vaut {CampaignRules.FormatBudget(funding.BaseFunding / 100)} au prochain financement. Une victoire la fait monter, "
                + "une défaite ou un soldat perdu la fait baisser.";
        }
    }
}
