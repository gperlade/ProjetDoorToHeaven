using System;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Maps;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;

namespace DoorToHeaven.Campaign
{
    /// <summary>Expérience de l'équipe d'une simulation.</summary>
    public enum SimulationSquad { Recruits, Seasoned, Veterans, Elite }

    /// <summary>Adversaires particuliers : canon, tireur d'élite, prêtre, Ashrak, planeur…</summary>
    public enum SimulationFoes { Chance, None, All }

    /// <summary>Appui de l'équipe : le M.A.L.P. armé prend une place, le F-302 vient une fois.</summary>
    public enum SimulationSupport { None, Vehicle, Fighter, Both }

    /// <summary>Choix d'une simulation d'entraînement (étape 155). Un choix vide est tiré au sort au départ.</summary>
    public sealed class SimulationSetup
    {
        public const int MinSoldiers = 2;
        public const int MaxSoldiers = 6;

        public MissionType? Type;
        public MissionSetting Setting; // Address : au hasard
        public int Threat = 2;
        public TimeOfDay? Time;
        public MissionCondition? Condition = MissionCondition.None;
        public int Soldiers = 4;
        public SimulationSquad Squad = SimulationSquad.Seasoned;
        public SimulationFoes Foes;
        public SimulationSupport Support;

        public bool HasVehicle => Support == SimulationSupport.Vehicle || Support == SimulationSupport.Both;
        public bool HasFighter => Support == SimulationSupport.Fighter || Support == SimulationSupport.Both;

        public SimulationSetup Clone() => (SimulationSetup)MemberwiseClone();
    }

    /// <summary>
    /// Simulation d'entraînement (étape 155, comme le mode Escarmouche de XCOM 2) : une mission libre lancée du menu principal, sans campagne à
    /// gérer. L'équipe est créée pour l'occasion, dans une partie temporaire qui n'est jamais écrite sur le disque.
    /// </summary>
    public static class TrainingSimulation
    {
        /// <summary>Nom affiché à la place de l'adresse.</summary>
        public const string Destination = "SIMULATION";

        /// <summary>Missions proposées. Pas l'embuscade ni la reconquête : elles n'ont de sens que dans une campagne.</summary>
        public static readonly MissionType[] Types =
        {
            MissionType.Elimination, MissionType.Recovery, MissionType.Rescue, MissionType.Sabotage, MissionType.Capture, MissionType.Study,
            MissionType.Escort, MissionType.Defense, MissionType.Evacuation, MissionType.BaseDefense
        };

        /// <summary>Conditions proposées. Pas le convoi de ravitaillement : il ne rapporte que des matériaux.</summary>
        public static readonly MissionCondition[] Conditions =
        {
            MissionCondition.Rain, MissionCondition.Fog, MissionCondition.Sandstorm, MissionCondition.Blizzard, MissionCondition.LowGravity,
            MissionCondition.SolarFlare, MissionCondition.AmmoDepot, MissionCondition.Garrison
        };

        /// <summary>Niveau où viennent le canon, le tireur d'élite, le planeur et l'infiltré.</summary>
        private const int FullFoesThreat = 3;

        private static readonly string[] ClassOrder = { "Class_Soldat", "Class_Scientifique", "Class_Archeologue", "Class_Jaffa", "Class_Soldat", "Class_Jaffa" };
        private static readonly int[] Ranks = { 0, 2, 4, int.MaxValue };
        private static readonly string[] Landscapes = { "Forêt tempérée.", "Désert de sable.", "Toundra glacée.", "Plateau volcanique." };

        /// <summary>Derniers choix : la fenêtre les reprend.</summary>
        public static SimulationSetup Last = new SimulationSetup();

        /// <summary>Résultat de la simulation qui vient de finir, pour le menu principal (vide : aucune).</summary>
        public static string LastResult = string.Empty;
        /// <summary>« 6 ennemis sur 8 hors de combat, aucune perte. », pour la fin de la mission.</summary>
        public static string LastToll = string.Empty;

        // ------------------------------------------------------------------
        // Choix
        // ------------------------------------------------------------------

