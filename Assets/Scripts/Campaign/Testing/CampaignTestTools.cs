using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Units;

namespace DoorToHeaven.Campaign.Testing
{
    /// <summary>Une action de la fenêtre ESSAIS : son bouton, son effet (retourne la phrase à afficher) et les heures à passer ensuite.</summary>
    public sealed class TestTool
    {
        public readonly string Label;
        public readonly int Hours;
        private readonly Func<CampaignState, CampaignSettings, string> run;

        public TestTool(string label, Func<CampaignState, CampaignSettings, string> action, int hours = 0)
        {
            Label = label;
            run = action;
            Hours = hours;
        }

        public string Run(CampaignState state, CampaignSettings settings)
        {
            return state == null || settings == null || state.IsCampaignOver ? "La campagne est terminée." : run(state, settings);
        }
    }

    /// <summary>
    /// OUTILS DE TEST (étape 117, à retirer avec le dossier Testing à la fin du développement) : donner des objets, changer l'état des soldats,
    /// faire arriver un événement tout de suite. Ils passent par les mêmes fonctions que le jeu : ce qu'on voit est ce qui arriverait.
    /// </summary>
    public static class CampaignTestTools
    {
        private const int Money = 500000;
        private const int Materials = 30;
        private const int TacticsPoints = 10;
        private const int WoundHealth = 4;
        private const int ExhaustedDays = 20;
        private const int ShortRepairDays = 2;
        /// <summary>Missions calmes comptées à l'Ashrak : il est alors sûr de venir à la prochaine mission possible.</summary>
        private const int CertainAshrakMissions = 10;
        private static readonly Random SharedRandom = new Random();

        public static readonly TestTool[] Resources =
        {
            new TestTool("+500 000 $", (state, settings) => { state.budget += Money; return "500 000 $ de plus."; }),
            new TestTool("+30 naquadah et trinium", GiveMaterials),
            new TestTool("+10 points de tactique", (state, settings) => { state.tacticsPoints += TacticsPoints; return "10 points de tactique de plus."; }),
            new TestTool("Objets : 3 de chaque", GiveItems),
            new TestTool("Armes, armures : 2 de chaque", GiveEquipment),
            new TestTool("M.A.L.P. armé", (state, settings) => { CampaignVehicles.Build(state); return "Le M.A.L.P. armé est au garage : il part avec l'équipe s'il reste une place."; }),
            new TestTool("Sarcophage chargé", GiveSarcophagus),
            new TestTool("+1 spécialiste civil", GiveSpecialist),
            new TestTool("Percée scientifique", OfferBreakthrough),
            new TestTool("Avant-poste des Anciens", AdvanceOutpost),
            new TestTool("Prométhée : étape suivante", BuildPrometheus),
            new TestTool("Toutes les recherches", FinishResearch, 1),
            new TestTool("Finir ce qui est en cours", FinishProjects, 1),
            new TestTool("Avancer de 5 jours", (state, settings) => "Le temps passe ; une nouvelle l'arrête.", 5 * BaseConstruction.HoursPerDay)
        };

        public static readonly TestTool[] Soldiers =
        {
            new TestTool("Guérir et reposer tous", HealAll),
            new TestTool("Blesser un soldat", WoundOne),
            new TestTool("Épuiser l'équipe", TireSquad),
            new TestTool("Donner une séquelle", GiveTrauma),
            new TestTool("Une décoration à remettre", AwardMedal, 1),
            new TestTool("Un grade de plus pour tous", PromoteAll),
            new TestTool("Former un binôme", BondPair),
            new TestTool("Tous porteurs du gène", GiveGene, 1),
            new TestTool("Faire capturer un soldat", CaptureSoldier, 1),
            new TestTool("Un prisonnier à interroger", GivePrisoner, 1),
            new TestTool("Toutes les fiches d'ennemis", DefeatAll, 1),
            new TestTool("Embuscade d'expédition", AmbushExpedition, 1),
            new TestTool("Al'kesh, et deux F-302 prêts", SightScout)
        };

