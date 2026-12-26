using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.Units;

namespace DoorToHeaven.Campaign
{
    /// <summary>Un candidat au recrutement (nom et classe imposés), tel qu'il est sauvegardé.</summary>
    [Serializable]
    public sealed class RecruitCandidate
    {
        public string name;
        public string classId;
        public string nationality;
        public string formerGod;
        /// <summary>Qualités et défauts (étape 113).</summary>
        public SoldierTalent talent;
    }

    /// <summary>Une recrue engagée mais pas encore arrivée à la base, telle qu'elle est sauvegardée.</summary>
    [Serializable]
    public sealed class IncomingRecruit
    {
        public string name;
        public string classId;
        public string nationality;
        public string formerGod;
        public int totalHours;
        public int hoursRemaining;
        /// <summary>Grade déjà gagné à l'arrivée (volontaires expérimentés du commandement, étape 57).</summary>
        public int rank;
        public SoldierTalent talent;
    }

    /// <summary>Résultat de la vérification d'un recrutement : OK, ou la raison du refus.</summary>
    public enum RecruitCheck
    {
        Ok = 0,
        NoCandidate = 1,
        NoFreeBed = 2,
        NotEnoughBudget = 3
    }

    /// <summary>Règles du recrutement (CampaignSettings.RecruitmentRules) : prix, délai, candidats et classes recrutables.</summary>
    public sealed class RecruitmentRules
    {
        public long Cost { get; }
        public int ArrivalHours { get; }
        public int CandidateCount { get; }
        /// <summary>Classes que peuvent avoir les candidats (identifiants de sauvegarde, ex. « Class_Soldat »).</summary>
        public IReadOnlyList<string> ClassIds { get; }
        /// <summary>Origine d'une classe (forme du nom et nationalité) ; Terre si elle est inconnue.</summary>
        public Func<string, SoldierOrigin> OriginOf { get; }

        public RecruitmentRules(long cost, int arrivalHours, int candidateCount, IReadOnlyList<string> classIds,
            Func<string, SoldierOrigin> originOf = null)
        {
            OriginOf = originOf ?? (classId => SoldierOrigin.Earth);
            Cost = Math.Max(0, cost);
            ArrivalHours = Math.Max(0, arrivalHours);
            CandidateCount = Math.Max(0, candidateCount);
            ClassIds = classIds ?? Array.Empty<string>();
        }
    }

    /// <summary>
    /// Règles du personnel (étape 30, validé le 2026-12-22), sans Unity (testées automatiquement) :
    /// liste de candidats renouvelée chaque mois, recrutement payant avec délai d'arrivée, lits des casernes,
    /// soldats renommés ou renvoyés, mémorial des soldats morts.
    /// </summary>
    public static class CampaignRecruitment
    {
        /// <summary>Longueur maximale d'un nom de soldat.</summary>
        public const int MaxNameLength = 20;

        private static readonly Random SharedRandom = new Random();

        /// <summary>
        /// Prépare les listes d'une partie (anciennes sauvegardes) et renouvelle les candidats si le mois a changé
        /// depuis leur tirage. Retourne vrai si une nouvelle liste a été tirée. random : pour les tests (null = hasard).
        /// </summary>
        public static bool EnsureCandidates(CampaignState state, RecruitmentRules rules, Random random = null)
        {
            if (state == null)
            {
                return false;
            }
            state.candidates ??= new List<RecruitCandidate>();
            state.incomingRecruits ??= new List<IncomingRecruit>();
            if (rules == null)
            {
                return false;
            }
            EnsureNationalities(state, rules, random ?? SharedRandom);
            int month = CampaignFunding.GetMonthIndex(state.CurrentDate);
            bool renewed = state.candidatesMonthIndex != month;
            if (renewed)
            {
                GenerateCandidates(state, rules, random ?? SharedRandom);
                state.candidatesMonthIndex = month;
            }
            CampaignTalents.Ensure(state); // étape 113
            return renewed;
        }