        /// <summary>Faux si cette mission n'existe pas dans ce décor : le vaisseau et les Réplicateurs n'en ont que quelques-unes.</summary>
        public static bool IsPossible(MissionType type, MissionSetting setting)
        {
            switch (setting)
            {
                case MissionSetting.Ship:
                    return type == MissionType.Elimination || type == MissionType.Recovery || type == MissionType.Rescue || type == MissionType.Sabotage
                        || type == MissionType.Capture;
                case MissionSetting.Replicators:
                    return type == MissionType.Elimination || type == MissionType.Sabotage;
                case MissionSetting.Mine:
                case MissionSetting.Pyramid:
                case MissionSetting.Fortress:
                case MissionSetting.Village:
                    return !MissionTypeRules.IsVillageCall(type) && type != MissionType.BaseDefense; // ces missions ont leur propre lieu
                default:
                    return true;
            }
        }

        /// <summary>Mission suivante (step : 1 ou -1) parmi celles possibles dans le décor ; null, « au hasard », fait partie du tour.</summary>
        public static MissionType? GetNextType(MissionType? current, MissionSetting setting, int step)
        {
            int count = Types.Length + 1; // 0 : au hasard
            int index = current.HasValue ? Array.IndexOf(Types, current.Value) + 1 : 0;
            for (int i = 0; i < count; i++)
            {
                index = (index + step + count) % count;
                if (index == 0 || IsPossible(Types[index - 1], setting))
                {
                    break;
                }
            }
            return index == 0 ? (MissionType?)null : Types[index - 1];
        }

        /// <summary>Une mission impossible dans le décor choisi redevient « au hasard ».</summary>
        public static void Normalize(SimulationSetup setup)
        {
            if (setup.Type.HasValue && !IsPossible(setup.Type.Value, setup.Setting))
            {
                setup.Type = null;
            }
            setup.Threat = EnemyForceRules.ClampLevel(setup.Threat);
            setup.Soldiers = Math.Clamp(setup.Soldiers, SimulationSetup.MinSoldiers, SimulationSetup.MaxSoldiers);
        }

        /// <summary>
        /// Exercice du jour : le même toute la journée, un autre demain. Tout est choisi, sauf la carte exacte, qui vient aussi de la date.
        /// </summary>
        public static SimulationSetup CreateForDay(DateTime day, out int seed)
        {
            var random = new MapRandom(unchecked(day.Year * 10000 + day.Month * 100 + day.Day) * 31 + 7);
            var setup = new SimulationSetup { Setting = (MissionSetting)random.Next(0, Enum.GetValues(typeof(MissionSetting)).Length) };
            var possible = new List<MissionType>();
            foreach (MissionType type in Types)
            {
                if (IsPossible(type, setup.Setting))
                {
                    possible.Add(type);
                }
            }
            setup.Type = possible[random.Next(0, possible.Count)];
            setup.Threat = random.Next(EnemyForceRules.MinLevel, EnemyForceRules.MaxLevel + 1);
            setup.Squad = (SimulationSquad)Math.Min(3, (setup.Threat - 1) / 2);
            setup.Soldiers = 4 + random.Next(0, 3);
            setup.Condition = null;
            setup.Support = (SimulationSupport)random.Next(0, 4);
            seed = random.Next(1, int.MaxValue);
            return setup;
        }

        /// <summary>Tout au hasard, sauf que l'équipe est à la hauteur des ennemis.</summary>
        public static SimulationSetup CreateRandom(System.Random random)
        {
            return CreateForDay(DateTime.MinValue.AddDays(random.Next(1, 3000000)), out _);
        }

        // ------------------------------------------------------------------
        // Départ
        // ------------------------------------------------------------------

        /// <summary>Lance la simulation : la partie temporaire devient la partie en cours. Il reste à charger la scène de mission.</summary>
        public static void Begin(SimulationSetup setup, CampaignSettings settings, int seed)
        {
            Normalize(setup);
            CampaignState state = CreateState(setup, settings, seed);
            var squad = new List<int>();
            foreach (SoldierRecord soldier in state.soldiers)
            {
                squad.Add(soldier.id);
            }
            LastResult = string.Empty;
            CampaignSession.Begin(state);
            CampaignSession.BeginMission(squad, Destination, settings.MissionScene, CreatePlan(setup, settings, state, squad, seed));
        }