        public static readonly TestTool[] Events =
        {
            new TestTool("Village à défendre", (state, settings) => CallForHelp(state, settings, false)),
            new TestTool("Village à évacuer", (state, settings) => CallForHelp(state, settings, true)),
            new TestTool("Ha'tak en orbite", SightShip),
            new TestTool("Al'kesh, aucun F-302 prêt", SightScoutAlone),
            new TestTool("Monde des Réplicateurs", InvadeWorld),
            new TestTool("Ashrak à nos trousses", SendAshrak, 1),
            new TestTool("Opération ennemie", PrepareOperation),
            new TestTool("Le Trust : étape suivante", AdvanceTrust, 1),
            new TestTool("Décision du commandant", AskDecision, 1),
            new TestTool("Commencer une piste", BeginTrail),
            new TestTool("Ouvrir le comptoir", OpenTrade),
            new TestTool("Attaque de la base", AttackBase, 1),
            new TestTool("Réplicateurs dans la base", SendSwarm, 1),
            new TestTool("Base perdue (Site Alpha)", LoseBase, 1) // toujours en dernier : ensuite, plus d'essais
        };

        // ------------------------------------------------------------------
        // Ressources et objets
        // ------------------------------------------------------------------

        private static string GiveMaterials(CampaignState state, CampaignSettings settings)
        {
            state.naquadah += Materials;
            state.trinium += Materials;
            return "30 naquadah et 30 trinium de plus.";
        }

        private static string GiveItems(CampaignState state, CampaignSettings settings)
        {
            foreach (ArmoryCatalog.ItemEntry entry in settings.ArmoryCatalog.Items)
            {
                Give(state, entry.item, 3);
            }
            return "Trois objets de chaque sorte et les pièces d'armes sont à l'armurerie.";
        }

        private static string GiveEquipment(CampaignState state, CampaignSettings settings)
        {
            foreach (ArmoryCatalog.WeaponEntry entry in settings.ArmoryCatalog.Weapons)
            {
                Give(state, entry.weapon, 2);
            }
            foreach (ArmoryCatalog.ArmorEntry entry in settings.ArmoryCatalog.Armors)
            {
                Give(state, entry.armor, 2);
            }
            return "Deux exemplaires de chaque arme et de chaque armure sont à l'armurerie.";
        }

        private static void Give(CampaignState state, UnityEngine.Object asset, int count)
        {
            if (asset != null)
            {
                CampaignArmory.AddStock(state, ArmoryCatalog.GetId(asset), count);
            }
        }

        private static string GiveSarcophagus(CampaignState state, CampaignSettings settings)
        {
            state.sarcophagus ??= new SarcophagusState();
            if (!state.sarcophagus.owned)
            {
                CampaignSarcophagus.Give(state);
            }
            state.sarcophagus.rechargeHours = 0;
            return "Le sarcophage est prêt : fiche d'un soldat blessé.";
        }

        private static string GiveSpecialist(CampaignState state, CampaignSettings settings)
        {
            CampaignStaff.Ensure(state).count++;
            return "Un spécialiste de plus : fiche d'une salle, bouton AFFECTER.";
        }

        private static string FinishResearch(CampaignState state, CampaignSettings settings)
        {
            CampaignResearch.CompleteAll(state, settings.ResearchProjects, settings.TechnologyRules);
            return "Toutes les recherches et tous les entraînements sont faits.";
        }

        private static string FinishProjects(CampaignState state, CampaignSettings settings)
        {
            foreach (BaseProject project in state.facility.projects)
            {
                project.hoursRemaining = Math.Min(project.hoursRemaining, 1);
            }
            if (state.alphaSite != null && state.alphaSite.hoursLeft > 1)
            {
                state.alphaSite.hoursLeft = 1; // étape 123
            }
            foreach (ResearchData project in settings.ResearchProjects)
            {
                if (project != null && (project.Id == state.activeResearch || project.Id == state.activeTraining))
                {
                    ResearchProgress progress = CampaignResearch.FindProgress(state, project.Id);
                    if (progress != null)
                    {
                        progress.points = CampaignResearch.GetRequiredPoints(project) - 1;
                    }
                }
            }
            foreach (ProductionOrder order in state.production)
            {
                WorkshopRecipe recipe = settings.TechnologyRules.FindRecipe(order.recipeId);
                if (recipe != null)
                {
                    order.points = CampaignWorkshop.GetRequiredPoints(recipe) - 1;
                }
            }
            return "Chantiers, recherche, entraînement et fabrications se terminent (s'ils ont une salle et de l'énergie).";
        }

