using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.BaseManagement;
using UnityEngine;
using Random = System.Random;

namespace DoorToHeaven.Campaign
{
    /// <summary>But d'une expédition (étape 59). L'ordre est sauvegardé : ne jamais renuméroter.</summary>
    public enum ExpeditionType
    {
        Naquadah = 0,
        Trinium = 1,
        /// <summary>Ruines : l'adresse d'un nouveau monde.</summary>
        Ruins = 2,
        /// <summary>Traité avec un peuple : confiance du gouvernement.</summary>
        Treaty = 3,
        /// <summary>Espionnage : l'invasion recule.</summary>
        Espionage = 4,
        /// <summary>Entraînement chez les rebelles jaffas : expérience.</summary>
        Training = 5,
        /// <summary>Escorte de marchands : argent.</summary>
        Convoy = 6,
        /// <summary>Un combattant rejoint la base.</summary>
        Volunteer = 7
    }

    /// <summary>Une sorte d'expédition, réglable dans CampaignSettings.</summary>
    [Serializable]
    public sealed class ExpeditionTemplate
    {
        public ExpeditionType type;
        public string title = string.Empty;
        [TextArea(2, 3)] public string description = string.Empty;
        [Tooltip("Durée en jours.")]
        [Min(1)] public int days = 5;
        [Tooltip("Quantité rapportée : matériaux, points de confiance, crans d'invasion, expérience ou dollars. Sans effet pour une adresse ou un combattant.")]
        [Min(0)] public int amount;
        [Tooltip("Risque d'embuscade, en pourcentage : il faut se battre pour rentrer, ou tout abandonner.")]
        [Range(0, 100)] public int risk = 15;
        [Tooltip("Nom du fichier de la classe adaptée (« Class_Scientifique ») : un soldat de cette classe divise le risque par deux.")]
        public string classId = string.Empty;
    }

    /// <summary>Une expédition proposée ou en cours, telle qu'elle est sauvegardée.</summary>
    [Serializable]
    public sealed class ExpeditionOffer
    {
        public ExpeditionType type;
        /// <summary>Monde visité (« G4K-731 »).</summary>
        public string world = string.Empty;
        /// <summary>Son environnement, si l'équipe doit s'y battre (étape 122 ; vide pour une partie plus ancienne).</summary>
        public string description = string.Empty;
    }

    /// <summary>Expéditions de la campagne (étape 59), sauvegardées dans la partie.</summary>
    [Serializable]
    public sealed class ExpeditionState
    {
        /// <summary>Vrai quand les expéditions sont possibles.</summary>
        public bool open;

        /// <summary>Mois des propositions (année × 12 + mois) : elles changent le 1er du mois suivant.</summary>
        public int month;

        public List<ExpeditionOffer> offers = new List<ExpeditionOffer>();

        /// <summary>Expédition en cours (hoursLeft à 0 : aucune), avec le risque calculé au départ.</summary>
        public ExpeditionOffer active = new ExpeditionOffer();
        public List<int> team = new List<int>();
        public int risk;
        public int hoursLeft;

        /// <summary>L'équipe est tombée dans une embuscade (étape 122) : le joueur doit choisir, ou le combat est en cours.</summary>
        public bool ambushed;
    }

    /// <summary>Réglages des expéditions, créés par CampaignSettings.StoryRules.</summary>
    public sealed class ExpeditionRules
    {
        /// <summary>Jour où les expéditions deviennent possibles.</summary>
        public int OpeningDay = 6;
        public int TeamSize = 2;
        /// <summary>Durée en moins quand le Prométhée dépose l'équipe, en % (étape 164).</summary>
        public int FlightPercent = 25;
        public int OfferCount = 3;
        /// <summary>Points de risque retirés par promotion des soldats de l'équipe.</summary>
        public int RiskPerRank = 2;
        /// <summary>Points de vie perdus dans une embuscade (tirés au hasard entre les deux).</summary>
        public int MinWound = 2;
        public int MaxWound = 4;
        /// <summary>Une embuscade peut être jouée (étape 122). Sinon, comme avant : un blessé, et la récompense quand même.</summary>
        public bool PlayableAmbush = true;
        public IReadOnlyList<ExpeditionTemplate> Templates = CampaignExpedition.CreateDefaultTemplates();
        public ProgressionRules Progression;
        public MedicalRules Medical;
        public DiscoveryRules Discovery;
        public RecruitmentRules Recruitment;
        /// <summary>Grade d'un combattant qui rejoint la base (null : débutant).</summary>
        public Func<CampaignState, int> VolunteerRank;

