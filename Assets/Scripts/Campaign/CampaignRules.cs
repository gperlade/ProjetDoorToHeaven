using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Règles de la campagne, sans Unity (testées automatiquement) : nouvelle campagne, choix de l'équipe,
    /// bilan d'une mission, et textes affichés (date, budget).
    /// </summary>
    public static class CampaignRules
    {
        private static readonly string[] MonthNames =
        {
            "janvier", "février", "mars", "avril", "mai", "juin",
            "juillet", "août", "septembre", "octobre", "novembre", "décembre"
        };

        /// <summary>Nouvelle campagne : budget, date et soldats de départ des réglages.</summary>
        public static CampaignState CreateNew(long budget, int year, int month, int dayOfMonth, IReadOnlyList<(string name, string classId)> soldiers)
        {
            var state = new CampaignState
            {
                startYear = year,
                startMonth = month,
                startDay = dayOfMonth,
                budget = Math.Max(0, budget)
            };
            if (soldiers != null)
            {
                foreach ((string name, string classId) in soldiers)
                {
                    AddSoldier(state, name, classId);
                }
            }
            EnsureBaseLayout(state);
            return state;
        }

        /// <summary>
        /// Nouvelle campagne à partir du fichier de réglages. Les soldats de départ ont la classe des réglages,
        /// mais un nom et une nationalité tirés au hasard, comme des recrues (validé le 2026-12-22).
        /// </summary>
        public static CampaignState CreateNew(CampaignSettings settings, Random random = null, CampaignDifficulty difficulty = CampaignDifficulty.Veteran,
            CampaignOption options = CampaignOption.None)
        {
            CampaignState state = CreateNew(DifficultyLevel.Scale(settings.StartingBudget, settings.GetDifficulty(difficulty).startingBudgetPercent), settings.StartYear, settings.StartMonth, settings.StartDay, null);
            state.difficulty = difficulty;
            state.options = options; // étape 113
            random ??= new Random();
            var taken = new HashSet<string>();
            foreach (CampaignSettings.StartingSoldier soldier in settings.StartingSoldiers)
            {
                SoldierOrigin origin = soldier.soldierClass != null ? soldier.soldierClass.Origin : SoldierOrigin.Earth;
                SoldierIdentity identity = SoldierNames.Generate(random, taken, origin);
                taken.Add(identity.Name);
                AddSoldier(state, identity.Name, CampaignSettings.GetClassId(soldier.soldierClass), identity.Nationality, identity.FormerGod);
            }
            CampaignFunding.EnsureFunding(state, settings.FundingRules);
            CampaignRecruitment.EnsureCandidates(state, settings.RecruitmentRules);
            CampaignArmory.EnsureArmory(state, settings.ArmoryRules);
            CampaignArmory.EnsureSquad(state, settings.MissionSquadSize);
            CampaignDiscovery.EnsureDiscovery(state); // la base de départ a déjà son super-ordinateur
            CampaignStory.EnsureStory(state, settings.StoryRules); // premier chapitre (étape 48)
            return state;
        }

        /// <summary>
        /// Base de départ (3 étages, 6 salles) pour une nouvelle partie. Une sauvegarde de la livraison 27 (salles rangées
        /// directement dans la campagne) est reprise dans facility ; une sauvegarde plus ancienne reçoit la base de départ.
        /// Une base qui a déjà des salles n'est pas modifiée.
        /// </summary>
        public static void EnsureBaseLayout(CampaignState state)
        {
            if (state == null)
            {
                return;
            }
            state.facility ??= new BaseFacility();
            BaseFacility facility = state.facility;
            facility.EnsureLists();
            state.hour = Math.Clamp(state.hour, 0, BaseConstruction.HoursPerDay - 1);

            if (facility.floorCount < 1)
            {
                facility.floorCount = state.floorCount > 0 ? state.floorCount : BaseLayout.StartingFloorCount;
            }
            if (facility.rooms.Count == 0)
            {
                bool hasOldRooms = state.rooms != null && state.rooms.Count > 0;
                facility.rooms.AddRange(hasOldRooms ? state.rooms : BaseLayout.CreateStartingRooms());
            }
            // L'ancien format n'est plus utilisé : il est vidé pour ne pas être repris deux fois.
            state.rooms = new List<BaseRoomRecord>();
            state.floorCount = 0;
        }

        /// <summary>
        /// Fait passer le temps (heures) : la date avance, les chantiers progressent, les démolitions terminées sont remboursées.
        /// Les chantiers terminés sont ajoutés à completed (peut être null).
        /// Avec les règles du budget (funding), les bilans des mois écoulés sont faits (CampaignFunding.ProcessMonths).
        /// Les recrues en route avancent ; celles qui arrivent sont ajoutées à arrived (peut être null).
        /// Avec les règles de découverte (étape 35), les super-ordinateurs calculent ; les adresses trouvées vont dans discovered.
        /// Avec les règles de recherche (étape 46), le laboratoire et l'entraînement avancent ; ce qui se termine va dans finished.
        /// Avec les règles de l'histoire (étape 48), les chapitres de recherche se terminent et l'invasion se prépare.
        /// </summary>
        public static void AdvanceHours(CampaignState state, int hours, List<BaseProject> completed, FundingRules funding = null,
            List<SoldierRecord> arrived = null, MedicalRules medical = null, List<SoldierRecord> healed = null,
            DiscoveryRules discovery = null, List<DiscoveredAddress> discovered = null, TechnologyRules technology = null,
            TechnologyResults finished = null, StoryRules story = null)
        {
            if (state == null || hours <= 0)
            {
                return;
            }
            EnsureBaseLayout(state);
            // Les démolitions terminées rapportent leur remboursement.
            state.budget += BaseConstruction.Progress(state.facility, hours, completed);
            int firstArrival = state.soldiers.Count;
            CampaignRecruitment.Progress(state, hours, arrived);
            for (int i = firstArrival; i < state.soldiers.Count; i++)
            {
                CampaignResearch.TrainRecruit(state, state.soldiers[i], technology?.Progression); // instruction des recrues
            }
            CampaignMedical.Progress(state, hours, medical, healed);
            CampaignFatigue.Progress(state, hours, medical?.Fatigue); // étape 86
            int totalHours = state.hour + hours;
            state.day += totalHours / BaseConstruction.HoursPerDay;
            state.hour = totalHours % BaseConstruction.HoursPerDay;
            // Après la date : une adresse trouvée est datée du jour où le calcul se termine.
            CampaignDiscovery.Progress(state, hours, discovery, discovered);
            CampaignInsights.Progress(state, hours); // étape 107, avant la recherche : une idée neuve garde tout son temps
            CampaignResearch.Progress(state, hours, technology, finished);
            CampaignWorkshop.Progress(state, hours, technology, finished); // étape 47
            CampaignResearch.RefreshGenerators(state, technology);
            CampaignStory.Progress(state, hours, story); // étape 48, après la recherche
            CampaignDistress.Progress(state, hours, story, discovery); // étape 49
            CampaignCaptivity.Progress(state, hours, story, discovery); // étape 63
            CampaignOperations.Progress(state, hours, story, discovery); // étape 67
            CampaignInterrogation.Progress(state, hours, story, technology); // étape 80
            CampaignShips.Progress(state, hours, story, discovery); // étape 84
            CampaignAirspace.Progress(state, hours, story); // étape 138
            CampaignOutpost.Progress(state, hours, story, discovery); // étape 147, juste après l'espace aérien : les drones n'attendent pas
            CampaignTrust.Progress(state, hours, story, discovery, technology); // étape 145
            CampaignReplicators.Progress(state, hours, story, discovery); // étape 85
            CampaignAshrak.Progress(state, hours, story); // étape 89
            CampaignAncients.Progress(state, story); // étape 91, après la recherche et l'arrivée des recrues
            CampaignAlliances.Progress(state, hours, story); // étape 83
            CampaignRespite.Progress(state, hours); // étape 88
            CampaignVehicles.Progress(state, hours); // étape 106
            CampaignSarcophagus.Progress(state, hours); // étape 115
            CampaignSupport.Progress(state, hours, story); // étape 50
            CampaignBaseAttack.Progress(state, hours, story); // étape 56
            CampaignAlphaSite.Progress(state, hours); // étape 123
            CampaignProbe.Progress(state, hours); // étape 51
            CampaignTrade.Progress(state, story); // étape 58
            CampaignExpedition.Progress(state, hours, story); // étape 59
            CampaignDecisions.Progress(state, hours, story); // étape 65
            int reports = CampaignFunding.ProcessMonths(state, funding);
            CampaignStaff.OnMonthlyReports(state, reports, story?.Staff); // étape 108
            CampaignDirectives.Progress(state, story); // étape 98, après le bilan : la directive du mois écoulé y a compté
            CampaignGoals.Progress(state, story); // étape 157, après le bilan : le nouvel objectif y est écrit
            CampaignTalents.Ensure(state); // étape 113 : recrues, prisonniers libérés, volontaires…
            SoldierDiaries.Update(state); // étape 166, en dernier
        }

        public static SoldierRecord AddSoldier(CampaignState state, string name, string classId, string nationality = "", string formerGod = "")
        {
            var soldier = new SoldierRecord
            {
                id = state.nextSoldierId++,
                name = name,
                classId = classId,
                nationality = nationality ?? string.Empty,
                formerGod = formerGod ?? string.Empty,
                status = SoldierStatus.Active
            };
            state.soldiers.Add(soldier);
            return soldier;
        }

        /// <summary>
        /// Équipe par défaut : les premiers soldats disponibles (ni morts, ni blessés) de la liste, au plus maxCount
        /// (le nombre de positions de départ de la carte).
        /// </summary>
        public static List<int> ChooseMissionSquad(CampaignState state, int maxCount)
        {
            var squad = new List<int>();
            foreach (SoldierRecord soldier in state.soldiers)
            {
                if (squad.Count >= maxCount)
                {
                    break;
                }
                if (soldier.IsAvailable)
                {
                    squad.Add(soldier.id);
                }
            }
            return squad;
        }

        /// <summary>
        /// Applique le bilan d'une mission : les morts le sont définitivement, les survivants gagnent une mission,
        /// les jours passent, le compteur de victoires ou de défaites avance.
        /// </summary>
        public static void ApplyMissionResult(CampaignState state, MissionReport report, int durationDays, FundingRules funding = null,
            MedicalRules medical = null, ProgressionRules progression = null, DiscoveryRules discovery = null, MissionRewardRules rewards = null,
            TechnologyRules technology = null, StoryRules story = null)
        {
            if (state == null || report == null)
            {
                return;
            }
            int missionDay = state.day;
            SoldierDiaries.Update(state); // étape 166 : l'état d'avant la mission
            CampaignTeams.ApplyMission(state, report); // étape 126, avant les pertes : l'équipe qui est partie
            CampaignCaptivity.ChooseCaptives(state, report, story?.Captivity); // étape 63 : qui est emmené, qui est mort

            foreach (int id in report.sentSoldierIds)
            {
                SoldierRecord soldier = state.FindSoldier(id);
                if (soldier == null || !soldier.IsAlive)
                {
                    continue;
                }
                if (report.capturedSoldierIds.Contains(id))
                {
                    soldier.missions++;
                    CampaignCaptivity.Capture(state, soldier, story?.Captivity);
                }
                else if (report.deadSoldierIds.Contains(id))
                {
                    soldier.status = SoldierStatus.Dead;
                    soldier.deathDay = state.day + 1;
                    CampaignArmory.ClearEquipment(soldier); // l'équipement d'un mort est perdu
                }
                else
                {
                    soldier.missions++;
                    if (report.grenadeUserIds != null && report.grenadeUserIds.Contains(id))
                    {
                        soldier.itemId = string.Empty; // grenade lancée : l'objet est consommé
                    }
                }
            }

            // Confiance du gouvernement (avant que le temps passe : la mission compte dans le mois où elle a commencé).
            int deaths = 0;
            foreach (int id in report.deadSoldierIds)
            {
                SoldierRecord soldier = state.FindSoldier(id);
                deaths += soldier != null && !soldier.IsAlive && report.sentSoldierIds.Contains(id) ? 1 : 0;
            }
            // Récompenses de victoire (étape 38) : les armes récupérées sur les ennemis éliminés vont à l'armurerie.
            if (report.victory && report.recoveredItems != null)
            {
                foreach (RecoveredItem item in report.recoveredItems)
                {
                    CampaignArmory.AddStock(state, item.itemId, item.count);
                }
            }
            else
            {
                report.recoveredItems?.Clear(); // défaite : rien n'est rapporté
            }

            CampaignMaterials.Collect(state, report); // étape 46 : naquadah et trinium des ennemis éliminés
            if (report.defeatedEnemies != null)
            {
                state.defeatedEnemies ??= new List<DefeatedEnemy>();
                foreach (DefeatedEnemy defeated in report.defeatedEnemies)
                {
                    DefeatedEnemy.Add(state.defeatedEnemies, defeated.typeKey, defeated.count);
                }
            }

            report.confidenceBefore = state.confidence;
            // Étape 40d : une escouade rentrée sans l'objectif perd moins de confiance qu'une escouade perdue.
            bool withdrawn = !report.victory && (report.endReason == MissionEndReason.Withdrawn || report.endReason == MissionEndReason.ObjectiveFailed);
            CampaignFunding.RecordMission(state, report.victory, deaths, funding, withdrawn);
            MissionRewards.Apply(state, report, rewards, discovery);
            CampaignInhabitants.Apply(state, report, discovery); // étape 149
            if (report.missionType == MissionType.BaseDefense || report.missionType == MissionType.Ambush || report.missionType == MissionType.Recapture)
            {
                durationDays = 0; // étape 56 : le combat a lieu à la base, personne n'est parti ; étape 122 : l'expédition rentrait déjà
            }
            else
            {
                MissionAssignment.RecordVisit(state, report.destination);
            }
            CampaignTreaties.ApplyMission(state, report, story, discovery); // étape 150, avant la fin de l'appel à l'aide
            CampaignDistress.ApplyMission(state, report, story); // étape 49 : le monde allié est sauvé ou perdu
            CampaignCaptivity.ApplyMission(state, report, story, medical); // étape 63 : le prisonnier est libre, mort ou emmené ailleurs
            CampaignOperations.ApplyMission(state, report, story); // étape 67 : l'opération n'aura pas lieu
            CampaignShips.ApplyMission(state, report, story); // étape 84 : les soutes du vaisseau
            CampaignAirspace.ApplyMission(state, report, story); // étape 138 : l'épave est vidée
            CampaignOutpost.ApplyMission(state, report, story, discovery); // étape 147, après les récompenses : les dalles, ou l'E2PZ
            CampaignTrust.ApplyMission(state, report, story); // étape 145, avant les alliances : une cellule de moins
            CampaignReplicators.ApplyMission(state, report, story); // étape 85, avant les alliances : le monde est nettoyé ou non
            CampaignAshrak.ApplyMission(state, report, story); // étape 89 : vaincu, ou toujours là
            CampaignAncients.ApplyMission(state, report, story); // étape 91 : les pouvoirs grandissent
            CampaignTactics.ApplyMission(state, report); // étape 114 : faits d'armes
            CampaignSarcophagus.ApplyMission(state, report, medical?.Sarcophagus); // étape 115, après les vaisseaux
            CampaignInterrogation.ApplyMission(state, report, story, technology); // étape 80 : les ennemis capturés vont en cellule
            CampaignBaseAttack.ApplyMission(state, report, story); // étape 56 : la base est sauvée ou perdue
            CampaignAlphaSite.ApplyMission(state, report, story); // étape 123 : la base est reprise, ou pas encore
            CampaignExpedition.ApplyMission(state, report, story); // étape 122 : ce que l'expédition a pu ramener
            CampaignRespite.ApplyMission(state, report, story); // étape 88 : un désastre rassure l'ennemi
            CampaignAlliances.ApplyMission(state, report, story); // étape 83 : ce que nos alliés en pensent
            CampaignStory.ApplyMission(state, report, story); // étape 48, avant que le temps passe : la flotte peut être retenue au dernier moment
            CampaignTrails.ApplyMission(state, report, story, discovery); // étape 74, en dernier : une mission ordinaire peut donner un indice
            CampaignGoals.ApplyMission(state, report, story); // étape 157, une fois tous les matériaux comptés
            report.confidenceAfter = state.confidence;
            SoldierDiaries.Update(state, report); // étape 166, avant que le temps passe : le jour de la mission

            // Les chantiers (et les soins des blessés restés à la base) continuent pendant la mission ;
            // un bilan mensuel peut tomber pendant ce temps.
            // Les super-ordinateurs calculent aussi : les adresses trouvées sont annoncées dans le rapport de mission.
            var discovered = new List<DiscoveredAddress>();
            var finished = new TechnologyResults();
            AdvanceHours(state, Math.Max(0, durationDays) * BaseConstruction.HoursPerDay, null, funding, null, medical, null, discovery, discovered,
                technology, finished, story);
            report.finishedProjects ??= new List<string>();
            foreach (ResearchData project in finished.Researched)
            {
                report.finishedProjects.Add(project.DisplayName);
            }
            foreach (WorkshopRecipe recipe in finished.Produced)
            {
                report.finishedProjects.Add(recipe.DoneText);
            }
            report.discoveredAddresses ??= new List<string>();
            foreach (DiscoveredAddress address in discovered)
            {
                report.discoveredAddresses.Add(address.designation);
            }

            CampaignVehicles.ApplyMission(state, report, story?.Vehicle); // étape 106
            CampaignTrauma.ApplyMission(state, report, medical); // étape 96, avant la fatigue de cette mission
            CampaignFatigue.ApplyMission(state, report, medical?.Fatigue); // étape 86 : le repos commence au retour

            // Blessures et ennemis éliminés (étape 33) : les soins commencent au retour.
            foreach (int id in report.sentSoldierIds)
            {
                SoldierRecord soldier = state.FindSoldier(id);
                SoldierMissionResult result = report.FindResult(id);
                if (soldier == null || result == null)
                {
                    continue;
                }
                soldier.kills += Math.Max(0, result.kills);
                (soldier.combat ??= new Combat.CombatRecord()).Add(result.combat); // étape 156
                if (soldier.IsInService)
                {
                    CampaignMedical.ApplyWound(soldier, CampaignOptionRules.UnscaleWound(state.options, result.missingHealth), medical, CampaignMedical.GetHealingSpeed(state));
                    CampaignProgression.AwardMission(soldier, result, report.victory, progression,
                        (state.bonuses != null ? state.bonuses.experience : 0) // étape 34
                        + CampaignDirectives.GetValue(state, DirectiveType.Experience)); // étape 98
                }
            }
            SoldierNicknames.GiveEarned(state, null, report.soldierResults); // étape 61
            CampaignMedals.ApplyMission(state, report, story?.Medals); // étape 144, une fois les missions et les ennemis comptés
            BondRules bonds = story?.Bonds; // étape 64
            report.bondNews = CampaignBonds.AddShared(state, report.sentSoldierIds,
                bonds != null ? bonds.MissionPoints + (report.victory ? bonds.VictoryPoints : 0) : 0, bonds);
            CampaignHistory.Record(state, report, missionDay);
            SoldierDiaries.Update(state, report); // étape 166 : blessures, grades et décorations du retour
            if (report.victory)
            {
                state.missionsWon++;
            }
            else
            {
                state.missionsLost++;
            }
            state.lastMission = report;
            state.missionReportPending = true;
        }

        /// <summary>Heure affichée : « 14 h 00 ».</summary>
        public static string FormatTime(DateTime date)
        {
            return $"{date.Hour} h 00";
        }

        /// <summary>Date affichée : « 1 janvier 2027 ».</summary>
        public static string FormatDate(DateTime date)
        {
            return $"{date.Day} {MonthNames[date.Month - 1]} {date.Year}";
        }

        /// <summary>Budget affiché : « 1 200 000 $ » (espaces entre les milliers).</summary>
        public static string FormatBudget(long amount)
        {
            bool negative = amount < 0;
            string digits = Math.Abs(amount).ToString(System.Globalization.CultureInfo.InvariantCulture);
            var builder = new StringBuilder(digits.Length + 6);
            if (negative)
            {
                builder.Append('-');
            }
            for (int i = 0; i < digits.Length; i++)
            {
                if (i > 0 && (digits.Length - i) % 3 == 0)
                {
                    builder.Append(' ');
                }
                builder.Append(digits[i]);
            }
            return builder.Append(" $").ToString();
        }

        /// <summary>Bilan de la dernière mission, en une phrase (« VICTOIRE en 6 tours. Morts au combat : Alpha. »).</summary>
        public static string FormatMissionReport(CampaignState state, MissionReport report)
        {
            if (report == null || !report.IsValid)
            {
                return "Aucune mission effectuée.";
            }

            var builder = new StringBuilder();
            if (!string.IsNullOrEmpty(report.destination))
            {
                builder.Append(report.destination).Append(" : ");
            }
            builder.Append(MissionEndText.GetTitle(report.victory, report.endReason));
            if (report.turns > 0)
            {
                builder.Append($" en {report.turns} tour{(report.turns > 1 ? "s" : string.Empty)}");
            }
            builder.Append('.');

            int captured = report.capturedSoldierIds.Count; // étape 63
            if (captured > 0)
            {
                builder.Append(captured > 1 ? $" {captured} soldats capturés." : " 1 soldat capturé.");
            }
            if (report.deadSoldierIds.Count == 0)
            {
                builder.Append(captured > 0 ? string.Empty : " Aucune perte.");
                return builder.ToString();
            }

            builder.Append(report.deadSoldierIds.Count > 1 ? " Morts au combat : " : " Mort au combat : ");
            for (int i = 0; i < report.deadSoldierIds.Count; i++)
            {
                SoldierRecord soldier = state != null ? state.FindSoldier(report.deadSoldierIds[i]) : null;
                builder.Append(i > 0 ? ", " : string.Empty).Append(soldier != null ? soldier.name : "?");
            }
            return builder.Append('.').ToString();
        }
    }
}