        // ------------------------------------------------------------------
        // Soldats
        // ------------------------------------------------------------------

        private static string HealAll(CampaignState state, CampaignSettings settings)
        {
            foreach (SoldierRecord soldier in state.soldiers)
            {
                soldier.fatigueHours = 0;
                if (soldier.status == SoldierStatus.Wounded && !soldier.awakening)
                {
                    soldier.status = SoldierStatus.Active;
                    soldier.woundPoints = 0;
                    soldier.treating = false;
                }
            }
            return "Tout le monde est guéri et reposé (les séquelles restent).";
        }

        private static string WoundOne(CampaignState state, CampaignSettings settings)
        {
            SoldierRecord soldier = FindAvailable(state);
            if (soldier == null)
            {
                return "Aucun soldat disponible.";
            }
            CampaignMedical.ApplyWound(soldier, WoundHealth, settings.MedicalRules);
            return $"{soldier.FullName} est à l'infirmerie.";
        }

        private static string TireSquad(CampaignState state, CampaignSettings settings)
        {
            var squad = new List<int>();
            CampaignArmory.GetSquad(state, squad);
            foreach (int id in squad)
            {
                state.FindSoldier(id).fatigueHours = ExhaustedDays * BaseConstruction.HoursPerDay;
            }
            return "Toute l'équipe est épuisée.";
        }

        private static string GiveTrauma(CampaignState state, CampaignSettings settings)
        {
            SoldierRecord soldier = state.soldiers.Find(candidate => candidate.IsAvailable && candidate.trauma == SoldierTrauma.None);
            if (soldier == null)
            {
                return "Aucun soldat disponible sans séquelle.";
            }
            soldier.trauma = (SoldierTrauma)SharedRandom.Next(1, TraumaEffects.Count + 1);
            return $"{soldier.FullName} garde une séquelle : voir sa fiche.";
        }

        /// <summary>Le Prométhée (étape 164) : l'étape suivante est terminée aussitôt.</summary>
        private static string BuildPrometheus(CampaignState state, CampaignSettings settings)
        {
            int stage = CampaignPrometheus.GetStage(state) + 1;
            if (stage > CampaignPrometheus.Stages)
            {
                return "Le Prométhée est déjà armé.";
            }
            CampaignPrometheus.TakeEngine(state);
            CampaignPrometheus.Build(state, stage, settings.StoryRules.Prometheus);
            return CampaignPrometheus.GetStageName(stage) + ", terminé.";
        }

        /// <summary>Premier clic : l'adresse, comme après la dernière dalle. Second clic : l'E2PZ, comme après la mission.</summary>
        private static string AdvanceOutpost(CampaignState state, CampaignSettings settings)
        {
            OutpostRules rules = settings.StoryRules.Outpost;
            OutpostState outpost = CampaignOutpost.Ensure(state);
            if (rules == null || outpost.recovered)
            {
                return "L'E2PZ est déjà à la base.";
            }
            if (outpost.IsFound)
            {
                CampaignOutpost.Recover(state, rules);
                return "E2PZ rapporté : fermez cette fenêtre pour choisir.";
            }
            CampaignOutpost.Find(state, rules, settings.DiscoveryRules);
            return "Avant-poste trouvé : " + outpost.address.designation;
        }

        /// <summary>Un vol, puis l'enquête terminée, puis la base suivante : quatre clics mènent au quartier général.</summary>
        private static string AdvanceTrust(CampaignState state, CampaignSettings settings)
        {
            TrustRules rules = settings.StoryRules.Trust;
            TrustState trust = CampaignTrust.Ensure(state);
            if (rules == null || trust.defeated)
            {
                return "Le Trust n'existe plus.";
            }
            if (trust.strikes == 0)
            {
                CampaignTrust.Strike(state, rules, settings.TechnologyRules);
                return "Le Trust a frappé.";
            }
            if (trust.IsFound)
            {
                trust.cellsDestroyed++; // comme si cette cellule était tombée
            }
            CampaignTrust.Find(state, rules, settings.DiscoveryRules);
            return (CampaignTrust.IsHeadquarters(state, rules) ? "Quartier général trouvé : " : "Cellule trouvée : ") + trust.address.designation;
        }