        public ExpeditionTemplate Find(ExpeditionType type)
        {
            foreach (ExpeditionTemplate template in Templates)
            {
                if (template != null && template.type == type)
                {
                    return template;
                }
            }
            return null;
        }
    }

    /// <summary>Résultat de la vérification d'un départ en expédition.</summary>
    public enum ExpeditionCheck
    {
        Ok,
        Closed,
        AlreadyAway,
        IncompleteTeam,
        SoldierUnavailable,
        BaseUnderAttack,
        GateDisabled
    }

    /// <summary>
    /// Expéditions (étape 59), logique pure et testable. Comme les opérations secrètes de XCOM 2 et les petites équipes d'exploration de la
    /// série : deux soldats passent la porte pour quelques jours. Ils rapportent toujours quelque chose et gagnent de l'expérience, mais ils
    /// ne peuvent pas partir en mission pendant ce temps, et une embuscade peut les attendre au retour (CampaignExpedition.Ambush).
    /// </summary>
    public static partial class CampaignExpedition
    {
        /// <summary>Hasard par défaut (les tests passent le leur).</summary>
        private static readonly Random SharedRandom = new Random();

        public static bool IsOpen(CampaignState state) => state?.expedition != null && state.expedition.open;

        /// <summary>Une équipe est dehors, en route ou prise dans une embuscade.</summary>
        public static bool IsActive(CampaignState state) => state?.expedition != null && (state.expedition.hoursLeft > 0 || state.expedition.ambushed);

        /// <summary>Les huit expéditions par défaut (réglables ensuite dans CampaignSettings).</summary>
        public static ExpeditionTemplate[] CreateDefaultTemplates()
        {
            return new[]
            {
                Template(ExpeditionType.Naquadah, "Filon de naquadah", 5, 8, 15, "Class_Scientifique",
                    "Un filon affleure près de la porte. Deux soldats peuvent remplir une caisse entre deux patrouilles."),
                Template(ExpeditionType.Trinium, "Mine de trinium", 5, 12, 15, "Class_Scientifique",
                    "Les Jaffas ont abandonné cette mine. Il reste du minerai dans les wagonnets."),
                Template(ExpeditionType.Ruins, "Ruines anciennes", 4, 0, 10, "Class_Archeologue",
                    "Un temple vide, couvert d'inscriptions. Certaines ressemblent à des adresses de porte."),
                Template(ExpeditionType.Treaty, "Rencontre avec un peuple", 6, 4, 10, "Class_Archeologue",
                    "Un peuple pacifique veut savoir qui nous sommes avant de parler d'alliance. Le gouvernement suit l'affaire de près."),
                Template(ExpeditionType.Espionage, "Infiltration d'un chantier naval", 8, 1, 35, "Class_Jaffa",
                    "On y assemble les vaisseaux de l'invasion. Sous une armure jaffa, une petite équipe peut détruire des pièces sans donner l'alerte."),
                Template(ExpeditionType.Training, "Camp des rebelles jaffas", 6, 40, 5, "Class_Jaffa",
                    "Les rebelles acceptent d'entraîner deux des nôtres, à la dure."),
                Template(ExpeditionType.Convoy, "Escorte d'un convoi", 5, 50000, 20, "Class_Soldat",
                    "Des marchands paient bien ceux qui protègent leurs chariots jusqu'à la porte."),
                Template(ExpeditionType.Volunteer, "Camp de réfugiés", 6, 0, 10, "Class_Soldat",
                    "Dans ce camp, des combattants qui ont tout perdu cherchent une cause à défendre.")
            };
        }

