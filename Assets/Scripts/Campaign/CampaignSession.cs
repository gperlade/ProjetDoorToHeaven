using System.Collections.Generic;
using UnityEngine;

namespace DoorToHeaven.Campaign
{
    /// <summary>
    /// Partie en cours, gardée en mémoire pendant les changements de scène (menu → base → mission → base).
    /// Classe statique : ses valeurs ne sont pas effacées quand Unity charge une autre scène.
    /// Hors campagne (scène de combat lancée directement dans l'éditeur), Current est null : rien ne change pour le combat.
    /// Étape 36 : la session décide aussi des sauvegardes automatiques (Checkpoint), fait les sauvegardes manuelles
    /// et rapides, charge une sauvegarde et peut recommencer la mission en cours.
    /// </summary>
    public static class CampaignSession
    {
        private static readonly List<int> NoSquad = new List<int>();

        /// <summary>Partie telle qu'elle était au départ de la mission en cours (JSON), pour « Recommencer la mission ».</summary>
        private static string missionStartSnapshot;

        /// <summary>Partie en cours (null hors campagne).</summary>
        public static CampaignState Current { get; private set; }

        public static bool HasCampaign => Current != null;

        /// <summary>Vrai si la partie a un numéro de campagne : elle est sauvegardée sur le disque (faux pour une partie d'essai).</summary>
        public static bool IsPersistent => Current != null && Current.campaignId > 0;

        public static bool IsIronman => Current != null && Current.ironman;

        /// <summary>Vrai pendant une simulation d'entraînement (étape 155) : ni sauvegarde, ni retour à la base.</summary>
        public static bool IsSimulation => Current != null && Current.simulation;

        /// <summary>Vrai entre le départ en mission et le bilan.</summary>
        public static bool IsMissionInProgress => Current != null && Current.missionInProgress;

        /// <summary>Soldats envoyés dans la mission en cours (identifiants, dans l'ordre des positions de départ).</summary>
        public static IReadOnlyList<int> PendingSquad => Current != null && Current.missionSquad != null ? Current.missionSquad : NoSquad;

        /// <summary>Carte de la mission en cours (étape 40), null hors mission de campagne.</summary>
        public static MissionPlan PendingMissionPlan => IsMissionInProgress ? Current.missionPlan : null;

        /// <summary>Désignation de la destination de la mission en cours (vide si inconnue).</summary>
        public static string PendingDestination => Current != null && Current.missionDestination != null ? Current.missionDestination : string.Empty;

        /// <summary>Scène de mission ouverte, qui sait lire l'état du combat (étape 55). Null hors mission.</summary>
        public static IMissionRecorder MissionRecorder { get; set; }

        /// <summary>
        /// Vrai si le joueur peut sauvegarder maintenant : pas en Ironman, et, en mission, à son tour quand aucune action n'est en cours.
        /// </summary>
        public static bool CanSaveNow => SavePolicy.CanSaveManually(Current, MissionRecorder != null && MissionRecorder.CanRecord);

        /// <summary>Vrai si la partie a changé depuis la dernière sauvegarde (partie normale : quitter fait perdre ces changements).</summary>
        public static bool HasUnsavedChanges { get; private set; }

        /// <summary>« Recommencer la mission » : en mission, hors Ironman, avec l'état du départ en mémoire.</summary>
        public static bool CanRestartMission => IsMissionInProgress && !IsIronman && !string.IsNullOrEmpty(missionStartSnapshot);

        /// <summary>Démarre (nouvelle partie) ou reprend (chargement) une campagne. Une sauvegarde faite en mission reprend la mission.</summary>
        public static void Begin(CampaignState state)
        {
            CampaignRules.EnsureBaseLayout(state);
            Current = state;
            HasUnsavedChanges = false;
            missionStartSnapshot = state != null && state.missionInProgress ? CreateMissionStart(state) : null;
        }

        /// <summary>Quitte la campagne (retour au menu principal).</summary>
        public static void End()
        {
            Current = null;
            HasUnsavedChanges = false;
            missionStartSnapshot = null;
        }

        /// <summary>Signale un changement de la partie qui n'a pas été sauvegardé (le temps qui passe, par exemple).</summary>
        public static void MarkDirty()
        {
            if (Current != null)
            {
                HasUnsavedChanges = true;
            }
        }

