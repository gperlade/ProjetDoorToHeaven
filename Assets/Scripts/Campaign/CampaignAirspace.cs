using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Maps;

namespace DoorToHeaven.Campaign
{
    /// <summary>Un F-302 du hangar, sauvegardé dans la partie.</summary>
    [Serializable]
    public sealed class FighterRecord
    {
        public int number;
        /// <summary>Heures de réparation restantes (0 : prêt à décoller).</summary>
        public int repairHours;
    }

    /// <summary>Espace aérien de la Terre (étape 138) : nos F-302, le prochain éclaireur ennemi, l'épave du dernier abattu.</summary>
    [Serializable]
    public sealed class AirspaceState
    {
        public List<FighterRecord> fighters = new List<FighterRecord>();
        public int nextNumber = 1;
        /// <summary>Heures avant le prochain éclaireur (0 : pas encore tiré).</summary>
        public int hoursToNext;
        /// <summary>Un al'kesh est au-dessus de la Terre : il peut être intercepté.</summary>
        public bool scoutPending;
        /// <summary>Heures avant qu'il reparte avec ses images (étape 174).</summary>
        public int scoutHours;
        /// <summary>Le tout premier, arrivé au-dessus d'une base sans F-302 : son départ ne coûte rien.</summary>
        public bool scoutExcused;
        /// <summary>Hasard de ce combat, tiré à l'arrivée : recharger la partie ne change pas la chance.</summary>
        public int fightSeed;
        public int scoutsSeen;
        public int scoutsShotDown;
        public DiscoveredAddress wreck = new DiscoveredAddress();
        /// <summary>Heures avant que les Jaffas aient fini de vider l'épave.</summary>
        public int wreckHours;

        /// <summary>JsonUtility recrée un objet vide à la place de null.</summary>
        public bool HasWreck => wreckHours > 0 && wreck != null && !string.IsNullOrEmpty(wreck.designation);
    }

    /// <summary>Réglages de l'espace aérien (étape 138), créés par CampaignSettings.StoryRules.</summary>
    public sealed class AirspaceRules
    {
        /// <summary>Premier éclaireur, puis délai entre deux, en jours (tirés au hasard entre les deux).</summary>
        public int FirstMinDays = 44;
        public int FirstMaxDays = 54;
        public int MinDays = 26;
        public int MaxDays = 40;
        /// <summary>Jours qu'il passe au-dessus de la Terre (étape 174) : assez pour construire un F-302 après son arrivée.</summary>
        public int StayDays = 10;

        public int MaxFighters = 3;
        public int RepairDaysPerPoint = 2;
        /// <summary>Confiance perdue si l'éclaireur repart avec ses images, gagnée s'il est abattu.</summary>
        public int PassedConfidence = 4;
        public int ShotDownConfidence = 3;

        // Combat.
        public int Rounds = 5;
        public int FighterHull = 6;
        public int FighterMinDamage = 2;
        public int FighterMaxDamage = 3;
        public int ScoutMinDamage = 2;
        public int ScoutMaxDamage = 4;
        /// <summary>Coque de l'al'kesh : menace 1 à 3, 4 à 6, 7 et plus.</summary>
        public int[] ScoutHulls = { 10, 17, 23 };
        /// <summary>Chances de toucher et risques, dans l'ordre d'AirManeuver (un missile accompagne une attaque normale).</summary>
        public int[] HitChances = { 60, 85, 35 };
        public int[] Risks = { 45, 70, 20 };
        public int MissileChance = 90;
        public int MissileDamage = 6;
        public int MissileNaquadah = 2;

        // Épave.
        public int WreckDays = 9;
        public int WreckNaquadah = 8;
        public int WreckTrinium = 14;
        /// <summary>Jours de travail offerts au laboratoire par les machines de l'épave.</summary>
        public int WreckLabDays = 3;

        // Appui aérien en mission (étape 140).
        /// <summary>Dégâts de chaque tir (0 : pas d'appui), puis jours de révision de l'appareil.</summary>
        public int SupportDamage = 4;
        public int SupportRestDays = 6;