        /// <summary>
        /// Sauvegarde d'avant les nationalités : chaque soldat (mort compris) et chaque recrue en route qui n'en a pas
        /// reçoit une nationalité au hasard, ou pour un Jaffa le dieu qu'il servait. Les noms ne changent pas.
        /// </summary>
        public static void EnsureNationalities(CampaignState state, RecruitmentRules rules, Random random)
        {
            foreach (SoldierRecord soldier in state.soldiers)
            {
                EnsureOrigin(rules, soldier.classId, ref soldier.nationality, ref soldier.formerGod, random);
            }
            foreach (IncomingRecruit recruit in state.incomingRecruits)
            {
                EnsureOrigin(rules, recruit.classId, ref recruit.nationality, ref recruit.formerGod, random);
            }
        }

        /// <summary>Terrien sans nationalité : un pays au hasard. Jaffa sans dieu : un dieu au hasard, et pas de nationalité.</summary>
        private static void EnsureOrigin(RecruitmentRules rules, string classId, ref string nationality, ref string formerGod, Random random)
        {
            if (rules.OriginOf(classId) == SoldierOrigin.Jaffa)
            {
                nationality = string.Empty;
                if (string.IsNullOrEmpty(formerGod))
                {
                    formerGod = SoldierNames.RandomGod(random);
                }
            }
            else if (string.IsNullOrEmpty(nationality))
            {
                nationality = SoldierNames.RandomCountry(random);
            }
        }

        /// <summary>Tire une nouvelle liste de candidats (remplace l'ancienne) : classe au hasard, nom jamais déjà porté.</summary>
        public static void GenerateCandidates(CampaignState state, RecruitmentRules rules, Random random)
        {
            state.candidates ??= new List<RecruitCandidate>();
            state.candidates.Clear();
            if (rules.ClassIds.Count == 0)
            {
                return;
            }
            HashSet<string> taken = CollectNames(state);
            for (int i = 0; i < rules.CandidateCount; i++)
            {
                state.candidates.Add(DrawCandidate(rules, taken, random));
            }
        }

        /// <summary>Noms déjà portés : soldats (morts compris) et recrues en route.</summary>
        private static HashSet<string> CollectNames(CampaignState state)
        {
            var taken = new HashSet<string>();
            foreach (SoldierRecord soldier in state.soldiers)
            {
                taken.Add(soldier.name);
            }
            if (state.incomingRecruits != null)
            {
                foreach (IncomingRecruit recruit in state.incomingRecruits)
                {
                    taken.Add(recruit.name);
                }
            }
            return taken;
        }

        /// <summary>Un candidat au hasard, dont le nom est ajouté à taken.</summary>
        private static RecruitCandidate DrawCandidate(RecruitmentRules rules, HashSet<string> taken, Random random, string wantedClassId = null)
        {
            string classId = string.IsNullOrEmpty(wantedClassId) ? rules.ClassIds[random.Next(rules.ClassIds.Count)] : wantedClassId;
            SoldierIdentity identity = SoldierNames.Generate(random, taken, rules.OriginOf(classId));
            taken.Add(identity.Name);
            return new RecruitCandidate
            {
                name = identity.Name,
                classId = classId,
                nationality = identity.Nationality,
                formerGod = identity.FormerGod
            };
        }

        /// <summary>Volontaires envoyés par le commandement (étape 50) : gratuits, avec le délai d'arrivée habituel. Retourne leur nombre.</summary>
        internal static int SendVolunteers(CampaignState state, int count, RecruitmentRules rules, Random random, int rank = 0)
        {
            if (state == null || rules == null || rules.ClassIds.Count == 0)
            {
                return 0;
            }
            HashSet<string> taken = CollectNames(state);
            for (int i = 0; i < count; i++)
            {
                AddRecruit(state, DrawCandidate(rules, taken, random), rules.ArrivalHours, rank);
            }
            return Math.Max(0, count);
        }

        /// <summary>Candidat au hasard dont le nom n'est pas déjà pris (combattant du comptoir, étape 58).</summary>
        /// <param name="classId">Classe imposée ; vide : au hasard (étape 65).</param>
        internal static RecruitCandidate DrawCandidate(CampaignState state, RecruitmentRules rules, Random random, string classId = null)
        {
            return DrawCandidate(rules, CollectNames(state), random, classId);
        }