        internal static MissionPlan CreatePlan(SimulationSetup setup, CampaignSettings settings, CampaignState state, IReadOnlyList<int> squad, int seed)
        {
            seed = seed != 0 ? seed : 1;
            var random = new MapRandom(unchecked(seed * 131 + 19));
            var possible = new List<MissionType>();
            foreach (MissionType type in Types)
            {
                if (type != MissionType.BaseDefense && IsPossible(type, setup.Setting)) // la base n'est jamais attaquée par hasard
                {
                    possible.Add(type);
                }
            }
            MissionType drawn = possible[random.Next(0, possible.Count)];
            bool all = setup.Foes == SimulationFoes.All;
            var mission = new CustomMission
            {
                Type = setup.Type ?? drawn, Threat = setup.Threat, Setting = setup.Setting, Time = setup.Time, Condition = setup.Condition,
                Cannon = all, Lookout = all, Infiltrator = all, Priest = all, Sniper = all, Ashrak = all, Glider = all, Rings = all
            };
            // Niveau demandé avant tout : ce qui n'existe pas encore à ce niveau ne vient pas.
            if (all && setup.Threat < FullFoesThreat)
            {
                mission.Cannon = mission.Infiltrator = mission.Sniper = mission.Glider = false;
            }
            mission.Priest &= setup.Threat >= PriestRules.MinLevel;

            MissionPlan old = MissionPlanner.CreatePlanFromDescription(Landscapes[random.Next(0, Landscapes.Length)], false, seed, mission.Type.Value);
            old.threatLevel = setup.Threat;
            old.securityPost = true;
            DifficultyLevel difficulty = settings.GetDifficulty(CampaignDifficulty.Veteran);
            old.enemyAimBonus = difficulty.enemyAim;
            old.enemyHealthBonus = difficulty.enemyHealth;
            old.upperFloors = settings.UpperFloorShare;
            old.envoy = Objectives.EscortRules.Draw(seed, false);
            MissionPlan plan = mission.CreatePlan(settings, Landscapes[random.Next(0, Landscapes.Length)], old, seed);
            if (setup.Foes == SimulationFoes.None)
            {
                plan.cannons = plan.infiltrators = 0;
                plan.lookout = plan.priest = plan.sniper = plan.ashrak = false;
            }
            plan.ashrakTargetId = plan.ashrak ? CampaignAshrak.ChooseTarget(state, squad) : 0;
            plan.vehicle = setup.HasVehicle;
            plan.airSupport = setup.HasFighter && settings.StoryRules.Airspace != null ? settings.StoryRules.Airspace.SupportDamage : 0;
            return plan;
        }

        /// <summary>Partie temporaire : l'équipe, son grade, ses compétences et son équipement.</summary>
        internal static CampaignState CreateState(SimulationSetup setup, CampaignSettings settings, int seed)
        {
            var random = new System.Random(seed);
            CampaignState state = CampaignRules.CreateNew(settings, random);
            state.simulation = true;
            state.soldiers.Clear();
            state.armoryInitialized = true; // stock de départ : remplacé par celui de ce niveau
            state.armory.Clear();
            state.squadSlots.Clear();
            var taken = new HashSet<string>();
            int count = Math.Max(1, setup.HasVehicle ? setup.Soldiers - 1 : setup.Soldiers); // le M.A.L.P. prend une place
            for (int i = 0; i < count; i++)
            {
                SoldierClassData data = settings.FindClass(ClassOrder[i % ClassOrder.Length]);
                SoldierIdentity identity = SoldierNames.Generate(random, taken, data != null ? data.Origin : SoldierOrigin.Earth);
                taken.Add(identity.Name);
                SoldierRecord soldier = CampaignRules.AddSoldier(state, identity.Name, ClassOrder[i % ClassOrder.Length], identity.Nationality, identity.FormerGod);
                Train(soldier, Ranks[(int)setup.Squad], settings.ProgressionRules, random);
            }
            Equip(state, setup.Squad, settings);
            if (setup.HasVehicle)
            {
                CampaignVehicles.Build(state);
            }
            if (setup.Squad == SimulationSquad.Elite)
            {
                CampaignResearch.CompleteAll(state, settings.ResearchProjects, settings.TechnologyRules);
            }
            return state;
        }

        private static void Train(SoldierRecord soldier, int rank, ProgressionRules rules, System.Random random)
        {
            rank = Math.Min(rank, rules.MaxRank);
            if (rank > 0)
            {
                CampaignProgression.GrantExperience(soldier, rules.Thresholds[rank - 1], rules);
            }
            var options = new List<SkillTreeNode>();
            while (CampaignProgression.TryGetChoiceOptions(soldier, rules, options)
                && CampaignProgression.TryChooseNode(soldier, options[random.Next(options.Count)].id, rules))
            {
            }
        }