        private static ExpeditionTemplate Template(ExpeditionType type, string title, int days, int amount, int risk, string classId, string description)
        {
            return new ExpeditionTemplate { type = type, title = title, days = days, amount = amount, risk = risk, classId = classId, description = description };
        }

        // ------------------------------------------------------------------
        // Temps qui passe
        // ------------------------------------------------------------------

        /// <summary>Le temps passe : les expéditions s'ouvrent, l'équipe partie rentre, les propositions changent chaque mois.</summary>
        public static void Progress(CampaignState state, int hours, StoryRules story, Random random = null)
        {
            ExpeditionRules rules = story?.Expedition;
            if (state == null || hours <= 0 || state.IsCampaignOver)
            {
                return;
            }
            random ??= SharedRandom;
            if (IsAmbushed(state))
            {
                if (!state.missionInProgress && state.storyNews?.Exists(news => news.type == StoryNewsType.ExpeditionAmbush) != true)
                {
                    BeginAmbush(state); // jamais sans sa nouvelle : le joueur doit pouvoir choisir
                }
                return;
            }
            if (IsActive(state))
            {
                // Une équipe déjà partie rentre toujours, même si les expéditions sont désactivées depuis dans les réglages.
                state.expedition.hoursLeft = Math.Max(0, state.expedition.hoursLeft - hours);
                if (state.expedition.hoursLeft == 0)
                {
                    bool ambush = state.expedition.team.Count > 0 && state.expedition.risk > 0 && random.Next(100) < state.expedition.risk;
                    if (ambush && rules != null && rules.PlayableAmbush)
                    {
                        BeginAmbush(state);
                        return;
                    }
                    Return(state, rules ?? new ExpeditionRules(), story, random, ambush ? ReturnKind.Wounded : ReturnKind.Safe);
                }
            }
            if (rules == null || !state.storyInitialized || state.day < rules.OpeningDay)
            {
                return;
            }
            state.expedition ??= new ExpeditionState();
            int month = state.CurrentDate.Year * 12 + state.CurrentDate.Month;
            if (!state.expedition.open)
            {
                state.expedition.open = true;
                AddNews(state, StoryNewsType.Expeditions, string.Empty);
            }
            if (state.expedition.month != month)
            {
                state.expedition.month = month;
                state.expedition.offers.Clear();
            }
            FillOffers(state, rules, random);
        }

        /// <summary>Complète les propositions : jamais deux fois le même but, ni celui de l'équipe en route.</summary>
        internal static void FillOffers(CampaignState state, ExpeditionRules rules, Random random)
        {
            List<ExpeditionOffer> offers = state.expedition.offers;
            if (offers.Count >= rules.OfferCount || IsActive(state))
            {
                return; // les nouvelles propositions attendent le retour de l'équipe
            }
            var possible = new List<ExpeditionTemplate>();
            foreach (ExpeditionTemplate template in rules.Templates)
            {
                if (template != null && !offers.Exists(offer => offer.type == template.type) && IsPossible(state, template.type, rules))
                {
                    possible.Add(template);
                }
            }
            while (offers.Count < rules.OfferCount && possible.Count > 0)
            {
                int index = random.Next(possible.Count);
                DiscoveredAddress address = rules.Discovery != null ? CampaignDiscovery.CreateAddress(state, rules.Discovery, random) : null;
                offers.Add(new ExpeditionOffer
                {
                    type = possible[index].type,
                    world = address != null ? address.designation : string.Empty,
                    description = address != null ? address.description : string.Empty
                });
                possible.RemoveAt(index);
            }
        }

        private static bool IsPossible(CampaignState state, ExpeditionType type, ExpeditionRules rules)
        {
            switch (type)
            {
                case ExpeditionType.Espionage: return state.invasionPoints > 0; // rien à retarder au tout début
                case ExpeditionType.Ruins: return rules.Discovery != null;
                case ExpeditionType.Volunteer: return rules.Recruitment != null;
                default: return true;
            }
        }

        // ------------------------------------------------------------------
        // Départ
        // ------------------------------------------------------------------

