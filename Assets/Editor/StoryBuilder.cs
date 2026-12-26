using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using DoorToHeaven.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Outil d'éditeur de l'histoire (étape 48) : crée les chapitres (Assets/Data/Story), leurs adresses de porte et la recherche du
    /// cristal, les ajoute aux réglages (un fichier existant est gardé), et construit le bandeau et le journal de la scène Base.
    /// L'histoire est inventée pour ce jeu : ni personnage ni épisode de la série.
    /// </summary>
    internal static class StoryBuilder
    {
        private const string LogPrefix = "[StoryBuilder] ";
        private const string StoryFolder = "Assets/Data/Story";
        private const string DestinationsFolder = "Assets/Data/Destinations";
        private const string ResearchFolder = "Assets/Data/Research";

        private const string Epilogue = "Montu est mort à bord de son vaisseau amiral, et ses fidèles ont vu qu'un dieu pouvait saigner. "
            + "Privée de maître, sa flotte s'est dispersée. Des guerriers jaffas déposent leurs lances devant notre porte et demandent asile.\n\n"
            + "La Terre ne saura jamais ce qui a failli lui arriver. Mais ici, sous la montagne, on sait qui l'a sauvée.";

        // ------------------------------------------------------------------
        // Données
        // ------------------------------------------------------------------

        internal static void EnsureStory(CampaignSettings settings)
        {
            if (!AssetDatabase.IsValidFolder(StoryFolder))
            {
                AssetDatabase.CreateFolder("Assets/Data", "Story");
            }
            ResearchData crystal = EnsureCrystalResearch(settings);
            if (settings.StoryChapters != null && settings.StoryChapters.Length > 0)
            {
                return; // liste déjà remplie, peut-être modifiée à la main
            }

            var chapters = new List<StoryChapterData>
            {
                Mission("Chapter_1_Rebel", "Le rebelle",
                    "Commandant, un message codé nous est parvenu par la porte. Il vient d'un guerrier jaffa qui ne veut plus servir Montu, "
                    + "un Goa'uld qui se fait passer pour un dieu de la guerre. Il affirme que son maître prépare l'invasion de la Terre, "
                    + "et il connaît une partie de ses plans.\n\n"
                    + "Ses anciens frères d'armes l'ont capturé avant qu'il puisse nous rejoindre. Il est détenu dans un camp, sur G6S-204. "
                    + "Ramenez-le vivant : sans lui, nous avançons à l'aveugle.",
                    "libérer le rebelle jaffa détenu sur G6S-204.", 0,
                    Destination("G6S-204", "Forêt tempérée. Un camp jaffa, où un prisonnier est interrogé.", new[] { 9, 21, 35, 4, 27, 13 }, MissionType.Rescue),
                    1, SiteKind.JaffaCamp, "Class_Jaffa"),
                Research("Chapter_2_Metal", "Le métal des dieux",
                    "Le rebelle a parlé pendant des heures. Montu rassemble une flotte. Ses vaisseaux, ses armes et ses boucliers tirent leur "
                    + "énergie d'un seul métal : le naquadah. Sans lui, rien ne vole.\n\n"
                    + "Nos scientifiques veulent l'étudier. S'ils apprennent à détecter ses émissions, nous saurons d'où partent les convois "
                    + "de l'ennemi. Il leur faut un laboratoire, et un peu de naquadah pris sur les ennemis vaincus.",
                    "terminer la recherche « Étude du naquadah » au laboratoire.", 0, Load<ResearchData>(ResearchFolder, "Research_Naquadah")),
                Mission("Chapter_3_Depot", "Le dépôt",
                    "Les détecteurs fonctionnent. Une planète brille comme un phare : G7M-418. Tout le minerai destiné à la flotte de Montu "
                    + "y est raffiné, et un seul générateur alimente les installations.\n\n"
                    + "Faites-le sauter. L'ennemi perdra des semaines de travail. Attendez-vous à une vraie garnison : Montu sait ce que vaut "
                    + "ce dépôt.",
                    "détruire le générateur du dépôt sur G7M-418.", 3,
                    Destination("G7M-418", "Canyon rocheux. Un dépôt de naquadah gardé par une garnison.", new[] { 16, 38, 7, 24, 11, 32 }, MissionType.Sabotage),
                    3, SiteKind.JaffaCamp, string.Empty),
                Mission("Chapter_4_Archives", "Les archives du temple",
                    "L'explosion a fait plus que ralentir l'ennemi. Dans la panique, ses messagers ont tous composé la même adresse : G2T-957. "
                    + "Le rebelle connaît l'endroit. C'est un temple dédié à Montu, où ses prêtres gardent les plans de la flotte dans "
                    + "un cristal de données.\n\n"
                    + "Prenez ce cristal et rapportez-le par la porte. Les Goa'uld en personne veillent parfois sur de tels lieux.",
                    "rapporter le cristal de données du temple de G2T-957.", 1,
                    Destination("G2T-957", "Désert de sable rouge. Un temple dédié à Montu, encore en service.", new[] { 33, 5, 18, 29, 10, 37 }, MissionType.Recovery),
                    4, SiteKind.Temple, string.Empty),
                Research("Chapter_5_Crystal", "Le cristal",
                    "Le cristal est intact, mais son contenu est protégé. Nos archéologues reconnaissent la langue ; nos scientifiques, "
                    + "la méthode de chiffrement. Ensemble, ils pensent pouvoir l'ouvrir.\n\n"
                    + "Le laboratoire attend vos ordres. Chaque jour compte : là-haut, les chantiers de Montu tournent sans arrêt.",
                    "terminer la recherche « Cristal de données » au laboratoire.", 0, crystal),
                Mission("Chapter_6_Shipyard", "Le chantier naval",
                    "Le cristal a livré son secret : le chantier où la flotte est assemblée se trouve sur G9V-302, une planète glacée. "
                    + "Le générateur qui l'alimente est au sol, à quelques centaines de mètres de la porte.\n\n"
                    + "Montu y a envoyé sa garde d'élite, et des super-soldats en armure noire. Emportez vos meilleures armes. "
                    + "Si vous réussissez, il ne lui restera presque rien.",
                    "détruire le générateur du chantier naval sur G9V-302.", 4,
                    Destination("G9V-302", "Toundra glacée. Le chantier où Montu assemble sa flotte.", new[] { 22, 14, 39, 6, 31, 19 }, MissionType.Sabotage),
                    6, SiteKind.JaffaCamp, string.Empty, "officier", "kull", "elite"),
                Mission("Chapter_7_Montu", "Le dieu de la guerre",
                    "Sa flotte brûle, ses alliés l'abandonnent. Montu s'est replié à bord de son vaisseau amiral, en orbite de G8Z-711, avec ses "
                    + "derniers fidèles. S'il s'enfuit, il recommencera.\n\n"
                    + "Le cristal contenait un dernier secret : l'adresse de la porte qui se trouve à bord. "
                    + "C'est l'occasion d'en finir. Il attend dans la salle du trône. Son bouclier personnel arrête les tirs tant qu'il a de l'énergie, mais pas une lame ni un "
                    + "coup de crosse. Ses super-soldats ne reculeront pas. Choisissez vos meilleurs soldats, commandant : "
                    + "il n'y aura pas de deuxième chance pour la Terre.",
                    "vaincre Montu et sa garde à bord de son vaisseau, en orbite de G8Z-711.", 12,
                    Destination("G8Z-711", "Vaisseau goa'uld en orbite. Le vaisseau amiral de Montu.", new[] { 28, 3, 17, 36, 8, 25 }, MissionType.Elimination),
                    8, SiteKind.GoauldShip, string.Empty, "montu", "kull", "elite")
            };
            settings.SetStory(chapters.ToArray(), Epilogue);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Debug.Log(LogPrefix + $"Histoire ajoutée aux réglages de campagne : {chapters.Count} chapitres.");
        }

        /// <summary>Recherche du chapitre 5, cachée tant que le cristal n'est pas à la base (4 chapitres accomplis).</summary>
        private static ResearchData EnsureCrystalResearch(CampaignSettings settings)
        {
            ResearchData crystal = GetOrCreate<ResearchData>(ResearchFolder, "Research_DataCrystal", asset =>
            {
                asset.Configure(ResearchBranch.Laboratory, "Cristal de données",
                    "Ouvrir le cristal rapporté du temple de Montu, et trouver où sa flotte est construite.", 40000, 4, 0, 7);
                asset.SetRequiredChapters(4);
            });
            var projects = new List<ResearchData>(settings.ResearchProjects);
            if (!projects.Contains(crystal))
            {
                projects.Insert(0, crystal); // en tête de liste : c'est la recherche de l'histoire
                settings.SetResearch(projects.ToArray(), Load<Units.SoldierClassData>("Assets/Data/Classes", "Class_Scientifique"));
                EditorUtility.SetDirty(settings);
            }
            return crystal;
        }

        private static StoryChapterData Mission(string file, string title, string briefing, string goal, int reduction, GateDestination destination,
            int threatLevel, SiteKind site, string captiveClass, params string[] guards)
        {
            return GetOrCreate<StoryChapterData>(StoryFolder, file, asset =>
            {
                asset.Configure(title, briefing, goal, reduction);
                asset.ConfigureMission(destination, threatLevel, site, captiveClass, guards);
            });
        }

        private static StoryChapterData Research(string file, string title, string briefing, string goal, int reduction, ResearchData project)
        {
            return GetOrCreate<StoryChapterData>(StoryFolder, file, asset =>
            {
                asset.Configure(title, briefing, goal, reduction);
                asset.ConfigureResearch(project);
            });
        }

        private static GateDestination Destination(string designation, string description, int[] address, MissionType type)
        {
            return GetOrCreate<GateDestination>(DestinationsFolder, "Destination_" + designation, asset =>
            {
                asset.Configure(designation, description, address, string.Empty);
                asset.SetStoryMission(type);
            });
        }

        private static T Load<T>(string folder, string file) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>($"{folder}/{file}.asset");
            if (asset == null)
            {
                throw new InvalidOperationException($"{folder}/{file}.asset manquant.");
            }
            return asset;
        }

        private static T GetOrCreate<T>(string folder, string file, Action<T> setup) where T : ScriptableObject
        {
            string path = $"{folder}/{file}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
            {
                return asset;
            }
            asset = ScriptableObject.CreateInstance<T>();
            setup(asset);
            AssetDatabase.CreateAsset(asset, path);
            Debug.Log(LogPrefix + "Fichier créé : " + path);
            return asset;
        }

        // ------------------------------------------------------------------
        // Interface de la base
        // ------------------------------------------------------------------

        /// <summary>
        /// Bandeau (sous l'équipe, en haut au milieu) et fenêtre JOURNAL DE LA CAMPAGNE. segmentCount : nombre de crans de l'invasion,
        /// calculé avant l'ouverture de la scène.
        /// </summary>
        internal static void BuildInterface(Transform root, int uiLayer, Font font, CampaignSettings settings, BaseClock clock, FundingReportHud news,
            GateScreenHud gate, TechnologyHud technology, RectTransform banner, int segmentCount, ProjectWindowBuilder.WindowColors colors)
        {
            const float side = 18f;
            Text invasion = CombatTestSceneBuilder.CreateUiText("StoryInvasionLabel", banner, uiLayer, font, 20, FontStyle.Bold, TextAnchor.UpperLeft, string.Empty);
            CombatTestSceneBuilder.StretchInParent(invasion.rectTransform, new Vector2(side, 0f), new Vector2(-side, -14f));
            var segments = new Image[segmentCount];
            float width = (banner.sizeDelta.x - 340f - 190f) / segmentCount;
            for (int i = 0; i < segmentCount; i++)
            {
                RectTransform segment = CombatTestSceneBuilder.CreateUiPanel("StorySegment" + i, banner, uiLayer, new Vector2(0f, 1f),
                    new Vector2(335f + i * width, -16f), new Vector2(width - 5f, 18f), Color.white);
                segments[i] = segment.GetComponent<Image>();
            }
            Text goal = CombatTestSceneBuilder.CreateUiText("StoryGoalLabel", banner, uiLayer, font, 20, FontStyle.Normal, TextAnchor.LowerLeft, string.Empty);
            CombatTestSceneBuilder.StretchInParent(goal.rectTransform, new Vector2(side, 12f), new Vector2(-190f, 0f));
            Button open = CombatTestSceneBuilder.CreateUiButton("StoryJournalButton", banner, uiLayer, font, new Vector2(1f, 0.5f),
                new Vector2(-14f, 0f), new Vector2(160f, 52f), colors.Secondary, "JOURNAL", out _, 20);

            ProjectWindowBuilder.Parts parts = ProjectWindowBuilder.Build(root, uiLayer, font, "Story", "JOURNAL DE LA CAMPAGNE", "COMPOSER LA PORTE",
                Array.Empty<string>(), 100f, ProjectWindowBuilder.ContentTop + ProjectWindowBuilder.ContentHeight - 100f, colors);
            StoryHud hud = root.gameObject.AddComponent<StoryHud>();
            hud.Configure(settings, clock, news, gate, technology);
            hud.ConfigureBanner(banner.gameObject, invasion, segments, goal, open);
            hud.ConfigureJournal(parts.Window, parts.Close, parts.Content, parts.Row, parts.Name, parts.Details, parts.Message, parts.Info,
                parts.Start, parts.StartLabel);
        }
    }
}