        private static string AwardMedal(CampaignState state, CampaignSettings settings)
        {
            foreach (MedalType type in CampaignMedals.ByRarity)
            {
                SoldierRecord soldier = state.soldiers.Find(candidate => candidate.IsInService && !CampaignMedals.Has(candidate, type)
                    && !state.storyNews.Exists(news => CampaignMedals.IsNews(news) && news.chapter == (int)type));
                if (soldier != null)
                {
                    CampaignMedals.Announce(state, soldier, type);
                    return $"{CampaignMedals.GetName(type)} pour {soldier.FullName}.";
                }
            }
            return "Tous les soldats ont toutes les décorations.";
        }

        private static string PromoteAll(CampaignState state, CampaignSettings settings)
        {
            ProgressionRules rules = settings.ProgressionRules;
            foreach (SoldierRecord soldier in state.soldiers)
            {
                if (soldier.IsAlive && soldier.rank < rules.MaxRank)
                {
                    CampaignProgression.GrantExperience(soldier, Math.Max(1, rules.Thresholds[soldier.rank] - soldier.xp), rules);
                }
            }
            return "Un grade de plus pour tous : leurs compétences sont à choisir dans PERSONNEL.";
        }

        private static string BondPair(CampaignState state, CampaignSettings settings)
        {
            var squad = new List<int>();
            CampaignArmory.GetSquad(state, squad);
            BondRules rules = settings.StoryRules.Bonds;
            if (squad.Count < 2 || rules == null)
            {
                return "Il faut deux soldats dans l'équipe.";
            }
            CampaignBonds.AddShared(state, squad.GetRange(0, 2), rules.Levels[0].points, rules);
            return $"{state.FindSoldier(squad[0]).ShortName} et {state.FindSoldier(squad[1]).ShortName} ont fait beaucoup de missions ensemble.";
        }

        private static string GiveGene(CampaignState state, CampaignSettings settings)
        {
            foreach (SoldierRecord soldier in state.soldiers)
            {
                if (CampaignAncients.CanCarry(soldier))
                {
                    soldier.gene = AncientGeneStatus.Carrier;
                }
            }
            state.ancientGeneFound = true;
            return "Tous les humains portent le gène. Son bouton demande la recherche « Gène des Anciens » (ou « Toutes les recherches »).";
        }

        private static string CaptureSoldier(CampaignState state, CampaignSettings settings)
        {
            SoldierRecord soldier = FindAvailable(state);
            CaptivityRules rules = settings.StoryRules.Captivity;
            if (soldier == null || rules == null)
            {
                return "Aucun soldat disponible.";
            }
            CampaignCaptivity.Capture(state, soldier, rules);
            state.captives[state.captives.Count - 1].hoursToTrace = 1;
            return $"{soldier.FullName} est aux mains de l'ennemi ; sa trace est déjà retrouvée.";
        }

        private static string GivePrisoner(CampaignState state, CampaignSettings settings)
        {
            EnemyTypeData officer = settings.EnemyForces != null ? settings.EnemyForces.Find("officier") : null;
            state.enemyPrisoners ??= new List<EnemyPrisoner>();
            state.enemyPrisoners.Insert(0, new EnemyPrisoner { typeKey = "officier", typeName = officer != null ? officer.DisplayName : "Officier jaffa", hoursLeft = 1 });
            return "Un officier a parlé : la nouvelle arrive (il faut un poste de sécurité avec de l'énergie).";
        }

        private static string DefeatAll(CampaignState state, CampaignSettings settings)
        {
            state.defeatedEnemies ??= new List<DefeatedEnemy>();
            if (settings.EnemyForces != null)
            {
                foreach (EnemyTypeData type in settings.EnemyForces.GetAllTypes())
                {
                    DefeatedEnemy.Add(state.defeatedEnemies, type.Key, 1);
                }
            }
            return "Un ennemi vaincu de chaque type : JOURNAL, onglet ENNEMIS.";
        }

        private static SoldierRecord FindAvailable(CampaignState state) => state.soldiers.Find(soldier => soldier.IsAvailable);

        // ------------------------------------------------------------------
        // Événements
        // ------------------------------------------------------------------