        /// <summary>Équipement selon le niveau : tout vient d'un stock rempli pour l'occasion, distribué comme « MEILLEUR ÉQUIPEMENT ».</summary>
        private static void Equip(CampaignState state, SimulationSquad level, CampaignSettings settings)
        {
            ArmoryRules rules = settings.ArmoryRules;
            CampaignArmory.EnsureArmory(state, rules);
            bool sniper = false;
            foreach (SoldierRecord soldier in state.soldiers)
            {
                soldier.armorId = rules.DefaultArmor(soldier.classId) ?? string.Empty;
                soldier.itemId = GetItem(soldier.classId, level, settings.ArmoryCatalog);
                if (level > SimulationSquad.Recruits && soldier.classId == ClassOrder[0])
                {
                    soldier.weaponId = sniper ? "Weapon_SniperRifle" : soldier.weaponId; // le deuxième soldat couvre l'équipe de loin
                    sniper = true;
                }
                state.squadSlots.Add(soldier.id);
            }
            int each = state.soldiers.Count;
            if (level >= SimulationSquad.Seasoned)
            {
                CampaignArmory.AddStock(state, "Armor_TriniumVest", each);
            }
            if (level >= SimulationSquad.Veterans)
            {
                foreach (ArmoryCatalog.WeaponEntry entry in settings.ArmoryCatalog.Weapons)
                {
                    if (entry.weapon != null && entry.weapon.name.StartsWith("Weapon_Naquadah", StringComparison.Ordinal))
                    {
                        CampaignArmory.AddStock(state, entry.weapon.name, each);
                    }
                }
            }
            if (level == SimulationSquad.Elite)
            {
                CampaignArmory.AddStock(state, "Armor_Reinforced", each);
                foreach (ArmoryCatalog.ItemEntry entry in settings.ArmoryCatalog.Items)
                {
                    if (entry.item is Combat.WeaponModuleData)
                    {
                        CampaignArmory.AddStock(state, entry.item.name, 1);
                    }
                }
            }
            CampaignSquadSetup.EquipBest(state, rules, true, out _);
        }

        private static string GetItem(string classId, SimulationSquad level, ArmoryCatalog catalog)
        {
            string wanted = level == SimulationSquad.Recruits ? string.Empty
                : classId == ClassOrder[1] ? "Device_Medkit"
                : classId == ClassOrder[2] ? "Device_Smoke"
                : level >= SimulationSquad.Veterans ? "Grenade_Naquadah" : string.Empty;
            return catalog.FindItem(wanted) != null ? wanted : ArmoryCatalog.GetId(catalog.StartingItem);
        }

        // ------------------------------------------------------------------
        // Fin et textes
        // ------------------------------------------------------------------

        /// <summary>Fin de la simulation : son résultat attend au menu principal.</summary>
        public static void Finish(bool victory, int turns, int beaten, int enemies, int lost)
        {
            LastResult = FormatResult(victory, turns, beaten, enemies, lost);
            LastToll = FormatToll(beaten, enemies, lost);
        }

        /// <summary>« Victoire en 14 tours : 6 ennemis sur 8 mis hors de combat, aucune perte. »</summary>
        public static string FormatResult(bool victory, int turns, int beaten, int enemies, int lost)
        {
            return $"{(victory ? "Victoire" : "Échec")} en {turns} tour{(turns > 1 ? "s" : string.Empty)} : " + FormatToll(beaten, enemies, lost);
        }

        private static string FormatToll(int beaten, int enemies, int lost)
        {
            string losses = lost == 0 ? "aucune perte" : lost == 1 ? "un soldat perdu" : $"{lost} soldats perdus";
            return $"{beaten} ennemi{(beaten > 1 ? "s" : string.Empty)} sur {enemies} hors de combat, {losses}.";
        }