        /// <summary>Niveau de menace d'une partie (null : 1).</summary>
        public Func<CampaignState, int> ThreatLevel;

        public int GetScoutHull(int threatLevel) => ScoutHulls[Math.Min(ScoutHulls.Length - 1, threatLevel >= 7 ? 2 : threatLevel >= 4 ? 1 : 0)];
        public int GetScoutShots(int threatLevel) => threatLevel >= 7 ? 2 : 1;
        public int GetHitChance(AirManeuver maneuver) => HitChances[maneuver == AirManeuver.Missile ? 0 : (int)maneuver];
        public int GetRisk(AirManeuver maneuver) => Risks[maneuver == AirManeuver.Missile ? 0 : (int)maneuver];
        public int GetThreat(CampaignState state) => ThreatLevel != null ? ThreatLevel(state) : 1;
    }

    /// <summary>
    /// Espace aérien (étape 138), logique pure et testable, sur le modèle des ovnis de XCOM : de temps en temps, un al'kesh vient photographier
    /// nos défenses pendant quelques jours. Avec des F-302 prêts, le joueur l'intercepte quand il veut (AirFight), même construits après son
    /// arrivée (étape 174) ; abattu, il s'écrase sur un monde que nous pouvons fouiller. S'il repart, le commandement perd un peu confiance.
    /// </summary>
    public static class CampaignAirspace
    {
        public const string FighterId = "F302";
        public const string FighterName = "Chasseur F-302";
        public const string InterceptLabel = "INTERCEPTER";
        public const string LaterLabel = "PLUS TARD";
        private const string WreckText = " Un al'kesh abattu au-dessus de la Terre y a fini sa course.";
        /// <summary>« Chapitre » de la nouvelle quand il est là depuis un moment et qu'un F-302 vient d'être prêt ; à l'arrivée, c'est son numéro.</summary>
        private const int StillThere = 0;

        private static readonly Random SharedRandom = new Random();

        /// <summary>État de l'espace aérien, créé s'il manque (sauvegarde d'avant l'étape 138).</summary>
        public static AirspaceState Ensure(CampaignState state)
        {
            state.airspace ??= new AirspaceState();
            state.airspace.fighters ??= new List<FighterRecord>();
            return state.airspace;
        }

        // ------------------------------------------------------------------
        // Hangar
        // ------------------------------------------------------------------

        public static int CountFighters(CampaignState state) => state == null ? 0 : Ensure(state).fighters.Count;

        public static int CountReady(CampaignState state)
        {
            return state == null ? 0 : Ensure(state).fighters.FindAll(fighter => fighter.repairHours <= 0).Count;
        }

        /// <summary>F-302 au hangar ou commandés à l'atelier.</summary>
        public static int CountOwnedOrOrdered(CampaignState state, TechnologyRules technology)
        {
            int count = CountFighters(state);
            foreach (ProductionOrder order in state?.production ?? new List<ProductionOrder>())
            {
                WorkshopRecipe recipe = technology?.FindRecipe(order.recipeId);
                count += recipe != null && recipe.IsFighter ? 1 : 0;
            }
            return count;
        }

        /// <summary>L'atelier vient d'en terminer un.</summary>
        public static void AddFighter(CampaignState state)
        {
            AirspaceState airspace = Ensure(state);
            int readyBefore = CountReady(state);
            airspace.fighters.Add(new FighterRecord { number = Math.Max(1, airspace.nextNumber) });
            airspace.nextNumber = Math.Max(1, airspace.nextNumber) + 1;
            AnnounceReady(state, readyBefore);
        }

        /// <summary>Un premier F-302 devient prêt alors que l'al'kesh est encore là (étape 174) : la question est posée de nouveau.</summary>
        private static void AnnounceReady(CampaignState state, int readyBefore)
        {
            if (readyBefore > 0 || !CanIntercept(state))
            {
                return;
            }
            state.storyNews ??= new List<StoryNews>();
            if (!state.storyNews.Exists(news => news.type == StoryNewsType.ScoutSighted))
            {
                state.storyNews.Add(new StoryNews { type = StoryNewsType.ScoutSighted, chapter = StillThere });
            }
        }