        private static string CallForHelp(CampaignState state, CampaignSettings settings, bool raid)
        {
            if (CampaignDistress.IsActive(state))
            {
                return "Un appel à l'aide attend déjà une réponse.";
            }
            CampaignDistress.StartCall(state, settings.StoryRules.Distress, settings.DiscoveryRules);
            state.distress.raid = raid;
            return raid ? "Un village doit être évacué." : "Un village demande de l'aide.";
        }

        private static string SightShip(CampaignState state, CampaignSettings settings)
        {
            if (state.ship != null && state.ship.IsActive)
            {
                return "Un vaisseau est déjà en orbite.";
            }
            CampaignShips.Sight(state, settings.StoryRules.Ships, settings.DiscoveryRules);
            return "Un ha'tak s'est arrêté.";
        }

        private static string SightScout(CampaignState state, CampaignSettings settings)
        {
            if (settings.StoryRules.Airspace == null)
            {
                return "Les éclaireurs sont désactivés (Campaign Settings : Enemy Scouts).";
            }
            AirspaceState airspace = CampaignAirspace.Ensure(state);
            while (airspace.fighters.Count < 2)
            {
                CampaignAirspace.AddFighter(state);
            }
            airspace.fighters.ForEach(fighter => fighter.repairHours = 0);
            if (airspace.scoutPending)
            {
                return "Un al'kesh est déjà là : les F-302 sont prêts (liste À FAIRE).";
            }
            CampaignAirspace.Sight(state, settings.StoryRules.Airspace);
            if (CampaignOutpost.FireDrones(state, settings.StoryRules, settings.DiscoveryRules)) // étape 147
            {
                return "Un al'kesh est arrivé : les drones des Anciens l'ont abattu.";
            }
            return "Un al'kesh arrive, et les F-302 sont prêts.";
        }

        /// <summary>Étape 174 : l'al'kesh arrive et personne ne peut décoller ; un F-302 fini ou réparé avant son départ pourra l'attaquer.</summary>
        private static string SightScoutAlone(CampaignState state, CampaignSettings settings)
        {
            AirspaceRules rules = settings.StoryRules.Airspace;
            if (rules == null)
            {
                return "Les éclaireurs sont désactivés (Campaign Settings : Enemy Scouts).";
            }
            AirspaceState airspace = CampaignAirspace.Ensure(state);
            foreach (FighterRecord fighter in airspace.fighters)
            {
                fighter.repairHours = Math.Max(fighter.repairHours, ShortRepairDays * BaseConstruction.HoursPerDay);
            }
            if (!airspace.scoutPending)
            {
                CampaignAirspace.Sight(state, rules);
            }
            return airspace.fighters.Count > 0 ? $"Un al'kesh est là ; nos F-302 sont en réparation pour {ShortRepairDays} jours."
                : "Un al'kesh est là : construisez un F-302 à l'atelier avant son départ.";
        }

        private static string InvadeWorld(CampaignState state, CampaignSettings settings)
        {
            if (state.replicators != null && state.replicators.IsActive)
            {
                return "Un monde est déjà envahi.";
            }
            CampaignReplicators.Invade(state, settings.StoryRules.Replicators, settings.DiscoveryRules);
            return "Un monde est envahi par les Réplicateurs.";
        }

        private static string SendAshrak(CampaignState state, CampaignSettings settings)
        {
            AshrakHunt hunt = state.ashrak ??= new AshrakHunt();
            if (!hunt.active)
            {
                hunt.beaten = Math.Min(hunt.beaten, Math.Max(0, settings.StoryRules.Ashrak.MaxHunters - 1));
                hunt.hoursToNext = 1;
                CampaignAshrak.Progress(state, 1, settings.StoryRules);
            }
            hunt.quietMissions = CertainAshrakMissions;
            return "L'Ashrak viendra à la prochaine mission ordinaire.";
        }

        private static string PrepareOperation(CampaignState state, CampaignSettings settings)
        {
            if (state.operation != null && state.operation.Exists)
            {
                return "Une opération ennemie est déjà connue.";
            }
            CampaignOperations.Prepare(state, settings.StoryRules.Operations, settings.DiscoveryRules, SharedRandom);
            return "L'ennemi prépare une opération.";
        }

        private static string AskDecision(CampaignState state, CampaignSettings settings)
        {
            state.decisions ??= new DecisionState();
            state.decisions.hoursLeft = 1;
            return "Une décision arrive (sauf si la base est menacée).";
        }

