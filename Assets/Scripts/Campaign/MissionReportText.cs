using System.Collections.Generic;
using System.Text;
using DoorToHeaven.Combat;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Texte de la fenêtre RAPPORT DE MISSION (étape 33, validé le 2026-12-23) : logique pure, testable.
    /// Résultat et nombre de tours, puis une ligne par soldat envoyé (indemne, blessé avec la durée des soins,
    /// tombé à terre, mort au combat ; ennemis éliminés ; expérience gagnée et promotion, étape 34),
    /// puis l'évolution de la confiance du gouvernement.
    /// </summary>
    public static class MissionReportText
    {
        /// <summary>« RAPPORT DE MISSION — G3X-219 — SG-1 » (sans désignation ni équipe : « RAPPORT DE MISSION »).</summary>
        public static string FormatTitle(MissionReport report)
        {
            string team = report != null && report.teamNumber > 0 ? " — " + CampaignTeams.GetName(report.teamNumber) : string.Empty; // étape 126
            return (report != null && !string.IsNullOrEmpty(report.destination)
                ? $"RAPPORT DE MISSION — {report.destination}"
                : "RAPPORT DE MISSION") + team;
        }

        /// <summary>« aucun ennemi éliminé », « 1 ennemi éliminé », « 3 ennemis éliminés ».</summary>
        public static string FormatKills(int kills)
        {
            if (kills <= 0)
            {
                return "aucun ennemi éliminé";
            }
            return kills == 1 ? "1 ennemi éliminé" : $"{kills} ennemis éliminés";
        }

        /// <summary>« Confiance du gouvernement : 60 % → 65 % (+5) ».</summary>
        public static string FormatConfidence(MissionReport report)
        {
            int change = report.confidenceAfter - report.confidenceBefore;
            string sign = change > 0 ? "+" : string.Empty;
            string delta = change == 0 ? "inchangée" : $"{sign}{change}";
            return $"Confiance du gouvernement : {report.confidenceBefore} % → {report.confidenceAfter} % ({delta})";
        }

        /// <summary>
        /// Ligne d'un soldat : « Nom — blessé : 3 PV à soigner (6 j) — 2 ennemis éliminés ».
        /// La durée des soins est celle qui reste au moment de l'affichage (dans un lit ou non).
        /// </summary>
        public static string FormatSoldier(CampaignState state, MissionReport report, int soldierId, MedicalRules rules, int beds,
            ProgressionRules progression = null)
        {
            SoldierRecord soldier = state?.FindSoldier(soldierId);
            SoldierMissionResult result = report.FindResult(soldierId);
            var builder = new StringBuilder();
            builder.Append(soldier != null ? CampaignProgression.FormatRankedName(soldier, progression) : "?").Append(" — ");

            bool captured = report.capturedSoldierIds.Contains(soldierId);
            bool dead = !captured && (report.deadSoldierIds.Contains(soldierId) || (soldier != null && !soldier.IsAlive));
            if (dead)
            {
                builder.Append("mort au combat");
            }
            else if (captured)
            {
                builder.Append("laissé à terre, emmené par l'ennemi"); // étape 63
            }
            else
            {
                if (result != null && result.downed)
                {
                    builder.Append("tombé à terre, ");
                }
                if (result != null && result.missingHealth > 0)
                {
                    builder.Append($"blessé : {result.missingHealth} PV à soigner");
                    if (soldier != null && soldier.status == SoldierStatus.Wounded)
                    {
                        bool hasBed = CampaignMedical.HasBed(state, soldier, beds);
                        builder.Append($" ({CampaignMedical.FormatDuration(CampaignMedical.GetRemainingHours(soldier, hasBed, rules, CampaignMedical.GetBedSpeed(state, rules)))}");
                        builder.Append(hasBed ? ")" : ", sans lit)");
                    }
                }
                else
                {
                    builder.Append("indemne");
                }
            }
            if (result != null)
            {
                builder.Append(" — ").Append(FormatKills(result.kills));
                if (!dead && !captured && result.xpGained > 0)
                {
                    builder.Append($" — +{result.xpGained} XP");
                }
                if (!dead && progression != null && soldier != null && result.rankAfter > result.rankBefore)
                {
                    builder.Append($" — PROMU : {CampaignProgression.GetRankTitle(soldier, result.rankAfter, progression).name}");
                }
                if (!dead && !string.IsNullOrEmpty(result.nickname))
                {
                    builder.Append($" — surnom gagné : « {result.nickname} »");
                }
            }
            return builder.ToString();
        }

        /// <summary>« Armes récupérées : 2 × Lance Jaffa, 1 × Zat'nik'tel (armurerie) », ou vide (étape 38).</summary>
        public static string FormatRecovered(MissionReport report)
        {
            if (report?.recoveredItems == null || report.recoveredItems.Count == 0)
            {
                return string.Empty;
            }
            var parts = new List<string>();
            foreach (RecoveredItem item in report.recoveredItems)
            {
                if (item != null && item.count > 0)
                {
                    parts.Add($"{item.count} × {item.displayName}");
                }
            }
            return parts.Count == 0 ? string.Empty : "Armes récupérées : " + string.Join(", ", parts) + " (armurerie)";
        }

        /// <summary>Texte complet de la fenêtre (vide si le rapport est absent).</summary>
        public static string FormatBody(CampaignState state, MissionReport report, MedicalRules rules, ProgressionRules progression = null,
            BondRules bondRules = null)
        {
            if (report == null || !report.IsValid)
            {
                return string.Empty;
            }
            rules ??= MedicalRules.Default;
            int beds = CampaignMedical.GetBeds(state, rules);

            var builder = new StringBuilder();
            builder.Append(MissionEndText.GetTitle(report.victory, report.endReason));
            if (report.turns > 0)
            {
                builder.Append($" en {report.turns} tour{(report.turns > 1 ? "s" : string.Empty)}");
            }
            string sentence = MissionEndText.GetSentence(report.missionType, report.endReason);
            builder.Append(sentence.Length > 0 ? $" — {sentence}.\n\n" : ".\n\n");

            foreach (int id in report.sentSoldierIds)
            {
                builder.Append("• ").Append(FormatSoldier(state, report, id, rules, beds, progression)).Append('\n');
            }
            string fatigue = CampaignFatigue.FormatReport(state, report.sentSoldierIds, rules.Fatigue); // étape 86
            if (fatigue.Length > 0)
            {
                builder.Append(fatigue).Append('\n');
            }
            if (!string.IsNullOrEmpty(report.traumaNews)) // étape 96
            {
                builder.Append(report.traumaNews).Append('\n');
            }
            if (!string.IsNullOrEmpty(report.medalNews)) // étape 144
            {
                builder.Append(report.medalNews).Append('\n');
            }
            string sarcophagus = CampaignSarcophagus.FormatReport(report); // étape 115
            if (sarcophagus.Length > 0)
            {
                builder.Append(sarcophagus).Append('\n');
            }
            string feats = CampaignTactics.FormatReport(report); // étape 114
            if (feats.Length > 0)
            {
                builder.Append(feats).Append('\n');
            }
            if (!string.IsNullOrEmpty(report.vehicleNews)) // étape 106
            {
                builder.Append(report.vehicleNews).Append('\n');
            }
            builder.Append('\n').Append(FormatConfidence(report));
            string story = StoryText.FormatReport(report); // étape 48
            if (story.Length > 0)
            {
                builder.Append('\n').Append(story);
            }
            string distress = CampaignDistress.FormatReport(report); // étape 49
            if (distress.Length > 0)
            {
                builder.Append('\n').Append(distress);
            }
            if (!string.IsNullOrEmpty(report.treatyNews))
            {
                builder.Append('\n').Append(report.treatyNews); // étape 150
            }
            if (!string.IsNullOrEmpty(report.goalNews))
            {
                builder.Append('\n').Append(report.goalNews); // étape 157
            }
            string ship = CampaignShips.FormatReport(report); // étape 84
            if (ship.Length > 0)
            {
                builder.Append('\n').Append(ship);
            }
            string wreck = CampaignAirspace.FormatReport(report); // étape 138
            if (wreck.Length > 0)
            {
                builder.Append('\n').Append(wreck);
            }
            string trust = CampaignTrust.FormatReport(report); // étape 145
            if (trust.Length > 0)
            {
                builder.Append('\n').Append(trust);
            }
            string outpost = CampaignOutpost.FormatReport(report); // étape 147
            if (outpost.Length > 0)
            {
                builder.Append('\n').Append(outpost);
            }
            string support = CampaignAirspace.FormatSupport(report); // étape 140
            if (support.Length > 0)
            {
                builder.Append('\n').Append(support);
            }
            string replicators = CampaignReplicators.FormatReport(report); // étape 85
            if (replicators.Length > 0)
            {
                builder.Append('\n').Append(replicators);
            }
            string ashrak = CampaignAshrak.FormatReport(report); // étape 89
            if (ashrak.Length > 0)
            {
                builder.Append('\n').Append(ashrak);
            }
            string captive = CampaignCaptivity.FormatReport(state, report); // étape 63
            if (captive.Length > 0)
            {
                builder.Append('\n').Append(captive);
            }
            if (report.capturedSoldierIds.Count > 0)
            {
                builder.Append("\nNos informateurs cherchent la trace ").Append(report.capturedSoldierIds.Count > 1 ? "des prisonniers." : "du prisonnier.");
            }
            string respite = CampaignRespite.FormatReport(report); // étape 88
            if (respite.Length > 0)
            {
                builder.Append('\n').Append(respite);
            }
            string operation = CampaignOperations.FormatReport(report); // étape 67
            if (operation.Length > 0)
            {
                builder.Append('\n').Append(operation);
            }
            if (!string.IsNullOrEmpty(report.prisonerNews))
            {
                builder.Append('\n').Append(report.prisonerNews); // étape 80
            }
            if (!string.IsNullOrEmpty(report.allianceNews))
            {
                builder.Append('\n').Append(report.allianceNews); // étape 83
            }
            if (!string.IsNullOrEmpty(report.trailNews))
            {
                builder.Append('\n').Append(report.trailNews); // étape 74
            }
            if (!string.IsNullOrEmpty(report.ancientNews))
            {
                builder.Append("\n<color=#7FD8E8>").Append(report.ancientNews).Append("</color>"); // étape 91
            }
            string bonds = CampaignBonds.FormatNews(state, report.bondNews, bondRules); // étape 64
            if (bonds.Length > 0)
            {
                builder.Append('\n').Append(bonds);
            }
            string baseAttack = CampaignBaseAttack.FormatReport(report) + CampaignAlphaSite.FormatReport(report); // étapes 56 et 123
            if (baseAttack.Length > 0)
            {
                builder.Append('\n').Append(baseAttack);
            }
            string reward = MissionRewards.Format(report); // étape 40d
            if (reward.Length > 0)
            {
                builder.Append('\n').Append(reward);
            }
            string condition = MissionRewards.FormatCondition(report); // étape 93
            if (condition.Length > 0)
            {
                builder.Append('\n').Append(condition);
            }
            string materials = CampaignMaterials.Format(report.naquadah, report.trinium);
            if (materials.Length > 0)
            {
                builder.Append("\nMatériaux récupérés : ").Append(materials).Append(report.gliderWreck ? " (dont l'épave du planeur)" : string.Empty);
            }
            string caches = Objectives.CacheRules.FormatReport(report); // étape 71
            if (caches.Length > 0)
            {
                builder.Append('\n').Append(caches);
            }
            string loot = Objectives.LootRules.FormatContent(report.lootNaquadah, report.lootTrinium, report.lootTactics, report.lootMoney); // étape 167
            if (loot.Length > 0)
            {
                builder.Append("\nButin ramassé : ").Append(loot);
            }
            string inhabitants = CampaignInhabitants.FormatReport(report); // étape 149
            if (inhabitants.Length > 0)
            {
                builder.Append('\n').Append(inhabitants);
            }
            string recovered = FormatRecovered(report);
            if (recovered.Length > 0)
            {
                builder.Append('\n').Append(recovered);
            }
            if (report.discoveredAddresses != null && report.discoveredAddresses.Count > 0)
            {
                // Étape 35 : adresses trouvées par les super-ordinateurs pendant la mission.
                builder.Append(report.discoveredAddresses.Count > 1 ? "\nNouvelles adresses : " : "\nNouvelle adresse : ")
                    .Append(string.Join(", ", report.discoveredAddresses)).Append(" (fenêtre de la porte)");
            }
            if (report.finishedProjects != null && report.finishedProjects.Count > 0)
            {
                // Étape 46 : recherches et programmes terminés pendant la mission.
                builder.Append("\nTerminé à la base : ").Append(string.Join(", ", report.finishedProjects));
            }
            return builder.ToString();
        }
    }
}