        // ------------------------------------------------------------------
        // Le temps passe
        // ------------------------------------------------------------------

        public static void Progress(CampaignState state, int hours, StoryRules story, Random random = null)
        {
            AirspaceRules rules = story?.Airspace;
            if (state == null || rules == null || hours <= 0 || !state.storyInitialized || state.IsCampaignOver)
            {
                return;
            }
            random ??= SharedRandom;
            AirspaceState airspace = Ensure(state);
            int readyBefore = CountReady(state);
            foreach (FighterRecord fighter in airspace.fighters)
            {
                fighter.repairHours = Math.Max(0, fighter.repairHours - hours);
            }
            airspace.wreckHours = Math.Max(0, airspace.wreckHours - hours);
            if (airspace.scoutPending)
            {
                airspace.scoutHours = GetScoutHours(state, rules) - hours;
                if (airspace.scoutHours <= 0)
                {
                    Depart(state, rules);
                }
                AnnounceReady(state, readyBefore);
            }
            if (airspace.hoursToNext <= 0)
            {
                // Première fois : compté depuis le début de la campagne (une partie plus ancienne attend au moins quelques jours).
                int first = DrawHours(rules.FirstMinDays, rules.FirstMaxDays, random) - state.day * BaseConstruction.HoursPerDay;
                airspace.hoursToNext = Math.Max(5 * BaseConstruction.HoursPerDay, first);
            }
            airspace.hoursToNext -= hours;
            if (airspace.hoursToNext <= 0)
            {
                Sight(state, rules, random);
            }
        }

        /// <summary>Un al'kesh sort de l'hyperespace : une nouvelle à lire, et une décision si un F-302 est prêt.</summary>
        public static void Sight(CampaignState state, AirspaceRules rules, Random random = null)
        {
            random ??= SharedRandom;
            AirspaceState airspace = Ensure(state);
            airspace.scoutPending = true;
            airspace.scoutsSeen++;
            airspace.scoutHours = Math.Max(1, rules.StayDays) * BaseConstruction.HoursPerDay;
            airspace.scoutExcused = airspace.scoutsSeen <= 1 && airspace.fighters.Count == 0;
            airspace.fightSeed = random.Next(1, int.MaxValue);
            airspace.hoursToNext = DrawHours(rules.MinDays, rules.MaxDays, random);
            state.storyNews ??= new List<StoryNews>();
            state.storyNews.Add(new StoryNews { type = StoryNewsType.ScoutSighted, chapter = airspace.scoutsSeen });
        }

        /// <summary>Vrai si la première nouvelle à lire est un al'kesh, et qu'un F-302 peut décoller.</summary>
        public static bool IsDecision(CampaignState state) => IsScoutNews(state) && CountReady(state) > 0;

        /// <summary>Vrai si la première nouvelle à lire est un al'kesh qui attend une réponse.</summary>
        public static bool IsScoutNews(CampaignState state)
        {
            return state?.storyNews != null && state.storyNews.Count > 0 && state.storyNews[0].type == StoryNewsType.ScoutSighted
                && Ensure(state).scoutPending;
        }

        /// <summary>Vrai si un al'kesh est au-dessus de la Terre et qu'un F-302 peut décoller, nouvelle lue ou non.</summary>
        public static bool CanIntercept(CampaignState state) => state != null && Ensure(state).scoutPending && CountReady(state) > 0;

        /// <summary>Heures avant son départ (0 : il n'y a personne). Une partie sauvegardée avant l'étape 174 lui donne le temps normal.</summary>
        public static int GetScoutHours(CampaignState state, AirspaceRules rules)
        {
            return state == null || !Ensure(state).scoutPending ? 0
                : state.airspace.scoutHours > 0 ? state.airspace.scoutHours : Math.Max(1, rules.StayDays) * BaseConstruction.HoursPerDay;
        }

