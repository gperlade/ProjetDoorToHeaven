using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Skills;

namespace DoorToHeaven.Campaign
{
    /// <summary>Peut-on lancer ce projet ?</summary>
    public enum ResearchCheck
    {
        Ok = 0,
        Unknown = 1,
        Completed = 2,
        InProgress = 3,
        NoRoom = 4,
        MissingPrerequisite = 5,
        RankTooLow = 6,
        MissingSample = 7,
        NotEnoughBudget = 8,
        NotEnoughMaterials = 9,
        /// <summary>Un type d'ennemi à étudier n'a pas encore été vaincu (étape 47).</summary>
        EnemyNotDefeated = 10,
        /// <summary>Projet de l'histoire pas encore révélé (étape 48), ou percée pas encore proposée (étape 107) : il n'est pas affiché.</summary>
        Hidden = 11
    }

    /// <summary>
    /// Recherche et entraînement (étape 46), logique pure et testable. Comme dans XCOM : un seul projet à la fois au laboratoire
    /// (et un seul programme au centre d'entraînement), payé au lancement en dollars et en matériaux récupérés en mission.
    /// Chaque salle active travaille ; les Scientifiques disponibles de la base accélèrent le laboratoire.
    /// Changer de projet garde le travail déjà fait, et un projet déjà payé ne se paie pas deux fois.
    /// </summary>
    public static class CampaignResearch
    {
        /// <summary>Travail d'une salle active en une heure (100 : on peut compter des bonus de quelques %).</summary>
        public const int PointsPerHour = 100;

        /// <summary>Équipe la plus grande possible (la zone de départ d'une carte a 9 cases).</summary>
        public const int MaxSquadSize = 9;

        private static readonly List<BaseRoomRecord> SharedDisabledBuffer = new List<BaseRoomRecord>();

        public static RoomType GetRoomType(ResearchBranch branch)
        {
            return branch == ResearchBranch.Training ? RoomType.TrainingCenter : RoomType.Laboratory;
        }

        /// <summary>Travail total demandé par un projet.</summary>
        public static int GetRequiredPoints(ResearchData project)
        {
            return project.Days * BaseConstruction.HoursPerDay * PointsPerHour;
        }

        // ------------------------------------------------------------------
        // État
        // ------------------------------------------------------------------

        public static ResearchProgress FindProgress(CampaignState state, string id)
        {
            if (state?.research == null || string.IsNullOrEmpty(id))
            {
                return null;
            }
            foreach (ResearchProgress progress in state.research)
            {
                if (progress != null && progress.id == id)
                {
                    return progress;
                }
            }
            return null;
        }

        public static bool IsCompleted(CampaignState state, ResearchData project)
        {
            return project != null && FindProgress(state, project.Id) is ResearchProgress progress && progress.completed;
        }

        /// <summary>Vrai si le projet a déjà été payé (en cours, ou mis de côté pour un autre).</summary>
        public static bool IsPaid(CampaignState state, ResearchData project)
        {
            return project != null && FindProgress(state, project.Id) != null;
        }

        /// <summary>Projet en cours dans cette branche (null : aucun).</summary>
        public static ResearchData GetActive(CampaignState state, ResearchBranch branch, TechnologyRules rules)
        {
            if (state == null || rules == null)
            {
                return null;
            }
            ResearchData project = rules.Find(branch == ResearchBranch.Training ? state.activeTraining : state.activeResearch);
            return project != null && !IsCompleted(state, project) ? project : null;
        }

        private static void SetActive(CampaignState state, ResearchBranch branch, string id)
        {
            if (branch == ResearchBranch.Training)
            {
                state.activeTraining = id;
            }
            else
            {
                state.activeResearch = id;
            }
        }

        /// <summary>Scientifiques disponibles à la base (ni blessés, ni morts), au plus MaxResearchers.</summary>
        public static int CountResearchers(CampaignState state, TechnologyRules rules)
        {
            return rules == null ? 0 : CountHelpers(state, rules.MaxResearchers, rules.ResearcherClassId);
        }