        /// <summary>Départ en mission avec ces soldats et cette carte (étape 40). Sans campagne, rien ne se passe.</summary>
        public static void BeginMission(IEnumerable<int> squad, string destination = "", string scene = "", MissionPlan plan = null)
        {
            if (Current == null)
            {
                return;
            }
            Current.missionSquad ??= new List<int>();
            Current.missionSquad.Clear();
            if (squad != null)
            {
                Current.missionSquad.AddRange(squad);
            }
            Current.missionDestination = destination ?? string.Empty;
            Current.missionScene = scene ?? string.Empty;
            Current.missionPlan = plan != null ? plan.Clone() : new MissionPlan();
            Current.missionSnapshot = new MissionSnapshot();
            Current.missionInProgress = Current.missionSquad.Count > 0;
            missionStartSnapshot = Current.missionInProgress ? JsonUtility.ToJson(Current) : null;
            HasUnsavedChanges = true;
        }

        /// <summary>Fin de mission : applique le bilan à la partie. Retourne false hors campagne ou si la mission est déjà terminée.</summary>
        public static bool CompleteMission(MissionReport report, int durationDays, FundingRules funding = null, MedicalRules medical = null,
            ProgressionRules progression = null, DiscoveryRules discovery = null, MissionRewardRules rewards = null, TechnologyRules technology = null,
            StoryRules story = null)
        {
            if (!IsMissionInProgress)
            {
                return false;
            }
            CampaignRules.ApplyMissionResult(Current, report, durationDays, funding, medical, progression, discovery, rewards, technology, story);
            ClearMission();
            HasUnsavedChanges = true;
            return true;
        }

        /// <summary>
        /// Recharge la partie telle qu'elle était au départ de la mission (mêmes soldats, même équipement).
        /// Retourne la scène de la mission à charger, ou false si ce n'est pas possible.
        /// </summary>
        public static bool TryRestartMission(out string scene)
        {
            scene = null;
            if (!CanRestartMission)
            {
                return false;
            }
            CampaignState state = JsonUtility.FromJson<CampaignState>(missionStartSnapshot);
            if (state == null)
            {
                return false;
            }
            Begin(state);
            scene = state.missionScene;
            return true;
        }

        /// <summary>Scène à charger pour la partie en cours : la mission si elle a été sauvegardée en mission, sinon la base.</summary>
        public static string GetSceneToLoad(string baseScene, string defaultMissionScene)
        {
            if (!IsMissionInProgress)
            {
                return baseScene;
            }
            return string.IsNullOrEmpty(Current.missionScene) ? defaultMissionScene : Current.missionScene;
        }

        public static string GetSceneToLoad(CampaignSettings settings)
        {
            return settings == null ? string.Empty : GetSceneToLoad(settings.BaseScene, settings.MissionScene);
        }

        // ------------------------------------------------------------------
        // Sauvegardes
        // ------------------------------------------------------------------

        /// <summary>
        /// Moment de sauvegarde automatique possible. En Ironman, la partie est écrite à chaque fois ; en partie normale,
        /// seulement aux moments clés (SavePolicy.ShouldAutosave), les autres changements restant « non sauvegardés ».
        /// Une partie d'essai n'est jamais écrite. Retourne false seulement si l'écriture a échoué.
        /// </summary>
        public static bool Checkpoint(SaveTrigger trigger, CampaignSaveSystem saves, int maxAutosaves, string detail = null)
        {
            if (Current == null)
            {
                return true;
            }
            if (!IsPersistent || saves == null || !SavePolicy.ShouldAutosave(trigger, Current.ironman))
            {
                if (trigger != SaveTrigger.Exit)
                {
                    HasUnsavedChanges = true;
                }
                return true;
            }

            RecordMission();
            SaveKind kind = Current.ironman ? SaveKind.Ironman : trigger == SaveTrigger.TurnStart ? SaveKind.Turn : SaveKind.Auto;
            string name = Current.ironman ? "Partie en cours" : SavePolicy.FormatAutosaveName(trigger, detail);
            SaveHeader header = saves.Save(Current, kind, name);
            if (header == null)
            {
                return false;
            }
            if (kind == SaveKind.Auto)
            {
                saves.TrimAutosaves(Current.campaignId, maxAutosaves);
            }
            HasUnsavedChanges = false;
            return true;
        }