        /// <summary>Risque d'embuscade de cette équipe, en % : divisé par deux par un soldat de la classe adaptée, réduit par les grades.</summary>
        public static int GetRisk(CampaignState state, ExpeditionTemplate template, IReadOnlyList<int> team, ExpeditionRules rules)
        {
            if (template == null)
            {
                return 0;
            }
            int risk = template.risk + CampaignOperations.GetEffects(state).expeditionRisk; // étape 67
            int ranks = 0;
            bool hasSpecialist = false;
            if (team != null)
            {
                foreach (int id in team)
                {
                    SoldierRecord soldier = state.FindSoldier(id);
                    if (soldier != null)
                    {
                        ranks += Math.Max(0, soldier.rank);
                        hasSpecialist |= !string.IsNullOrEmpty(template.classId) && soldier.classId == template.classId;
                    }
                }
            }
            if (hasSpecialist)
            {
                risk = (risk + 1) / 2;
            }
            return Math.Clamp(risk - ranks * rules.RiskPerRank, 0, 100);
        }

        /// <param name="gateActive">Vrai si la salle de la porte a de l'énergie.</param>
        public static ExpeditionCheck Check(CampaignState state, ExpeditionOffer offer, IReadOnlyList<int> team, ExpeditionRules rules, bool gateActive = true)
        {
            if (!IsOpen(state) || rules == null)
            {
                return ExpeditionCheck.Closed;
            }
            if (IsActive(state))
            {
                return ExpeditionCheck.AlreadyAway;
            }
            if (offer == null || !state.expedition.offers.Contains(offer))
            {
                return ExpeditionCheck.Closed;
            }
            if (CampaignBaseAttack.IsUnderAttack(state) || CampaignBaseAttack.IsExpected(state))
            {
                return ExpeditionCheck.BaseUnderAttack;
            }
            if (!gateActive)
            {
                return ExpeditionCheck.GateDisabled;
            }
            if (team == null || team.Count != rules.TeamSize)
            {
                return ExpeditionCheck.IncompleteTeam;
            }
            for (int i = 0; i < team.Count; i++)
            {
                SoldierRecord soldier = state.FindSoldier(team[i]);
                if (soldier == null || !soldier.IsAvailable)
                {
                    return ExpeditionCheck.SoldierUnavailable;
                }
                for (int j = 0; j < i; j++)
                {
                    if (team[j] == team[i])
                    {
                        return ExpeditionCheck.IncompleteTeam;
                    }
                }
            }
            return ExpeditionCheck.Ok;
        }

        /// <summary>L'équipe part : ses soldats ne sont plus disponibles jusqu'au retour.</summary>
        public static ExpeditionCheck TryLaunch(CampaignState state, ExpeditionOffer offer, IReadOnlyList<int> team, ExpeditionRules rules, bool gateActive = true)
        {
            ExpeditionCheck check = Check(state, offer, team, rules, gateActive);
            if (check != ExpeditionCheck.Ok)
            {
                return check;
            }
            ExpeditionTemplate template = rules.Find(offer.type);
            ExpeditionState expedition = state.expedition;
            expedition.risk = GetRisk(state, template, team, rules);
            expedition.active = offer;
            expedition.team = new List<int>(team);
            expedition.hoursLeft = CampaignPrometheus.GetExpeditionDays(state, Math.Max(1, template != null ? template.days : 1), rules.FlightPercent) * BaseConstruction.HoursPerDay;
            expedition.offers.Remove(offer);
            foreach (int id in team)
            {
                state.FindSoldier(id).status = SoldierStatus.Away;
            }
            return ExpeditionCheck.Ok;
        }

        // ------------------------------------------------------------------
        // Retour
        // ------------------------------------------------------------------

        /// <summary>Comment l'équipe rentre.</summary>
        private enum ReturnKind
        {
            Safe,
            /// <summary>Embuscade qu'on ne peut pas jouer (réglage) : un blessé.</summary>
            Wounded,
            /// <summary>Embuscade fuie (étape 122) : un blessé, et rien de ce qu'ils rapportaient.</summary>
            Fled
        }