        /// <summary>Soldats de ces classes en état de partir (ni blessés, ni en expédition), au plus max : ils aident une salle (étape 75).</summary>
        public static int CountHelpers(CampaignState state, int max, params string[] classIds)
        {
            if (state?.soldiers == null || classIds == null)
            {
                return 0;
            }
            int count = 0;
            foreach (SoldierRecord soldier in state.soldiers)
            {
                if (soldier.IsAvailable && !string.IsNullOrEmpty(soldier.classId) && Array.IndexOf(classIds, soldier.classId) >= 0)
                {
                    count++;
                }
            }
            return Math.Min(count, max);
        }

        /// <summary>Aide des soldats de la base à cette salle, en % de vitesse : Scientifiques au laboratoire, Jaffas à l'entraînement (étape 75).</summary>
        public static int GetHelpPercent(CampaignState state, ResearchBranch branch, TechnologyRules rules)
        {
            int helpers = branch == ResearchBranch.Laboratory ? CountResearchers(state, rules)
                : rules != null ? CountHelpers(state, rules.MaxResearchers, rules.TrainerClassId) : 0;
            return helpers * (rules != null ? rules.ResearcherBonusPercent : 0);
        }

        /// <summary>Salles actives de cette branche (une salle désactivée faute d'énergie ne travaille plus).</summary>
        public static int CountActiveRooms(CampaignState state, RoomType type, TechnologyRules rules)
        {
            if (state?.facility?.rooms == null || rules?.FindRoom == null)
            {
                return 0;
            }
            BaseRules.GetDisabledRooms(state.facility.rooms, rules.FindRoom, SharedDisabledBuffer);
            return BaseRules.CountActiveRooms(state.facility.rooms, type, SharedDisabledBuffer);
        }

        /// <summary>Points de travail en plus par heure des salles actives de ce type : spécialistes (étape 108) et salles voisines (étape 141).</summary>
        internal static int GetStaffRate(CampaignState state, RoomType type, TechnologyRules rules)
        {
            return rules == null ? 0 : CampaignStaff.GetExtraPercent(state, type, rules.Staff, rules.FindRoom) * PointsPerHour / 100;
        }

        /// <summary>Points de travail par heure (0 : aucune salle active, le projet attend).</summary>
        public static int GetRate(CampaignState state, ResearchBranch branch, TechnologyRules rules)
        {
            int rooms = CountActiveRooms(state, GetRoomType(branch), rules);
            if (rooms <= 0)
            {
                return 0;
            }
            int directive = branch == ResearchBranch.Laboratory ? CampaignDirectives.GetValue(state, DirectiveType.Research) : 0; // étape 98
            return rooms * PointsPerHour * (100 + GetHelpPercent(state, branch, rules) + directive) / 100 + GetStaffRate(state, GetRoomType(branch), rules);
        }

        /// <summary>Heures restantes au rythme actuel (−1 : arrêté, aucune salle active).</summary>
        public static int GetRemainingHours(CampaignState state, ResearchData project, TechnologyRules rules)
        {
            int rate = GetRate(state, project.Branch, rules);
            if (rate <= 0)
            {
                return -1;
            }
            ResearchProgress progress = FindProgress(state, project.Id);
            int done = progress != null ? progress.points : CampaignInsights.IsInspired(state, project) ? GetRequiredPoints(project) / 2 : 0;
            int left = Math.Max(0, GetRequiredPoints(project) - done);
            int gift = project.Branch == ResearchBranch.Laboratory ? Math.Min(left, Math.Max(0, state.studyPoints)) : 0; // étape 125
            return Math.Max(left > 0 ? 1 : 0, (left - gift + rate - 1) / rate);
        }