        /// <summary>Ce candidat, déjà payé, part pour la base avec son grade (étape 58).</summary>
        internal static void Hire(CampaignState state, RecruitCandidate candidate, RecruitmentRules rules, int rank)
        {
            AddRecruit(state, candidate, rules.ArrivalHours, rank);
        }

        /// <summary>Ce volontaire est déjà sur place : il devient soldat tout de suite (garnison du Site Alpha, étape 123).</summary>
        internal static void JoinNow(CampaignState state, RecruitCandidate candidate, int rank) => AddRecruit(state, candidate, 0, rank);

        /// <summary>Lits occupés : soldats vivants et recrues en route (leur lit est réservé).</summary>
        public static int GetOccupiedBeds(CampaignState state)
        {
            return state.LivingSoldierCount + (state.incomingRecruits != null ? state.incomingRecruits.Count : 0);
        }

        /// <summary>Prix d'une recrue, réduit par la directive du mois (étape 98).</summary>
        public static long GetCost(CampaignState state, RecruitmentRules rules)
        {
            return rules.Cost * (100 - Math.Min(100, CampaignDirectives.GetValue(state, DirectiveType.Recruitment))) / 100;
        }

        /// <summary>Peut-on recruter le candidat n° index ? beds : lits des casernes actives.</summary>
        public static RecruitCheck CheckRecruit(CampaignState state, int index, RecruitmentRules rules, int beds)
        {
            if (state?.candidates == null || rules == null || index < 0 || index >= state.candidates.Count)
            {
                return RecruitCheck.NoCandidate;
            }
            if (GetOccupiedBeds(state) >= beds)
            {
                return RecruitCheck.NoFreeBed;
            }
            if (state.budget < GetCost(state, rules))
            {
                return RecruitCheck.NotEnoughBudget;
            }
            return RecruitCheck.Ok;
        }

        /// <summary>
        /// Recrute le candidat n° index : le prix est retiré du budget, le candidat quitte la liste et part pour la base.
        /// Avec un délai nul, il devient soldat tout de suite.
        /// </summary>
        public static RecruitCheck TryRecruit(CampaignState state, int index, RecruitmentRules rules, int beds)
        {
            RecruitCheck check = CheckRecruit(state, index, rules, beds);
            if (check != RecruitCheck.Ok)
            {
                return check;
            }
            RecruitCandidate candidate = state.candidates[index];
            state.candidates.RemoveAt(index);
            state.budget -= GetCost(state, rules);
            AddRecruit(state, candidate, rules.ArrivalHours);
            return RecruitCheck.Ok;
        }

        /// <summary>Le candidat part pour la base ; avec un délai nul, il devient soldat tout de suite.</summary>
        private static void AddRecruit(CampaignState state, RecruitCandidate candidate, int arrivalHours, int rank = 0)
        {
            if (arrivalHours <= 0)
            {
                SoldierRecord soldier = CampaignRules.AddSoldier(state, candidate.name, candidate.classId, candidate.nationality, candidate.formerGod);
                soldier.rank = rank;
                soldier.talent = candidate.talent;
                return;
            }
            state.incomingRecruits ??= new List<IncomingRecruit>();
            state.incomingRecruits.Add(new IncomingRecruit
            {
                name = candidate.name,
                classId = candidate.classId,
                nationality = candidate.nationality,
                formerGod = candidate.formerGod,
                totalHours = arrivalHours,
                hoursRemaining = arrivalHours,
                rank = rank,
                talent = candidate.talent
            });
        }