        /// <summary>Les soldats partis sont de nouveau à la base.</summary>
        private static List<SoldierRecord> TakeBackTeam(CampaignState state)
        {
            var team = new List<SoldierRecord>();
            foreach (int id in state.expedition.team)
            {
                SoldierRecord soldier = state.FindSoldier(id);
                if (soldier != null && soldier.status == SoldierStatus.Away)
                {
                    soldier.status = SoldierStatus.Active;
                    team.Add(soldier);
                }
            }
            return team;
        }

        private static void Clear(ExpeditionState expedition)
        {
            expedition.active = new ExpeditionOffer();
            expedition.team = new List<int>();
            expedition.risk = 0;
            expedition.hoursLeft = 0;
            expedition.ambushed = false;
        }

        /// <summary>L'équipe rentre : récompense, expérience, embuscade éventuelle, puis le compte rendu à lire.</summary>
        private static void Return(CampaignState state, ExpeditionRules rules, StoryRules story, Random random, ReturnKind kind)
        {
            ExpeditionState expedition = state.expedition;
            ExpeditionTemplate template = rules.Find(expedition.active.type);
            List<SoldierRecord> team = TakeBackTeam(state);
            bool fled = kind == ReturnKind.Fled;

            var report = new StringBuilder();
            string names = JoinNames(team);
            report.Append($"{names} {(team.Count > 1 ? "sont rentrés" : "est de retour")} de {expedition.active.world}.");
            if (template != null)
            {
                report.Append(fled ? $"\n\n<b>{template.title}</b> : tout a été abandonné dans la fuite."
                    : $"\n\n<b>{template.title}</b> : {ApplyReward(state, template, rules, story, random)}");
            }

            // Expérience : celle d'une mission réussie, sans ennemi éliminé ; plus pour un entraînement.
            if (rules.Progression != null)
            {
                int xp = CampaignProgression.GetMissionXp(0, true, rules.Progression)
                    + (template != null && template.type == ExpeditionType.Training && !fled ? template.amount : 0);
                AppendExperience(state, team, xp, rules, random, report);
            }

            // Quelques jours à deux, loin de la base : ils se connaissent mieux (étape 64).
            List<BondNews> bonds = CampaignBonds.AddShared(state, expedition.team, story?.Bonds != null ? story.Bonds.ExpeditionPoints : 0, story?.Bonds);
            if (bonds.Count > 0)
            {
                report.Append("\n<color=#8CFF8C>").Append(CampaignBonds.FormatNews(state, bonds, story?.Bonds)).Append("</color>");
            }

            if (team.Count > 0 && kind != ReturnKind.Safe)
            {
                SoldierRecord wounded = team[random.Next(team.Count)];
                int lost = random.Next(rules.MinWound, Math.Max(rules.MinWound, rules.MaxWound) + 1);
                CampaignMedical.ApplyWound(wounded, lost, rules.Medical, CampaignMedical.GetHealingSpeed(state));
                report.Append($"\n\n<color=#FF7F6E>Embuscade sur le chemin du retour : {wounded.name}, blessure à soigner.</color>");
            }

            Clear(expedition);
            AddNews(state, StoryNewsType.ExpeditionBack, report.ToString());
        }

        /// <summary>Expérience de chacun, et les promotions qu'elle donne.</summary>
        private static void AppendExperience(CampaignState state, List<SoldierRecord> team, int xp, ExpeditionRules rules, Random random, StringBuilder report)
        {
            report.Append($"\nExpérience : +{xp} pour chacun");
            foreach (SoldierRecord soldier in team)
            {
                if (CampaignProgression.GrantExperience(soldier, xp, rules.Progression) > 0)
                {
                    SoldierNicknames.GiveEarned(state, random);
                    report.Append($"\n<color=#8CFF8C>Promotion : {CampaignProgression.FormatRankedName(soldier, rules.Progression)}</color>");
                }
            }
        }