        /// <summary>Heures gagnées sur ce projet du laboratoire par les dalles déjà déchiffrées (étape 125) ; 0 sans avance.</summary>
        public static int GetAdvanceHours(CampaignState state, ResearchData project, TechnologyRules rules)
        {
            int rate = project.Branch == ResearchBranch.Laboratory && state.studyPoints > 0 ? GetRate(state, project.Branch, rules) : 0;
            int done = FindProgress(state, project.Id)?.points ?? 0;
            return rate <= 0 || IsCompleted(state, project) ? 0 : Math.Min(state.studyPoints, Math.Max(0, GetRequiredPoints(project) - done)) / rate;
        }

        /// <summary>Étape 125 : ce que les dalles des Anciens ont appris au laboratoire, à hauteur de ce qui manque au projet en cours.</summary>
        private static int TakeStudyPoints(CampaignState state, int missing)
        {
            int taken = Math.Min(Math.Max(0, missing), Math.Max(0, state.studyPoints));
            state.studyPoints -= taken;
            return taken;
        }

        // ------------------------------------------------------------------
        // Lancement
        // ------------------------------------------------------------------

        /// <summary>Vrai si toutes les recherches demandées sont terminées.</summary>
        public static bool HasPrerequisites(CampaignState state, ResearchData project)
        {
            foreach (ResearchData required in project.Prerequisites)
            {
                if (required != null && !IsCompleted(state, required))
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>Vrai si un soldat vivant a atteint ce grade.</summary>
        public static bool HasRank(CampaignState state, int rank)
        {
            if (rank <= 0)
            {
                return true;
            }
            foreach (SoldierRecord soldier in state.soldiers)
            {
                if (soldier.IsInService && soldier.rank >= rank)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Vrai si un ennemi de ce type a déjà été vaincu, zone sécurisée (vrai aussi si aucun type n'est demandé).</summary>
        public static bool HasDefeated(CampaignState state, DoorToHeaven.Units.EnemyTypeData enemy)
        {
            return enemy == null || DefeatedEnemy.Count(state.defeatedEnemies, enemy.Key) > 0;
        }

        public static ResearchCheck Check(CampaignState state, ResearchData project, TechnologyRules rules)
        {
            if (state == null || project == null || rules == null || rules.Find(project.Id) == null)
            {
                return ResearchCheck.Unknown;
            }
            if (IsCompleted(state, project))
            {
                return ResearchCheck.Completed;
            }
            if (state.storyChapter < project.RequiredChapters || CampaignInsights.IsHidden(state, project))
            {
                return ResearchCheck.Hidden;
            }
            if (GetActive(state, project.Branch, rules) == project)
            {
                return ResearchCheck.InProgress;
            }
            if (!HasPrerequisites(state, project))
            {
                return ResearchCheck.MissingPrerequisite;
            }
            if (CountActiveRooms(state, GetRoomType(project.Branch), rules) <= 0)
            {
                return ResearchCheck.NoRoom;
            }
            if (IsPaid(state, project))
            {
                return ResearchCheck.Ok; // repris là où il en était, sans payer à nouveau
            }
            if (!HasRank(state, project.RequiredRank))
            {
                return ResearchCheck.RankTooLow;
            }
            if (!HasDefeated(state, project.RequiredEnemy))
            {
                return ResearchCheck.EnemyNotDefeated;
            }
            if (project.Sample != null && CampaignArmory.GetStock(state, ArmoryCatalog.GetId(project.Sample)) <= 0)
            {
                return ResearchCheck.MissingSample;
            }
            if (state.budget < project.Cost)
            {
                return ResearchCheck.NotEnoughBudget;
            }
            return CampaignMaterials.CanPay(state, project.Naquadah, project.Trinium) ? ResearchCheck.Ok : ResearchCheck.NotEnoughMaterials;
        }

        /// <summary>Lance (ou reprend) un projet : prix et matériaux payés la première fois ; le projet en cours est mis de côté.</summary>
        public static ResearchCheck TryStart(CampaignState state, ResearchData project, TechnologyRules rules)
        {
            ResearchCheck check = Check(state, project, rules);
            if (check != ResearchCheck.Ok)
            {
                return check;
            }
            if (!IsPaid(state, project))
            {
                state.budget -= project.Cost;
                CampaignMaterials.Pay(state, project.Naquadah, project.Trinium);
                if (project.Sample != null)
                {
                    CampaignArmory.AddStock(state, ArmoryCatalog.GetId(project.Sample), -1); // arme démontée pour l'étude
                }
                state.research ??= new List<ResearchProgress>();
                state.research.Add(new ResearchProgress { id = project.Id, points = CampaignInsights.UseOnStart(state, project) }); // étape 107
            }
            SetActive(state, project.Branch, project.Id);
            return ResearchCheck.Ok;
        }

        // ------------------------------------------------------------------
        // Avancement
        // ------------------------------------------------------------------

        /// <summary>Fait avancer le projet en cours de chaque branche ; ceux qui se terminent sont ajoutés à finished (facultatif).</summary>
        public static void Progress(CampaignState state, int hours, TechnologyRules rules, TechnologyResults finished = null)
        {
            if (state == null || rules == null || hours <= 0)
            {
                return;
            }
            ProgressBranch(state, hours, ResearchBranch.Laboratory, rules, finished);
            ProgressBranch(state, hours, ResearchBranch.Training, rules, finished);
        }

        private static void ProgressBranch(CampaignState state, int hours, ResearchBranch branch, TechnologyRules rules, TechnologyResults finished)
        {
            ResearchData project = GetActive(state, branch, rules);
            ResearchProgress progress = project != null ? FindProgress(state, project.Id) : null;
            if (progress == null)
            {
                return;
            }
            int work = GetRate(state, branch, rules) * hours;
            progress.points += work;
            if (branch == ResearchBranch.Laboratory && work > 0)
            {
                progress.points += TakeStudyPoints(state, GetRequiredPoints(project) - progress.points);
            }
            if (progress.points < GetRequiredPoints(project))
            {
                return;
            }
            progress.points = GetRequiredPoints(project);
            progress.completed = true;
            progress.completedDay = state.day;
            SetActive(state, branch, string.Empty);
            RefreshBonuses(state, rules);
            finished?.Researched.Add(project);
            CampaignInsights.OnCompleted(state, project, rules); // étape 107
        }

        /// <summary>Termine toutes les recherches et tous les entraînements, sauf les percées (simulation et fenêtre d'essais).</summary>
        public static void CompleteAll(CampaignState state, IReadOnlyList<ResearchData> projects, TechnologyRules rules)
        {
            state.research ??= new List<ResearchProgress>();
            foreach (ResearchData project in projects)
            {
                if (project != null && !project.IsBreakthrough && !IsCompleted(state, project))
                {
                    ResearchProgress progress = FindProgress(state, project.Id);
                    if (progress == null)
                    {
                        progress = new ResearchProgress { id = project.Id };
                        state.research.Add(progress);
                    }
                    progress.points = GetRequiredPoints(project);
                    progress.completed = true;
                    progress.completedDay = state.day;
                }
            }
            state.activeResearch = state.activeTraining = string.Empty;
            RefreshBonuses(state, rules);
        }

        // ------------------------------------------------------------------
        // Effets
        // ------------------------------------------------------------------

        /// <summary>Recalcule les bonus de campagne d'après les projets terminés et les alliances (fin d'un projet, chargement d'une partie).</summary>
        public static void RefreshBonuses(CampaignState state, TechnologyRules rules)
        {
            if (state == null || rules == null)
            {
                return;
            }
            var bonuses = new CampaignBonuses();
            foreach (ResearchData project in rules.Projects)
            {
                if (!IsCompleted(state, project))
                {
                    continue;
                }
                foreach (ResearchEffect effect in project.Effects)
                {
                    AddEffect(bonuses, effect);
                }
            }
            CampaignAlliances.AddBonuses(state, rules.Alliances, bonuses); // étape 83
            state.bonuses = bonuses;
            RefreshGenerators(state, rules);
        }

        /// <summary>Ajoute un effet permanent aux bonus de la campagne (les effets donnés aux soldats en mission n'y sont pas).</summary>
        internal static void AddEffect(CampaignBonuses bonuses, ResearchEffect effect)
        {
            switch (effect.type)
            {
                case ResearchEffectType.SquadSize: bonuses.squadSize += effect.value; break;
                case ResearchEffectType.HealingSpeed: bonuses.healingSpeed += effect.value; break;
                case ResearchEffectType.DiscoverySpeed: bonuses.discoverySpeed += effect.value; break;
                case ResearchEffectType.Experience: bonuses.experience += effect.value; break;
                case ResearchEffectType.RecruitRank: bonuses.recruitRank += effect.value; break;
                case ResearchEffectType.RecoveredMaterials: bonuses.recoveredMaterials += effect.value; break;
                case ResearchEffectType.GeneratorEnergy: bonuses.generatorEnergy += effect.value; break;
                case ResearchEffectType.AncientGene: bonuses.ancientGene += effect.value; break;
            }
        }

        /// <summary>Énergie en plus de chaque générateur : recherche (aussi pour ceux qui viennent d'être construits), spécialiste (étape 108) et générateur voisin (étape 141). Le premier porte en plus l'E2PZ (étape 147).</summary>
        public static void RefreshGenerators(CampaignState state, TechnologyRules rules)
        {
            if (state?.facility?.rooms == null)
            {
                return;
            }
            int extra = state.bonuses != null ? state.bonuses.generatorEnergy : 0;
            int outpost = CampaignOutpost.GetEnergy(state, rules?.Staff);
            foreach (BaseRoomRecord room in state.facility.rooms)
            {
                if (room != null && room.type == RoomType.Generator)
                {
                    room.extraEnergy = extra + (room.specialist && rules?.Staff != null ? rules.Staff.GeneratorEnergy : 0)
                        + (rules?.Staff != null && RoomNeighbors.HasPartner(state.facility.rooms, room) ? rules.Staff.NeighborEnergy : 0) + outpost;
                    outpost = 0; // un seul E2PZ
                }
            }
        }

        /// <summary>Taille de l'équipe : celle des réglages, plus les programmes d'entraînement terminés.</summary>
        public static int GetSquadSize(CampaignState state, int baseSize)
        {
            return Math.Clamp(baseSize + (state?.bonuses != null ? state.bonuses.squadSize : 0), 1, MaxSquadSize);
        }

        /// <summary>Ajoute à result les effets donnés à tous les soldats en mission par les projets terminés.</summary>
        public static void CollectSquadModifiers(CampaignState state, TechnologyRules rules, List<SkillModifier> result)
        {
            if (state == null || rules == null || result == null)
            {
                return;
            }
            foreach (ResearchData project in rules.Projects)
            {
                if (IsCompleted(state, project))
                {
                    result.AddRange(project.SquadModifiers);
                }
            }
        }

        /// <summary>
        /// Recrue qui arrive : déjà au grade donné par l'instruction des recrues, ou au sien s'il est plus haut (volontaires expérimentés,
        /// étape 57). Elle reçoit l'expérience de ce grade ; il reste à choisir ses compétences.
        /// </summary>
        public static void TrainRecruit(CampaignState state, SoldierRecord soldier, ProgressionRules progression)
        {
            int rank = Math.Max(state?.bonuses != null ? state.bonuses.recruitRank : 0, soldier != null ? soldier.rank : 0);
            if (soldier == null || progression == null || rank <= 0 || progression.Thresholds.Count == 0)
            {
                return;
            }
            int target = Math.Min(rank, progression.Thresholds.Count);
            CampaignProgression.GrantExperience(soldier, progression.Thresholds[target - 1] - soldier.xp, progression);
        }
    }
}