        /// <summary>Explication des choix, à droite de la fenêtre. dayName : « 27 décembre 2026 » pour l'exercice du jour.</summary>
        public static string Describe(SimulationSetup setup, string dayName = "")
        {
            var text = new System.Text.StringBuilder();
            if (!string.IsNullOrEmpty(dayName))
            {
                AddTitle(text, "EXERCICE DU " + dayName.ToUpperInvariant());
                text.Append("Le même toute la journée. Un autre demain.\n\n");
            }
            AddTitle(text, "MISSION");
            text.Append(setup.Type.HasValue ? MissionTypeRules.GetBriefing(setup.Type.Value) : "Découverte au départ, parmi celles possibles dans ce décor.").Append("\n\n");
            if (setup.Condition.HasValue && setup.Condition.Value != MissionCondition.None)
            {
                string condition = MissionConditionRules.Format(setup.Condition.Value);
                text.Append(condition).Append(". Absente si ce lieu ne s'y prête pas.\n\n");
            }
            AddTitle(text, "ENNEMIS");
            text.Append(setup.Threat <= 2 ? "Quelques patrouilles de Jaffas." : setup.Threat <= 5 ? "Des groupes plus nombreux, avec des officiers et des gardes d'élite."
                : "Les meilleures troupes des Goa'uld, dont les super-soldats.").Append('\n');
            text.Append(setup.Foes == SimulationFoes.All ? "Tous les ennemis rares de ce niveau : " + (setup.Threat >= PriestRules.MinLevel ? "canon, tireur d'élite, planeur, prêtre, Ashrak." : setup.Threat >= FullFoesThreat ? "canon, tireur d'élite, planeur, Ashrak." : "guetteur, Ashrak.")
                : setup.Foes == SimulationFoes.None ? "Aucun ennemi rare." : "Un canon, un tireur d'élite ou un prêtre peuvent s'y trouver.").Append("\n\n");
            AddTitle(text, "ÉQUIPE");
            text.Append(FormatClasses(setup)).Append(".\n").Append(GetSquadDescription(setup.Squad));
            if (setup.HasFighter)
            {
                text.Append("\nUn F-302 peut tirer une fois, sauf à bord d'un vaisseau ou dans la base.");
            }
            return text.ToString();
        }

        private static void AddTitle(System.Text.StringBuilder text, string title) => text.Append("<b><color=#FFD673>").Append(title).Append("</color></b>\n");

        /// <summary>« 2 Soldats, Scientifique, Archéologue, Jaffa, M.A.L.P. armé ».</summary>
        private static string FormatClasses(SimulationSetup setup)
        {
            string[] names = { "Soldat", "Scientifique", "Archéologue", "Jaffa" };
            var counts = new int[names.Length];
            for (int i = 0; i < Math.Max(1, setup.HasVehicle ? setup.Soldiers - 1 : setup.Soldiers); i++)
            {
                counts[Array.IndexOf(ClassOrder, ClassOrder[i % ClassOrder.Length])]++;
            }
            var parts = new List<string>();
            for (int i = 0; i < names.Length; i++)
            {
                if (counts[i] > 0)
                {
                    parts.Add(counts[i] > 1 ? $"{counts[i]} {names[i]}s" : names[i]);
                }
            }
            if (setup.HasVehicle)
            {
                parts.Add("M.A.L.P. armé");
            }
            return string.Join(", ", parts);
        }

        public static string GetSquadName(SimulationSquad squad)
        {
            switch (squad)
            {
                case SimulationSquad.Recruits: return "recrues";
                case SimulationSquad.Seasoned: return "aguerris";
                case SimulationSquad.Veterans: return "vétérans";
                default: return "élite";
            }
        }

        public static string GetSquadDescription(SimulationSquad squad)
        {
            switch (squad)
            {
                case SimulationSquad.Recruits: return "Aucune compétence, équipement de départ.";
                case SimulationSquad.Seasoned: return "Deux promotions, gilets en trinium.";
                case SimulationSquad.Veterans: return "Quatre promotions et une spécialité, armes au naquadah.";
                default: return "Dernier grade, toutes les recherches, le meilleur équipement.";
            }
        }

        public static string GetFoesName(SimulationFoes foes) => foes == SimulationFoes.None ? "aucun" : foes == SimulationFoes.All ? "tous" : "au hasard";

        public static string GetSupportName(SimulationSupport support)
        {
            switch (support)
            {
                case SimulationSupport.Vehicle: return "M.A.L.P. armé";
                case SimulationSupport.Fighter: return "F-302";
                case SimulationSupport.Both: return "M.A.L.P. et F-302";
                default: return "aucun";
            }
        }
    }
}