        /// <summary>Fait avancer les recrues en route ; celles qui arrivent deviennent des soldats (ajoutés à arrived, peut être null).</summary>
        public static void Progress(CampaignState state, int hours, List<SoldierRecord> arrived)
        {
            if (state?.incomingRecruits == null || hours <= 0)
            {
                return;
            }
            for (int i = 0; i < state.incomingRecruits.Count; i++)
            {
                IncomingRecruit recruit = state.incomingRecruits[i];
                recruit.hoursRemaining -= hours;
                if (recruit.hoursRemaining > 0)
                {
                    continue;
                }
                SoldierRecord soldier = CampaignRules.AddSoldier(state, recruit.name, recruit.classId, recruit.nationality, recruit.formerGod);
                soldier.rank = recruit.rank; // son expérience suit dans CampaignResearch.TrainRecruit
                soldier.talent = recruit.talent;
                arrived?.Add(soldier);
                state.incomingRecruits.RemoveAt(i);
                i--;
            }
        }

        /// <summary>
        /// Renomme un soldat vivant. Un texte entre guillemets devient son surnom (étape 61) ; sans guillemets, il n'en a plus.
        /// Refusé pour un nom vide ou un soldat mort ou inconnu.
        /// </summary>
        public static bool TryRename(CampaignState state, int soldierId, string newName)
        {
            SoldierRecord soldier = state?.FindSoldier(soldierId);
            SoldierNicknames.Split(newName, out string clean, out string nickname);
            if (soldier == null || !soldier.IsAlive || clean.Length == 0)
            {
                return false;
            }
            if (nickname != soldier.nickname)
            {
                soldier.nickname = nickname;
                soldier.nicknameGiven = true; // choix du joueur : le jeu n'en donnera pas d'autre
            }
            soldier.name = clean;
            return true;
        }

