using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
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
            Button openButton, WindowColors colors)
        {
            const float boxWidth = 1600f;
            const float boxHeight = 900f;
            const float sideMargin = 30f;
            const float listWidth = 700f;
            const float contentTop = 176f;
            const float contentHeight = 610f;

            var window = new GameObject("TechnologyPanel", typeof(RectTransform)) { layer = uiLayer };
            var windowRect = (RectTransform)window.transform;
            windowRect.SetParent(root, false);
            CombatTestSceneBuilder.StretchInParent(windowRect, Vector2.zero, Vector2.zero);
            window.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
            RectTransform box = CombatTestSceneBuilder.CreateUiPanel("TechnologyBox", windowRect, uiLayer, new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(boxWidth, boxHeight), colors.Background);

            Text title = CombatTestSceneBuilder.CreateUiText("TechnologyTitle", box, uiLayer, font, 36, FontStyle.Bold, TextAnchor.UpperLeft, "RECHERCHE ET ENTRAÎNEMENT");
            CombatTestSceneBuilder.StretchInParent(title.rectTransform, new Vector2(sideMargin, 0f), new Vector2(-sideMargin, -24f));
            Button close = CombatTestSceneBuilder.CreateUiButton("TechnologyCloseButton", box, uiLayer, font, new Vector2(1f, 1f),
                new Vector2(-24f, -20f), new Vector2(200f, 56f), colors.Secondary, "FERMER", out _, 22);

            // Onglets : même ordre que ResearchBranch.
            string[] tabNames = { "LABORATOIRE", "ENTRAÎNEMENT" };
            var tabs = new Button[tabNames.Length];
            for (int i = 0; i < tabs.Length; i++)
            {
                tabs[i] = CombatTestSceneBuilder.CreateUiButton("TechnologyTab" + i, box, uiLayer, font, new Vector2(0f, 1f),
                    new Vector2(sideMargin + i * 290f, -96f), new Vector2(280f, 60f), colors.Secondary, tabNames[i], out _, 24);
            }

            // Gauche : projets.
            RectTransform listPanel = CombatTestSceneBuilder.CreateUiPanel("TechnologyListPanel", box, uiLayer, new Vector2(0f, 1f),
                new Vector2(sideMargin, -contentTop), new Vector2(listWidth, contentHeight), new Color(1f, 1f, 1f, 0.03f));
            RectTransform content = CampaignScenesBuilder.CreateScrollList("TechnologyScroll", listPanel, uiLayer, new Vector2(8f, 8f), new Vector2(-8f, -8f));
            PersonnelRow row = CampaignScenesBuilder.CreatePersonnelRow("TechnologyRowTemplate", content, uiLayer, font, new Color(0.15f, 0.16f, 0.19f, 0.95f),
                "VOIR", colors.Primary, null, Color.clear, 72f, 21);

            // Droite : projet choisi.
            RectTransform detail = CombatTestSceneBuilder.CreateUiPanel("TechnologyDetailPanel", box, uiLayer, new Vector2(1f, 1f),
                new Vector2(-sideMargin, -contentTop), new Vector2(boxWidth - 2f * sideMargin - listWidth - 20f, contentHeight), new Color(1f, 1f, 1f, 0.03f));
            Text name = CombatTestSceneBuilder.CreateUiText("TechnologyName", detail, uiLayer, font, 32, FontStyle.Bold, TextAnchor.UpperLeft, string.Empty);
            CombatTestSceneBuilder.StretchInParent(name.rectTransform, new Vector2(24f, 0f), new Vector2(-24f, -18f));
            Text details = CombatTestSceneBuilder.CreateUiText("TechnologyDetails", detail, uiLayer, font, 22, FontStyle.Normal, TextAnchor.UpperLeft, string.Empty);
            details.horizontalOverflow = HorizontalWrapMode.Wrap;
            details.lineSpacing = 1.1f;
            CombatTestSceneBuilder.StretchInParent(details.rectTransform, new Vector2(24f, 80f), new Vector2(-24f, -72f));
            Text message = CombatTestSceneBuilder.CreateUiText("TechnologyMessage", detail, uiLayer, font, 21, FontStyle.Bold, TextAnchor.LowerLeft, string.Empty);
            message.horizontalOverflow = HorizontalWrapMode.Wrap;
            CombatTestSceneBuilder.StretchInParent(message.rectTransform, new Vector2(24f, 16f), new Vector2(-24f, 0f));

            // Bas : budget et matériaux, bouton de lancement.
            Text info = CombatTestSceneBuilder.CreateUiText("TechnologyInfo", box, uiLayer, font, 24, FontStyle.Normal, TextAnchor.LowerLeft, string.Empty);
            CombatTestSceneBuilder.StretchInParent(info.rectTransform, new Vector2(sideMargin, 46f), new Vector2(-560f, 0f));
            Button start = CombatTestSceneBuilder.CreateUiButton("TechnologyStartButton", box, uiLayer, font, new Vector2(1f, 0f),
                new Vector2(-sideMargin, 20f), new Vector2(500f, 76f), colors.Primary, "LANCER LA RECHERCHE", out Text startLabel, 28);

            window.SetActive(false);
            TechnologyHud hud = root.gameObject.AddComponent<TechnologyHud>();
            hud.Configure(settings, clock, openButton, window, close, info, tabs, colors.Secondary, colors.Selected);
            hud.ConfigureDetails(content, row, name, details, message, start, startLabel);
            return hud;
        }

        /// <summary>Couleurs communes des fenêtres de la base.</summary>
        internal struct WindowColors
        {
            public Color Background, Primary, Secondary, Selected;
        }
    }
}