        private static string ApplyReward(CampaignState state, ExpeditionTemplate template, ExpeditionRules rules, StoryRules story, Random random)
        {
            switch (template.type)
            {
                case ExpeditionType.Naquadah: state.naquadah += template.amount; break;
                case ExpeditionType.Trinium: state.trinium += template.amount; break;
                case ExpeditionType.Convoy: state.budget += template.amount; break;
                case ExpeditionType.Treaty: state.confidence = Math.Clamp(state.confidence + template.amount, 0, 100); break;
                case ExpeditionType.Espionage: CampaignStory.ReduceInvasion(state, story, template.amount); break;
                case ExpeditionType.Ruins:
                    if (rules.Discovery != null)
                    {
                        DiscoveredAddress address = CampaignDiscovery.CreateAddress(state, rules.Discovery, random);
                        state.discoveredAddresses.Add(address);
                        return $"adresse de {address.designation} trouvée.";
                    }
                    break;
                case ExpeditionType.Volunteer:
                    if (rules.Recruitment != null)
                    {
                        RecruitCandidate volunteer = CampaignRecruitment.DrawCandidate(state, rules.Recruitment, random);
                        CampaignRecruitment.Hire(state, volunteer, rules.Recruitment, rules.VolunteerRank != null ? Math.Max(0, rules.VolunteerRank(state)) : 0);
                        return $"{volunteer.name} rejoint la base.";
                    }
                    break;
            }
            return FormatReward(template) + ".";
        }