        /// <summary>PLUS TARD : la nouvelle est lue, il reste là. L'interception se lance ensuite depuis la liste « À FAIRE ».</summary>
        public static bool Postpone(CampaignState state)
        {
            return IsScoutNews(state) && state.storyNews.RemoveAll(news => news.type == StoryNewsType.ScoutSighted) > 0;
        }

        /// <summary>
        /// Confiance perdue si celui-ci repart. Le tout premier ne coûte rien à une base sans F-302 : personne ne pouvait le prévoir.
        /// </summary>
        public static int GetPassedCost(CampaignState state, AirspaceRules rules)
        {
            return Ensure(state).scoutExcused ? 0 : Math.Max(0, rules.PassedConfidence);
        }

        /// <summary>Son temps est écoulé : il repart, et une nouvelle le dit (la confiance ne baisse jamais sans explication).</summary>
        private static void Depart(CampaignState state, AirspaceRules rules)
        {
            int before = state.confidence;
            LetPass(state, rules);
            state.storyNews ??= new List<StoryNews>();
            state.storyNews.Add(new StoryNews { type = StoryNewsType.ScoutLeft, chapter = before - state.confidence });
        }

        /// <summary>Il repart tout de suite avec ses images.</summary>
        public static bool LetPass(CampaignState state, AirspaceRules rules, Random random = null)
        {
            if (state == null || rules == null || !Ensure(state).scoutPending)
            {
                return false;
            }
            state.confidence = Math.Clamp(state.confidence - GetPassedCost(state, rules), 0, 100);
            CloseScout(state);
            return true;
        }

        private static void CloseScout(CampaignState state)
        {
            state.airspace.scoutPending = false;
            state.airspace.scoutHours = 0;
            state.storyNews?.RemoveAll(news => news.type == StoryNewsType.ScoutSighted);
        }

        // ------------------------------------------------------------------
        // Combat
        // ------------------------------------------------------------------

        /// <summary>Le combat qui attend, avec tous les F-302 prêts (null : aucun al'kesh, ou personne pour décoller).</summary>
        public static AirFight CreateFight(CampaignState state, AirspaceRules rules)
        {
            if (state == null || rules == null || !Ensure(state).scoutPending || CountReady(state) == 0)
            {
                return null;
            }
            var numbers = new List<int>();
            foreach (FighterRecord fighter in state.airspace.fighters)
            {
                if (fighter.repairHours <= 0)
                {
                    numbers.Add(fighter.number);
                }
            }
            return new AirFight(numbers, rules.GetThreat(state), rules, new Random(state.airspace.fightSeed));
        }

        /// <summary>
        /// Fin du combat : missile payé, F-302 à réparer ou perdus, confiance, et l'épave à fouiller si l'al'kesh est abattu.
        /// Retourne le compte rendu à afficher.
        /// </summary>
        public static string ApplyFight(CampaignState state, AirFight fight, AirspaceRules rules, DiscoveryRules discovery, Random random = null)
        {
            if (state == null || fight == null || rules == null || !fight.IsOver || !Ensure(state).scoutPending)
            {
                return string.Empty;
            }
            var text = new StringBuilder();
            if (fight.MissileUsed)
            {
                state.naquadah = Math.Max(0, state.naquadah - rules.MissileNaquadah);
            }
            if (fight.Result == AirFightResult.ShotDown)
            {
                DiscoveredAddress address = ShootDown(state, rules, discovery, random);
                text.Append("<b>Al'kesh abattu.</b> Il a sauté en hyperespace une dernière fois, en flammes, et s'est écrasé sur ")
                    .Append(address.designation).Append(", un monde qui a une porte des étoiles.\n\nSon épave est à fouiller pendant ")
                    .Append(rules.WreckDays).Append(" jours (COMPOSER LA PORTE).");
                if (rules.ShotDownConfidence > 0)
                {
                    text.Append(" Confiance +").Append(rules.ShotDownConfidence).Append('.');
                }
            }
            else
            {
                int before = state.confidence;
                LetPass(state, rules);
                text.Append(fight.Result == AirFightResult.Escaped ? "<b>Il s'est échappé.</b> L'al'kesh a sauté en hyperespace avec ses images."
                    : fight.Result == AirFightResult.Defeated ? "<b>Escadrille perdue.</b> L'al'kesh est reparti avec ses images."
                    : "<b>Combat rompu.</b> Les F-302 rentrent, l'al'kesh repart avec ses images.");
                if (before != state.confidence)
                {
                    text.Append(" Confiance −").Append(before - state.confidence).Append('.');
                }
            }
            AppendFighters(state, fight, rules, text);
            return text.ToString();
        }