        /// <summary>
        /// Renvoie un soldat vivant : il quitte la base définitivement (retiré de la liste : son lit est libéré,
        /// sa solde n'est plus payée, son équipement retourne à l'armurerie). Les morts restent au mémorial.
        /// Personne ne peut partir pendant une attaque de la base (étape 56), ni pendant une expédition (étape 59).
        /// </summary>
        public static bool Dismiss(CampaignState state, int soldierId)
        {
            SoldierRecord soldier = state?.FindSoldier(soldierId);
            if (soldier == null || !soldier.IsInService || soldier.status == SoldierStatus.Away || CampaignBaseAttack.IsUnderAttack(state))
            {
                return false;
            }
            CampaignArmory.ReturnEquipment(state, soldier);
            CampaignArmory.ClearSlot(state, CampaignArmory.FindSlot(state, soldierId));
            state.soldiers.Remove(soldier);
            return true;
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        public static string FormatCheck(RecruitCheck check)
        {
            switch (check)
            {
                case RecruitCheck.Ok: return string.Empty;
                case RecruitCheck.NoCandidate: return "Candidat introuvable.";
                case RecruitCheck.NoFreeBed: return "Plus de lit libre : construisez une caserne.";
                case RecruitCheck.NotEnoughBudget: return "Budget insuffisant.";
                default: return check.ToString();
            }
        }

        /// <summary>« 2 missions », « 0 mission ».</summary>
        public static string FormatMissions(int missions)
        {
            return $"{missions} mission{(missions > 1 ? "s" : string.Empty)}";
        }

        /// <summary>
        /// Nom suivi de l'origine : « Lucas Moreau (France) », ou pour un Jaffa « Kor'val (ancien serviteur de Sobek) »
        /// (sans parenthèses si elle est inconnue).
        /// </summary>
        public static string FormatName(string name, string nationality, string formerGod = null)
        {
            if (!string.IsNullOrEmpty(formerGod))
            {
                return $"{name} (ancien serviteur de {formerGod})";
            }
            return string.IsNullOrEmpty(nationality) ? name : $"{name} ({nationality})";
        }

        /// <summary>Ligne d'un soldat de la base : « Lucas Moreau (France) — Soldat — 2 missions ».</summary>
        /// <param name="woundText">Texte d'un blessé (« blessé — 4 j 6 h », étape 33) ; « blessé » si vide.</param>
        /// <param name="rankAbbreviation">Abréviation du grade placée devant le nom (« Sgt », étape 34) ; rien si vide.</param>
        public static string FormatSoldier(SoldierRecord soldier, Func<string, string> className, string woundText = null,
            string rankAbbreviation = null)
        {
            string line = $"{CampaignProgression.WithRank(rankAbbreviation, FormatName(soldier.FullName, soldier.nationality, soldier.formerGod))} — {GetClassName(soldier.classId, className)} — {FormatMissions(soldier.missions)}";
            if (soldier.status == SoldierStatus.Away)
            {
                return line + " — en expédition"; // étape 59
            }
            if (soldier.status == SoldierStatus.Captured)
            {
                return line + " — aux mains de l'ennemi"; // étape 63
            }
            if (soldier.status != SoldierStatus.Wounded)
            {
                return line;
            }
            return line + " — " + (string.IsNullOrEmpty(woundText) ? "blessé" : woundText);
        }

        /// <summary>Ligne d'une recrue en route : « Lucas Moreau (France) — Soldat — arrive dans 2 j 5 h ».</summary>
        public static string FormatIncoming(IncomingRecruit recruit, Func<string, string> className)
        {
            return $"{FormatName(recruit.name, recruit.nationality, recruit.formerGod)} — {GetClassName(recruit.classId, className)} — arrive dans "
                + BaseManagement.BaseConstruction.FormatDuration(Math.Max(1, recruit.hoursRemaining));
        }

        /// <summary>Ligne du mémorial : « Lena Weber (Allemagne) — Scientifique — 3 missions — mort au combat le 2 janvier 2027 ».</summary>
        public static string FormatMemorial(CampaignState state, SoldierRecord soldier, Func<string, string> className,
            string rankAbbreviation = null)
        {
            string line = FormatSoldier(soldier, className, null, rankAbbreviation) + (soldier.lostInCaptivity ? " — disparu aux mains de l'ennemi" : " — mort au combat");
            if (soldier.deathDay > 0)
            {
                DateTime start = new DateTime(state.startYear, state.startMonth, state.startDay);
                line += " le " + CampaignRules.FormatDate(start.AddDays(soldier.deathDay - 1));
            }
            MissionLogEntry last = CampaignHistory.FindLastMission(state, soldier.id);
            return soldier.lostInCaptivity || last == null || string.IsNullOrEmpty(last.destination) ? line : line + " sur " + last.destination;
        }

        /// <summary>Ligne d'un candidat : « Lucas Moreau (France) — Soldat ».</summary>
        public static string FormatCandidate(RecruitCandidate candidate, Func<string, string> className)
        {
            string talent = CampaignTalents.Format(candidate.talent); // étape 113
            return $"{FormatName(candidate.name, candidate.nationality, candidate.formerGod)} — {GetClassName(candidate.classId, className)}"
                + (talent.Length > 0 ? " — " + talent : string.Empty);
        }

        /// <summary>Lits : « Lits : 7 / 8 (dont 1 recrue en route) ».</summary>
        public static string FormatBeds(CampaignState state, int beds)
        {
            int incoming = state.incomingRecruits != null ? state.incomingRecruits.Count : 0;
            string line = $"Lits : {GetOccupiedBeds(state)} / {beds}";
            if (incoming > 0)
            {
                line += $" (dont {incoming} recrue{(incoming > 1 ? "s" : string.Empty)} en route)";
            }
            return line;
        }

        /// <summary>En-tête de l'onglet RECRUTEMENT : prix, délai, prochain renouvellement des candidats.</summary>
        public static string FormatRecruitmentInfo(CampaignState state, RecruitmentRules rules)
        {
            var builder = new StringBuilder();
            builder.Append($"Prix d'une recrue : {CampaignRules.FormatBudget(GetCost(state, rules))}");
            builder.Append(rules.ArrivalHours > 0
                ? $" — arrivée à la base en {BaseManagement.BaseConstruction.FormatDuration(rules.ArrivalHours)}"
                : " — arrivée immédiate");
            int next = CampaignFunding.GetMonthIndex(state.CurrentDate) + 1;
            builder.Append("\nNouveaux candidats le ").Append(CampaignRules.FormatDate(new DateTime(next / 12, next % 12 + 1, 1)));
            return builder.ToString();
        }

        private static string GetClassName(string classId, Func<string, string> className)
        {
            return className != null ? className(classId) : classId;
        }
    }
}