        /// <summary>Checkpoint dans le dossier de sauvegarde habituel, avec le nombre de sauvegardes automatiques des réglages.</summary>
        public static bool Checkpoint(SaveTrigger trigger, CampaignSettings settings, string detail = null)
        {
            if (Current == null || !IsPersistent)
            {
                return Checkpoint(trigger, null, 0, detail);
            }
            return Checkpoint(trigger, CampaignSaveSystem.CreateDefault(), settings != null ? settings.MaxAutosaves : 3, detail);
        }

        /// <summary>
        /// Sauvegarde manuelle (nouvelle, ou remplacement d'une sauvegarde manuelle de la campagne). Une partie d'essai reçoit
        /// alors un numéro de campagne. Impossible en Ironman ou en mission. Retourne l'en-tête écrit, ou null.
        /// </summary>
        public static SaveHeader SaveManual(CampaignSaveSystem saves, string name, string overwriteId = null)
        {
            if (saves == null || !CanSaveNow)
            {
                return null;
            }
            RecordMission();
            EnsureCampaignId(saves);
            SaveHeader header = saves.Save(Current, SaveKind.Manual, SavePolicy.CleanName(name, Current), overwriteId);
            if (header != null)
            {
                HasUnsavedChanges = false;
            }
            return header;
        }

        /// <summary>Sauvegarde rapide (F5) : remplace la sauvegarde rapide de la campagne. Mêmes limites que la sauvegarde manuelle.</summary>
        public static SaveHeader QuickSave(CampaignSaveSystem saves)
        {
            if (saves == null || !CanSaveNow)
            {
                return null;
            }
            RecordMission();
            EnsureCampaignId(saves);
            SaveHeader header = saves.Save(Current, SaveKind.Quick, "Sauvegarde rapide");
            if (header != null)
            {
                HasUnsavedChanges = false;
            }
            return header;
        }

        /// <summary>Charge une sauvegarde et en fait la partie en cours. La scène à charger est donnée par GetSceneToLoad.</summary>
        public static bool Load(CampaignSaveSystem saves, string id)
        {
            if (saves == null || !saves.TryLoad(id, out CampaignState state, out SaveHeader header))
            {
                return false;
            }
            if (state.campaignId <= 0)
            {
                state.campaignId = header.campaignId;
            }
            Begin(state);
            return true;
        }

        /// <summary>Nouvelle campagne : numéro suivant, mode Ironman ou non, première sauvegarde automatique (« Début de campagne »).</summary>
        public static bool StartNewCampaign(CampaignState state, bool ironman, CampaignSaveSystem saves, int maxAutosaves)
        {
            if (state == null || saves == null)
            {
                return false;
            }
            state.campaignId = saves.GetNextCampaignId();
            state.campaignKey = System.Guid.NewGuid().ToString("N"); // tableau d'honneur (étape 160)
            state.ironman = ironman;
            Begin(state);
            return Checkpoint(SaveTrigger.CampaignStart, saves, maxAutosaves);
        }

        /// <summary>
        /// En mission, range dans la partie l'état du combat, s'il peut être lu maintenant. Sinon (tour ennemi, action en cours) l'état
        /// précédent est gardé : la mission reprendra un peu plus tôt.
        /// </summary>
        private static void RecordMission()
        {
            if (IsMissionInProgress && MissionRecorder != null && MissionRecorder.CanRecord)
            {
                Current.missionSnapshot = MissionRecorder.Record();
            }
        }

        /// <summary>Le combat enregistré est inutilisable (carte différente) : la mission reprendra depuis son départ.</summary>
        public static void DiscardMissionSnapshot()
        {
            if (Current != null)
            {
                Current.missionSnapshot = new MissionSnapshot();
            }
        }

        /// <summary>La partie telle qu'elle était au départ de la mission : rien n'y change pendant le combat, sauf le combat lui-même.</summary>
        private static string CreateMissionStart(CampaignState state)
        {
            MissionSnapshot combat = state.missionSnapshot;
            state.missionSnapshot = new MissionSnapshot();
            string json = JsonUtility.ToJson(state);
            state.missionSnapshot = combat;
            return json;
        }

        private static void EnsureCampaignId(CampaignSaveSystem saves)
        {
            if (Current.campaignId <= 0)
            {
                Current.campaignId = saves.GetNextCampaignId();
            }
        }

        private static void ClearMission()
        {
            Current.missionInProgress = false;
            Current.missionSquad?.Clear();
            Current.missionDestination = string.Empty;
            Current.missionScene = string.Empty;
            Current.missionPlan = new MissionPlan();
            Current.missionSnapshot = new MissionSnapshot();
            missionStartSnapshot = null;
        }
    }
}