        /// <summary>L'al'kesh est abattu, par un F-302 ou par les drones des Anciens (étape 147) : la confiance, et son épave. Retourne l'adresse.</summary>
        internal static DiscoveredAddress ShootDown(CampaignState state, AirspaceRules rules, DiscoveryRules discovery, Random random)
        {
            Ensure(state).scoutsShotDown++;
            state.confidence = Math.Clamp(state.confidence + rules.ShotDownConfidence, 0, 100);
            CloseScout(state);
            DiscoveredAddress address = CampaignDiscovery.CreateAddress(state, discovery, random ?? SharedRandom);
            address.description = CreateWreckDescription(address.description);
            state.airspace.wreck = address;
            state.airspace.wreckHours = Math.Max(1, rules.WreckDays) * BaseConstruction.HoursPerDay;
            return address;
        }

        private static void AppendFighters(CampaignState state, AirFight fight, AirspaceRules rules, StringBuilder text)
        {
            text.Append('\n');
            foreach (AirFighter fighter in fight.Fighters)
            {
                FighterRecord record = state.airspace.fighters.Find(known => known.number == fighter.Number);
                if (record == null || fighter.Damage == 0)
                {
                    continue;
                }
                if (!fighter.IsFlying)
                {
                    state.airspace.fighters.Remove(record);
                    text.Append('\n').Append(fighter.Name).Append(" : détruit, pilote récupéré.");
                    continue;
                }
                record.repairHours = fighter.Damage * Math.Max(0, rules.RepairDaysPerPoint) * BaseConstruction.HoursPerDay;
                if (record.repairHours > 0)
                {
                    text.Append('\n').Append(fighter.Name).Append(" : ").Append(CampaignMedical.FormatDuration(record.repairHours)).Append(" de réparation.");
                }
            }
        }

        // ------------------------------------------------------------------
        // Épave
        // ------------------------------------------------------------------

        public static bool HasWreck(CampaignState state) => state?.airspace != null && state.airspace.HasWreck;

        public static bool IsWreck(CampaignState state, string designation)
        {
            return HasWreck(state) && !string.IsNullOrEmpty(designation) && state.airspace.wreck.designation == designation;
        }

        /// <summary>Le décor de l'adresse tirée (première phrase), et l'épave à la place du reste.</summary>
        public static string CreateWreckDescription(string description)
        {
            string land = string.IsNullOrWhiteSpace(description) ? "Forêt tempérée" : description;
            int end = land.IndexOfAny(new[] { '.', ';', '\n' });
            return (end >= 0 ? land.Substring(0, end) : land).Trim() + "." + WreckText;
        }

        public static void AddDestinations(CampaignState state, List<IGateDestination> result)
        {
            if (HasWreck(state))
            {
                result.Insert(0, state.airspace.wreck);
            }
        }

        /// <summary>Au départ : la carte a l'épave pour site.</summary>
        public static void PreparePlan(CampaignState state, IGateDestination destination, MissionPlan plan)
        {
            if (plan != null && destination != null && IsWreck(state, destination.Designation))
            {
                plan.site = SiteKind.CrashedShip;
            }
        }

        /// <summary>Étape 140 : un F-302 prêt peut appuyer l'équipe (le ciel de la mission décidera : AirSupportRules.CanFly).</summary>
        public static void PrepareSupport(CampaignState state, StoryRules story, MissionPlan plan)
        {
            if (plan != null)
            {
                plan.airSupport = story?.Airspace != null && CountReady(state) > 0 ? story.Airspace.SupportDamage : 0;
            }
        }

