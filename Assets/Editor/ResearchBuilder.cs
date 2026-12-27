using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Skills;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Outil d'éditeur de la recherche et de l'entraînement (étape 46) : crée les projets (Assets/Data/Research, un fichier existant est
    /// gardé), les relie aux réglages de campagne, et construit la fenêtre RECHERCHE ET ENTRAÎNEMENT de la scène Base.
    /// </summary>
    internal static class ResearchBuilder
    {
        private const string LogPrefix = "[ResearchBuilder] ";
        private const string Folder = "Assets/Data/Research";

        // ------------------------------------------------------------------
        // Données
        // ------------------------------------------------------------------

        /// <summary>Projets de départ, ajoutés aux réglages s'ils n'y sont pas encore ; la liste existante et son ordre sont gardés.</summary>
        internal static void EnsureResearch(CampaignSettings settings, SoldierClassData[] classes)
        {
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                AssetDatabase.CreateFolder("Assets/Data", "Research");
            }

            var projects = new List<ResearchData>();
            CreateLaboratoryProjects(projects);
            CreateTrainingPrograms(projects);

            var known = new List<ResearchData>(settings.ResearchProjects ?? Array.Empty<ResearchData>());
            known.RemoveAll(project => project == null);
            int before = known.Count;
            foreach (ResearchData project in projects)
            {
                if (!known.Contains(project))
                {
                    known.Add(project);
                }
            }
            if (known.Count != before || settings.ResearchProjects.Length != known.Count)
            {
                settings.SetResearch(known.ToArray(), Array.Find(classes, candidate => candidate != null && candidate.name == "Class_Scientifique"));
                EditorUtility.SetDirty(settings);
                Debug.Log(LogPrefix + $"{known.Count - before} projet(s) ajouté(s) aux réglages de campagne.");
            }
            // Étape 75 : les Scientifiques et les Archéologues aident les super-ordinateurs, les Jaffas l'entraînement.
            SoldierClassData FindClass(string file) => Array.Find(classes, candidate => candidate != null && candidate.name == file);
            settings.EnsureHelpers(new[] { FindClass("Class_Scientifique"), FindClass("Class_Archeologue") }, FindClass("Class_Jaffa"));
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }

        private static void CreateLaboratoryProjects(List<ResearchData> projects)
        {
            ResearchData naquadah = GetOrCreate("Research_Naquadah", project =>
            {
                project.Configure(ResearchBranch.Laboratory, "Étude du naquadah",
                    "Ce minerai lourd alimente les armes et les vaisseaux des Goa'uld. Comprendre ses propriétés permet de mieux le récupérer sur le terrain.",
                    20000, 4, 0, 5);
                project.ConfigureEffects(new[] { new ResearchEffect(ResearchEffectType.RecoveredMaterials, 25) });
            });
            ResearchData trinium = GetOrCreate("Research_Trinium", project =>
            {
                project.Configure(ResearchBranch.Laboratory, "Étude du trinium",
                    "Un métal cent fois plus résistant que l'acier et très léger. Il faut d'abord apprendre à le fondre et à le tailler.",
                    20000, 0, 4, 5);
            });
            ResearchData ammunition = GetOrCreate("Research_TriniumAmmo", project =>
            {
                project.Configure(ResearchBranch.Laboratory, "Munitions à pointe de trinium",
                    "Des balles dont la pointe traverse les armures jaffa. Tout l'arsenal de la base en est équipé.",
                    45000, 0, 10, 8);
                project.ConfigureConditions(0, null, trinium);
                project.ConfigureEffects(null, new SkillModifier(PerkType.Damage, 1));
            });
            ResearchData drift = GetOrCreate("Research_StellarDrift", project =>
            {
                project.Configure(ResearchBranch.Laboratory, "Dérive stellaire",
                    "Les étoiles ont bougé depuis que les adresses ont été écrites. Un nouveau calcul de leur dérive accélère la recherche de planètes.",
                    30000, 0, 0, 6);
                project.ConfigureEffects(new[] { new ResearchEffect(ResearchEffectType.DiscoverySpeed, 50) });
            });
            ResearchData medicine = GetOrCreate("Research_GoauldMedicine", project =>
            {
                project.Configure(ResearchBranch.Laboratory, "Médecine goa'uld",
                    "Les appareils de guérison des Goa'uld fonctionnent au naquadah. L'infirmerie en adapte le principe pour refermer les plaies.",
                    40000, 6, 0, 7);
                project.ConfigureConditions(0, null, naquadah);
                project.ConfigureEffects(new[] { new ResearchEffect(ResearchEffectType.HealingSpeed, 50) });
            });
            projects.AddRange(new[] { naquadah, trinium, ammunition, drift, medicine });

            // Étape 47 : ce qui ouvre les fabrications de l'atelier, et le générateur amélioré.
            ResearchData staff = GetOrCreate("Research_JaffaStaff", project =>
            {
                project.Configure(ResearchBranch.Laboratory, "Étude de la lance jaffa",
                    "Démonter une lance pour comprendre comment le naquadah liquide y devient une décharge d'énergie.",
                    20000, 0, 0, 5);
                project.ConfigureConditions(0, LoadWeapon("Weapon_JaffaStaff"));
            });
            ResearchData zat = GetOrCreate("Research_Zat", project =>
            {
                project.Configure(ResearchBranch.Laboratory, "Étude du zat'nik'tel",
                    "Cette arme assomme sans tuer. Son principe peut servir à autre chose qu'à un pistolet.",
                    25000, 0, 0, 5);
                project.ConfigureConditions(0, LoadWeapon("Weapon_Zat"));
            });
            ResearchData alloys = GetOrCreate("Research_TriniumAlloys", project =>
            {
                project.Configure(ResearchBranch.Laboratory, "Alliages de trinium",
                    "Mélangé à d'autres métaux, le trinium se plie et se coud : il peut enfin protéger un soldat.",
                    35000, 0, 8, 6);
                project.ConfigureConditions(0, null, trinium);
            });
            ResearchData explosives = GetOrCreate("Research_NaquadahExplosives", project =>
            {
                project.Configure(ResearchBranch.Laboratory, "Explosifs au naquadah",
                    "Le naquadah multiplie la puissance d'une explosion. Il faut apprendre à le doser.",
                    35000, 8, 0, 6);
                project.ConfigureConditions(0, null, naquadah);
            });
            ResearchData weapons = GetOrCreate("Research_NaquadahWeapons", project =>
            {
                project.Configure(ResearchBranch.Laboratory, "Armes au naquadah",
                    "Réunir la technologie terrienne et celle des lances jaffa dans une nouvelle génération d'armes.",
                    60000, 12, 4, 10);
                project.ConfigureConditions(0, null, naquadah, staff);
            });
            ResearchData generator = GetOrCreate("Research_NaquadahGenerator", project =>
            {
                project.Configure(ResearchBranch.Laboratory, "Réacteur au naquadah",
                    "Un cœur au naquadah dans chaque générateur de la base : beaucoup plus d'énergie, sans rien reconstruire.",
                    60000, 12, 0, 8);
                project.ConfigureConditions(0, null, naquadah);
                project.ConfigureEffects(new[] { new ResearchEffect(ResearchEffectType.GeneratorEnergy, 7) });
            });
            // Étape 138 : intercepter les al'kesh.
            ResearchData fighter = GetOrCreate("Research_F302", project =>
            {
                project.Configure(ResearchBranch.Laboratory, "Chasseur F-302",
                    "Un appareil terrien, un moteur de planeur de la mort et une coque en trinium. Il intercepte les al'kesh qui viennent au-dessus de la Terre, et appuie nos équipes en mission.",
                    45000, 6, 6, 8);
                project.ConfigureConditions(0, null, alloys);
            });
            ResearchData superSoldier = GetOrCreate("Research_SuperSoldier", project =>
            {
                project.Configure(ResearchBranch.Laboratory, "Étude du super-soldat",
                    "Le corps et l'armure d'un super-soldat, rapportés à la base. Ils ont forcément un point faible.",
                    75000, 8, 8, 10);
                project.SetRequiredEnemy(AssetDatabase.LoadAssetAtPath<EnemyTypeData>("Assets/Data/Enemies/EnemyType_Kull.asset"));
            });
            // Étape 91 : révèle les porteurs du gène des Anciens.
            ResearchData gene = GetOrCreate("Research_AncientGene", project =>
            {
                project.Configure(ResearchBranch.Laboratory, "Le gène des Anciens",
                    "Quelques humains descendent des Anciens, les bâtisseurs des portes des étoiles. Une analyse de sang dira lesquels de nos soldats ont hérité de leur gène, et de leurs pouvoirs.",
                    60000, 6, 0, 9);
                project.ConfigureConditions(0, null, medicine);
                project.ConfigureEffects(new[] { new ResearchEffect(ResearchEffectType.AncientGene, 1) });
            });
            projects.AddRange(new[] { staff, zat, alloys, explosives, weapons, generator, fighter, superSoldier, gene });
        }

        private static void CreateTrainingPrograms(List<ResearchData> projects)
        {
            ResearchData range = GetOrCreate("Training_Marksmanship", project =>
            {
                project.Configure(ResearchBranch.Training, "Stand de tir",
                    "Exercices de tir quotidiens, dans toutes les positions.",
                    50000, 0, 0, 5);
                project.ConfigureConditions(1, null);
                project.ConfigureEffects(null, new SkillModifier(PerkType.Aim, 3));
            });
            ResearchData debriefing = GetOrCreate("Training_Debriefing", project =>
            {
                project.Configure(ResearchBranch.Training, "Retours d'expérience",
                    "Chaque mission est racontée et analysée devant toutes les équipes : les soldats progressent plus vite.",
                    40000, 0, 0, 4);
                project.ConfigureConditions(1, null);
                project.ConfigureEffects(new[] { new ResearchEffect(ResearchEffectType.Experience, 25) });
            });
            ResearchData five = GetOrCreate("Training_SquadOf5", project =>
            {
                project.Configure(ResearchBranch.Training, "Équipe de 5 soldats",
                    "Manœuvres à cinq : une place de plus dans l'équipe envoyée en mission.",
                    75000, 0, 0, 4);
                project.ConfigureConditions(2, null);
                project.ConfigureEffects(new[] { new ResearchEffect(ResearchEffectType.SquadSize, 1) });
            });
            ResearchData endurance = GetOrCreate("Training_Endurance", project =>
            {
                project.Configure(ResearchBranch.Training, "Parcours du combattant",
                    "Entraînement physique intensif pour tous les soldats.",
                    80000, 0, 0, 7);
                project.ConfigureConditions(2, null);
                project.ConfigureEffects(null, new SkillModifier(PerkType.Health, 1));
            });
            ResearchData six = GetOrCreate("Training_SquadOf6", project =>
            {
                project.Configure(ResearchBranch.Training, "Équipe de 6 soldats",
                    "Deux binômes d'assaut et un binôme d'appui : encore une place de plus dans l'équipe.",
                    125000, 0, 0, 6);
                project.ConfigureConditions(3, null, five);
                project.ConfigureEffects(new[] { new ResearchEffect(ResearchEffectType.SquadSize, 1) });
            });
            ResearchData recruits = GetOrCreate("Training_Recruits", project =>
            {
                project.Configure(ResearchBranch.Training, "Instruction des recrues",
                    "Les vétérans forment les nouveaux avant leur arrivée : une recrue a déjà un grade et une compétence à choisir.",
                    60000, 0, 0, 5);
                project.ConfigureConditions(3, null);
                project.ConfigureEffects(new[] { new ResearchEffect(ResearchEffectType.RecruitRank, 1) });
            });
            projects.AddRange(new[] { range, debriefing, five, endurance, six, recruits });
        }

        private static WeaponData LoadWeapon(string fileName)
        {
            return AssetDatabase.LoadAssetAtPath<WeaponData>("Assets/Data/Weapons/" + fileName + ".asset");
        }

        private static ResearchData GetOrCreate(string fileName, Action<ResearchData> configure)
        {
            string path = Folder + "/" + fileName + ".asset";
            var project = AssetDatabase.LoadAssetAtPath<ResearchData>(path);
            if (project != null)
            {
                return project;
            }
            project = ScriptableObject.CreateInstance<ResearchData>();
            configure(project);
            AssetDatabase.CreateAsset(project, path);
            Debug.Log(LogPrefix + "Projet créé : " + path);
            return project;
        }

        // ------------------------------------------------------------------
        // Fenêtre
        // ------------------------------------------------------------------

        /// <summary>Fenêtre RECHERCHE ET ENTRAÎNEMENT, cachée au départ : onglets, liste des projets à gauche, projet choisi à droite.</summary>
        internal static TechnologyHud BuildWindow(Transform root, int uiLayer, Font font, CampaignSettings settings, BaseClock clock,
            Button openButton, ProjectWindowBuilder.WindowColors colors)
        {
            string[] tabNames = { "LABORATOIRE", "ENTRAÎNEMENT" }; // même ordre que ResearchBranch
            ProjectWindowBuilder.Parts parts = ProjectWindowBuilder.Build(root, uiLayer, font, "Technology", "RECHERCHE ET ENTRAÎNEMENT", "LANCER LA RECHERCHE",
                tabNames, ProjectWindowBuilder.ContentTop, ProjectWindowBuilder.ContentHeight, colors);
            TechnologyHud hud = root.gameObject.AddComponent<TechnologyHud>();
            hud.Configure(settings, clock, openButton, parts.Window, parts.Close, parts.Info, parts.Tabs, colors.Secondary, colors.Selected);
            hud.ConfigureDetails(parts.Content, parts.Row, parts.Name, parts.Details, parts.Message, parts.Start, parts.StartLabel);
            return hud;
        }
    }
}