        private static void AddNews(CampaignState state, StoryNewsType type, string detail)
        {
            state.storyNews ??= new List<StoryNews>();
            state.storyNews.Add(new StoryNews { type = type, detail = detail });
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        private static string JoinNames(List<SoldierRecord> team)
        {
            var names = new StringBuilder();
            for (int i = 0; i < team.Count; i++)
            {
                names.Append(i == 0 ? string.Empty : i == team.Count - 1 ? " et " : ", ").Append(team[i].name);
            }
            return names.Length > 0 ? names.ToString() : "L'équipe";
        }

        /// <summary>« +8 naquadah », « une nouvelle adresse »…</summary>
        public static string FormatReward(ExpeditionTemplate template)
        {
            switch (template.type)
            {
                case ExpeditionType.Naquadah: return $"+{template.amount} naquadah";
                case ExpeditionType.Trinium: return $"+{template.amount} trinium";
                case ExpeditionType.Ruins: return "l'adresse d'un nouveau monde";
                case ExpeditionType.Treaty: return $"confiance du gouvernement +{template.amount} %";
                case ExpeditionType.Espionage: return $"préparatifs de l'invasion −{template.amount}";
                case ExpeditionType.Training: return $"+{template.amount} XP de plus pour chaque soldat";
                case ExpeditionType.Convoy: return $"+{CampaignRules.FormatBudget(template.amount)}";
                default: return "un combattant rejoint la base";
            }
        }

        /// <summary>Ligne d'une proposition : « Filon de naquadah », puis « G4K-731 — 5 jours — +8 naquadah ».</summary>
        public static string FormatOffer(CampaignState state, ExpeditionOffer offer, ExpeditionRules rules)
        {
            ExpeditionTemplate template = rules.Find(offer.type);
            return template == null ? offer.world : $"<b>{template.title}</b>\n{offer.world} — {FormatDays(CampaignPrometheus.GetExpeditionDays(state, template.days, rules.FlightPercent))} — {FormatReward(template)}";
        }

        /// <summary>L'expédition en cours, sur deux lignes courtes : la troisième dit quand l'équipe rentre (étape 173).</summary>
        public static string FormatActive(ExpeditionOffer offer, ExpeditionRules rules)
        {
            ExpeditionTemplate template = rules.Find(offer.type);
            return template == null ? offer.world : $"<b>{template.title}</b> — {offer.world}\n{FormatReward(template)}";
        }

        private static string FormatDays(int days) => $"{days} jour{(days > 1 ? "s" : string.Empty)}";

        /// <summary>Fiche d'une expédition : description, durée, récompense, risque avec l'équipe choisie.</summary>
        public static string FormatDetails(CampaignState state, ExpeditionOffer offer, IReadOnlyList<int> team, ExpeditionRules rules, Func<string, string> className)
        {
            ExpeditionTemplate template = rules.Find(offer.type);
            if (template == null)
            {
                return string.Empty;
            }
            int risk = GetRisk(state, template, team, rules);
            var text = new StringBuilder();
            text.Append(template.description);
            text.Append($"\n\n<b>Durée :</b> {FormatDays(CampaignPrometheus.GetExpeditionDays(state, template.days, rules.FlightPercent))}")
                .Append(CampaignPrometheus.HasEngines(state) ? $" ({template.days} sans le {CampaignPrometheus.Name})" : string.Empty); // étape 164
            text.Append($"\n<b>Rapporte :</b> {FormatReward(template)}, et de l'expérience");
            text.Append($"\n<b>Risque d'embuscade :</b> <color={(risk >= 20 ? "#FF7F6E" : risk >= 10 ? "#E0B45A" : "#8CFF8C")}>{risk} %</color> — {(rules.PlayableAmbush ? "se battre pour rentrer, ou tout abandonner" : "un soldat rentrerait blessé")}");
            if (!string.IsNullOrEmpty(template.classId))
            {
                text.Append($"\n<b>Classe adaptée :</b> {(className != null ? className(template.classId) : template.classId)} (risque divisé par deux)");
            }
            return text.ToString();
        }

        /// <summary>« Expédition sur G4K-731 — 3 j 4 h », ou vide.</summary>
        public static string FormatProgressLine(CampaignState state)
        {
            return IsAmbushed(state) ? $"Expédition sur {state.expedition.active.world} — <color=#FF7F6E>EMBUSCADE</color>"
                : IsActive(state) ? $"Expédition sur {state.expedition.active.world} — {CampaignMedical.FormatDuration(state.expedition.hoursLeft)}" : string.Empty;
        }

        /// <summary>Raison d'un refus.</summary>
        public static string FormatCheck(ExpeditionCheck check, ExpeditionRules rules)
        {
            switch (check)
            {
                case ExpeditionCheck.Closed: return "Cette expédition n'est plus possible.";
                case ExpeditionCheck.AlreadyAway: return "Une équipe est déjà partie : attendez son retour.";
                case ExpeditionCheck.IncompleteTeam: return $"Choisissez {rules.TeamSize} soldats.";
                case ExpeditionCheck.SoldierUnavailable: return "Un de ces soldats n'est pas disponible.";
                case ExpeditionCheck.BaseUnderAttack: return "La base est en alerte : personne ne part avant la fin de l'attaque.";
                case ExpeditionCheck.GateDisabled: return "La salle de la porte manque d'énergie.";
                default: return string.Empty;
            }
        }

        public static bool IsNews(StoryNews news) => news.type == StoryNewsType.Expeditions || news.type == StoryNewsType.ExpeditionBack
            || news.type == StoryNewsType.ExpeditionAmbush;

        public static string FormatNewsTitle(StoryNews news)
        {
            return news.type == StoryNewsType.ExpeditionAmbush ? "EMBUSCADE" : news.type == StoryNewsType.ExpeditionBack ? "RETOUR D'EXPÉDITION" : "DES MONDES À EXPLORER";
        }

        public static string FormatNewsBody(StoryNews news, CampaignState state, StoryRules story)
        {
            if (news.type == StoryNewsType.ExpeditionAmbush)
            {
                return FormatAmbush(state, story);
            }
            if (news.type == StoryNewsType.ExpeditionBack)
            {
                return news.detail;
            }
            int size = story?.Expedition != null ? story.Expedition.TeamSize : 2;
            return "Toutes les portes ne mènent pas à un combat. Le commandement autorise les expéditions : "
                + $"<b>{size} soldats</b> passent la porte pour quelques jours et rapportent des matériaux, une adresse ou une alliance.\n\n"
                + "Ils gagnent de l'expérience, mais ils ne peuvent pas partir en mission pendant ce temps, et une embuscade peut les attendre au retour.\n\n"
                + "Bouton <b>EXPÉDITIONS</b>, en bas de l'écran.";
        }
    }
}