        /// <summary>Étape 140 : le F-302 demandé pendant la mission part en révision.</summary>
        private static void ApplySupport(CampaignState state, MissionReport report, AirspaceRules rules)
        {
            FighterRecord fighter = report.airSupportUsed ? Ensure(state).fighters.Find(candidate => candidate.repairHours <= 0) : null;
            if (fighter != null)
            {
                fighter.repairHours = Math.Max(0, rules.SupportRestDays) * BaseConstruction.HoursPerDay;
                report.airSupportFighter = fighter.number;
                report.airSupportRestDays = Math.Max(0, rules.SupportRestDays);
            }
        }

        /// <summary>
        /// Retour de mission : l'appareil venu en appui part en révision. Mission sur l'épave : réussie, elle est vidée ; dans tous les cas, il n'en
        /// reste rien ensuite.
        /// </summary>
        public static void ApplyMission(CampaignState state, MissionReport report, StoryRules story)
        {
            if (state != null && report != null)
            {
                ApplySupport(state, report, story?.Airspace ?? new AirspaceRules());
            }
            if (state == null || report == null || !IsWreck(state, report.destination))
            {
                return;
            }
            AirspaceRules rules = story?.Airspace ?? new AirspaceRules();
            if (report.victory)
            {
                report.wreckSearched = true;
                report.giftNaquadah = rules.WreckNaquadah;
                report.giftTrinium = rules.WreckTrinium;
                report.studyDays += rules.WreckLabDays;
                state.naquadah += rules.WreckNaquadah;
                state.trinium += rules.WreckTrinium;
                state.studyPoints += rules.WreckLabDays * BaseConstruction.HoursPerDay * CampaignResearch.PointsPerHour;
            }
            state.airspace.wreck = new DiscoveredAddress();
            state.airspace.wreckHours = 0;
        }