        private static string BeginTrail(CampaignState state, CampaignSettings settings)
        {
            if (state.trail != null && state.trail.Exists)
            {
                return "Une piste est déjà suivie.";
            }
            TrailData[] trails = settings.Trails;
            if (trails == null || trails.Length == 0)
            {
                return "Aucune piste dans les réglages.";
            }
            CampaignTrails.Begin(state, trails[SharedRandom.Next(trails.Length)], settings.DiscoveryRules, SharedRandom);
            return "Une piste commence : son adresse est dans la fenêtre de la porte.";
        }

        private static string OfferBreakthrough(CampaignState state, CampaignSettings settings)
        {
            return CampaignInsights.TryOffer(state, settings.TechnologyRules, SharedRandom, true) ? "Le laboratoire a une idée."
                : "Aucune percée possible : une autre attend, ou les recherches demandées manquent.";
        }

        private static string OpenTrade(CampaignState state, CampaignSettings settings)
        {
            state.trade ??= new TradeState();
            if (!state.trade.open)
            {
                state.trade.open = true;
                state.storyNews ??= new List<StoryNews>();
                state.storyNews.Add(new StoryNews { type = StoryNewsType.Trade });
            }
            CampaignTrade.Renew(state, settings.StoryRules.Trade, SharedRandom);
            return "Le comptoir est ouvert, avec de nouvelles offres.";
        }

                /// <summary>Envoie deux soldats en expédition s'il n'y en a pas, et les fait tomber dans une embuscade une heure plus tard.</summary>
        private static string AmbushExpedition(CampaignState state, CampaignSettings settings)
        {
            ExpeditionRules rules = settings.StoryRules.Expedition;
            if (rules == null)
            {
                return "Les expéditions sont coupées dans CampaignSettings.";
            }
            state.expedition ??= new ExpeditionState();
            if (!CampaignExpedition.IsActive(state))
            {
                state.expedition.open = true;
                CampaignExpedition.FillOffers(state, rules, new System.Random());
                List<int> team = state.soldiers.FindAll(soldier => soldier.IsAvailable).ConvertAll(soldier => soldier.id);
                if (state.expedition.offers.Count == 0 || team.Count < rules.TeamSize)
                {
                    return "Il faut deux soldats disponibles.";
                }
                ExpeditionCheck check = CampaignExpedition.TryLaunch(state, state.expedition.offers[0], team.GetRange(0, rules.TeamSize), rules);
                if (check != ExpeditionCheck.Ok)
                {
                    return CampaignExpedition.FormatCheck(check, rules);
                }
            }
            state.expedition.hoursLeft = 1;
            state.expedition.risk = 100;
            return "L'expédition tombe dans une embuscade dans une heure.";
        }

        private static string AttackBase(CampaignState state, CampaignSettings settings)
        {
            state.baseAttack ??= new BaseAttackState();
            state.baseAttack.hoursLeft = 1;
            state.baseAttack.replicators = false;
            return "L'attaque commence dans une heure (il faut trois soldats disponibles et aucune expédition).";
        }

        /// <summary>L'essaim attaque la base (étape 129).</summary>
        private static string SendSwarm(CampaignState state, CampaignSettings settings)
        {
            state.replicators ??= new ReplicatorThreat();
            state.replicators.swarm = Math.Max(2, state.replicators.swarm);
            string text = AttackBase(state, settings);
            state.baseAttack.replicators = true;
            return text;
        }

        /// <summary>Comme après une défense de la base perdue, sans la jouer (étape 123).</summary>
        private static string LoseBase(CampaignState state, CampaignSettings settings)
        {
            if (CampaignExpedition.IsActive(state))
            {
                return "Attendez le retour de l'expédition.";
            }
            state.alphaSite ??= new AlphaSiteState();
            state.baseAttack ??= new BaseAttackState();
            state.baseAttack.replicators = false;
            state.alphaSite.built = true;
            state.alphaSite.hoursLeft = 0;
            return CampaignAlphaSite.TryEvacuate(state, settings.StoryRules) ? "La base est tombée ; le personnel est sur le Site Alpha." : "Site Alpha désactivé dans CampaignSettings.";
        }
    }
}