        private static int DrawHours(int minDays, int maxDays, Random random)
        {
            int min = Math.Max(1, minDays) * BaseConstruction.HoursPerDay;
            return random.Next(min, Math.Max(min, maxDays * BaseConstruction.HoursPerDay) + 1);
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        public static bool IsNews(StoryNews news) => news.type == StoryNewsType.ScoutSighted || news.type == StoryNewsType.ScoutLeft;

        public static string FormatNewsTitle(StoryNews news) => news.type == StoryNewsType.ScoutLeft ? "L'AL'KESH EST REPARTI"
            : news.chapter == StillThere ? "F-302 PRÊT : L'AL'KESH EST ENCORE LÀ" : "AL'KESH AU-DESSUS DE LA TERRE";

        public static string FormatNewsBody(StoryNews news, CampaignState state, StoryRules story)
        {
            if (news.type == StoryNewsType.ScoutLeft)
            {
                return "L'al'kesh a sauté en hyperespace. La flotte de Montu connaît maintenant une partie de nos défenses.\n\n"
                    + (news.chapter > 0 ? $"<b>Confiance −{news.chapter}.</b> " : "Cette fois, personne d'autre que nous ne l'a vu. ")
                    + "Il en viendra d'autres : gardez des F-302 prêts au hangar.";
            }
            AirspaceRules rules = story?.Airspace ?? new AirspaceRules();
            int owned = CountFighters(state), ready = CountReady(state), cost = GetPassedCost(state, rules);
            string text = (news.chapter == StillThere ? "L'al'kesh photographie toujours nos défenses, et le hangar annonce un F-302 en état de voler."
                : "Un al'kesh, un bombardier goa'uld, vient de sortir de l'hyperespace. Il ne tire pas : il photographie nos défenses pour la flotte de Montu.")
                + "\n\n<b>Il repartira dans " + CampaignMedical.FormatDuration(GetScoutHours(state, rules)) + ".</b> ";
            if (ready > 0)
            {
                return text + $"<b>{FormatCount(ready)} prêt{Plural(ready)} à décoller.</b> S'il tient {rules.Rounds} passes, il s'échappe ; abattu, il laisse une "
                    + $"épave à fouiller.\n\n{InterceptLabel} : tous nos F-302 prêts l'attaquent, vous choisissez leurs manœuvres.\n"
                    + $"{LaterLabel} : l'interception reste possible jusqu'à son départ, dans la liste À FAIRE.\n"
                    + (cost > 0 ? $"S'il repart avec ses images : confiance −{cost}." : "S'il repart avec ses images, nous n'aurons rien perdu cette fois.");
            }
            text += owned > 0 ? "Aucun F-302 n'est prêt : ils sont tous en réparation. Le premier réparé pourra encore l'attaquer (liste À FAIRE).\n\n"
                : "Rien, sur Terre, ne peut encore le rejoindre. Un « Chasseur F-302 » construit à l'atelier avant son départ pourra l'attaquer (liste À FAIRE) ; "
                    + "il faut d'abord l'avoir étudié au laboratoire.\n\n";
            return text + (cost > 0 ? $"S'il repart avec ses images : <b>confiance −{cost}</b>."
                : "S'il repart, nous n'aurons rien perdu cette fois. Il en viendra d'autres, et le commandement comptera sur nous.");
        }

        private static string FormatCount(int count) => count == 1 ? "1 F-302" : $"{count} F-302";
        private static string Plural(int count) => count > 1 ? "s" : string.Empty;

        public static string FormatTimeLeft(CampaignState state) => HasWreck(state) ? CampaignMedical.FormatDuration(state.airspace.wreckHours) : string.Empty;

        /// <summary>Lignes de la liste des chantiers : l'al'kesh au-dessus de la Terre, l'épave à fouiller, et les F-302 en réparation.</summary>
        public static string FormatProgressLines(CampaignState state)
        {
            if (state?.airspace == null)
            {
                return string.Empty;
            }
            var text = new StringBuilder();
            if (state.airspace.scoutPending)
            {
                text.Append("Al'kesh au-dessus de la Terre : repart dans ").Append(CampaignMedical.FormatDuration(Math.Max(1, state.airspace.scoutHours)));
            }
            if (HasWreck(state))
            {
                text.Append(text.Length > 0 ? "\n" : string.Empty).Append("Épave d'al'kesh : ").Append(state.airspace.wreck.designation).Append(" — ").Append(FormatTimeLeft(state));
            }
            foreach (FighterRecord fighter in Ensure(state).fighters)
            {
                if (fighter.repairHours > 0)
                {
                    text.Append(text.Length > 0 ? "\n" : string.Empty).Append("F-302 n°\u00A0").Append(fighter.number).Append(" : réparé dans ")
                        .Append(CampaignMedical.FormatDuration(fighter.repairHours));
                }
            }
            return text.ToString();
        }

        /// <summary>Fiche de l'atelier : ce que vaut un F-302, et combien il y en a.</summary>
        public static string FormatStats(CampaignState state, AirspaceRules rules)
        {
            rules ??= new AirspaceRules();
            return $"coque {rules.FighterHull}, {rules.FighterMinDamage} à {rules.FighterMaxDamage} dégâts. Hangar : {CountFighters(state)} sur {rules.MaxFighters}";
        }

        /// <summary>Ligne du rapport de mission : l'appareil venu en appui (vide s'il n'est pas sorti, étape 140).</summary>
        public static string FormatSupport(MissionReport report)
        {
            return report == null || !report.airSupportUsed || report.airSupportFighter <= 0 ? string.Empty
                : $"Appui aérien : le F-302 n°\u00A0{report.airSupportFighter} est en révision pour {report.airSupportRestDays} jours";
        }

        /// <summary>Ligne du rapport de mission (vide si la mission n'était pas une épave fouillée).</summary>
        public static string FormatReport(MissionReport report)
        {
            return report != null && report.wreckSearched
                ? "Épave de l'al'kesh vidée : " + CampaignMaterials.Format(report.giftNaquadah, report.giftTrinium)
                    + (report.studyDays > 0 ? $", et {report.studyDays} jours de travail pour le laboratoire" : string.Empty)
                : string.Empty;
        }
    }
}
