using System;
using System.Globalization;

namespace DoorToHeaven.Campaign
{
    /// <summary>Nature d'une sauvegarde (étape 36).</summary>
    public enum SaveKind
    {
        /// <summary>Faite par le joueur depuis le menu pause, avec le nom de son choix.</summary>
        Manual = 0,
        /// <summary>Écrite par le jeu aux moments clés (départ et retour de mission, bilan mensuel) ; les plus anciennes sont effacées.</summary>
        Auto = 1,
        /// <summary>Sauvegarde rapide (F5) : une par campagne, remplacée à chaque fois, rechargée par F9.</summary>
        Quick = 2,
        /// <summary>Partie Ironman : un seul fichier, réécrit après chaque action.</summary>
        Ironman = 3,

        /// <summary>Début du tour en cours d'une mission (étape 55) : une par campagne, remplacée à chaque tour.</summary>
        Turn = 4
    }

    /// <summary>Moment où le jeu propose une sauvegarde automatique (CampaignSession.Checkpoint).</summary>
    public enum SaveTrigger
    {
        /// <summary>Nouvelle campagne créée.</summary>
        CampaignStart = 0,
        /// <summary>Action du joueur à la base (construction, achat, recrutement, temps qui passe…).</summary>
        Change = 1,
        /// <summary>Départ en mission (la sauvegarde recharge directement la mission).</summary>
        MissionStart = 2,
        /// <summary>Bilan de mission appliqué.</summary>
        MissionEnd = 3,
        /// <summary>Bilan mensuel arrivé.</summary>
        MonthlyReport = 4,
        /// <summary>Le joueur quitte la partie (menu principal ou fermeture du jeu).</summary>
        Exit = 5,

        /// <summary>Début d'un tour du joueur, en mission (étape 55).</summary>
        TurnStart = 6
    }

    /// <summary>
    /// En-tête d'une sauvegarde : ce que montre la liste des sauvegardes sans avoir à relire toute la partie.
    /// Champs publics pour JsonUtility.
    /// </summary>
    [Serializable]
    public sealed class SaveHeader
    {
        /// <summary>Identifiant : nom du fichier sans « .json ».</summary>
        public string id = string.Empty;
        public string name = string.Empty;
        public SaveKind kind;
        public int campaignId;
        public bool ironman;
        public CampaignDifficulty difficulty;
        /// <summary>Options avancées (étape 113).</summary>
        public CampaignOption options;
        public bool campaignLost;
        /// <summary>Campagne gagnée (étape 48).</summary>
        public bool campaignWon;
        /// <summary>« Base » ou « En mission : G3X-219 ».</summary>
        public string location = string.Empty;
        /// <summary>Date dans le jeu, déjà mise en forme (« 4 janvier 2027 — 8 h 00 »).</summary>
        public string gameDate = string.Empty;
        public long budget;
        public int soldiers;
        /// <summary>Heure réelle de l'écriture (ticks UTC) : sert au tri et à « Continuer ».</summary>
        public long savedAtUtcTicks;
        /// <summary>Format du fichier.</summary>
        public int format = SaveFile.CurrentFormat;
    }

    /// <summary>Contenu d'un fichier de sauvegarde : l'en-tête puis la partie.</summary>
    [Serializable]
    public sealed class SaveFile
    {
        /// <summary>Format 2 : en-tête + partie (étape 36). Le format 1 (une partie seule par emplacement) est converti.</summary>
        public const int CurrentFormat = 2;

        public SaveHeader header = new SaveHeader();
        public CampaignState state;
    }

    /// <summary>Lecture de l'en-tête seul (la liste des sauvegardes n'a pas besoin du reste).</summary>
    [Serializable]
    internal sealed class SaveHeaderEnvelope
    {
        public SaveHeader header;
    }

    /// <summary>
    /// Règles de sauvegarde, inspirées de XCOM 2 (fonctions pures, testées) :
    /// - partie normale : sauvegardes manuelles libres, sauvegarde rapide F5 / F9, et sauvegardes automatiques
    ///   au départ en mission, au début de chaque tour de combat, au retour de mission et au bilan mensuel ;
    /// - Ironman : une seule sauvegarde, réécrite à chaque action ; pas de chargement en cours de partie.
    /// </summary>
    public static class SavePolicy
    {
        /// <summary>Longueur maximale d'un nom de sauvegarde.</summary>
        public const int MaxNameLength = 40;

        /// <summary>Vrai si ce moment déclenche une écriture sur le disque.</summary>
        public static bool ShouldAutosave(SaveTrigger trigger, bool ironman)
        {
            if (ironman)
            {
                return true;
            }
            return trigger == SaveTrigger.CampaignStart || trigger == SaveTrigger.MissionStart
                || trigger == SaveTrigger.TurnStart || trigger == SaveTrigger.MissionEnd || trigger == SaveTrigger.MonthlyReport;
        }

        /// <summary>
        /// Sauvegarde manuelle : pas en Ironman. En mission, seulement si le combat peut être enregistré maintenant (canRecordCombat :
        /// tour du joueur, aucune action en cours).
        /// </summary>
        public static bool CanSaveManually(CampaignState state, bool canRecordCombat = false)
        {
            return state != null && !state.simulation && !state.ironman && (!state.missionInProgress || canRecordCombat) && !state.IsCampaignOver;
        }

        /// <summary>Chargement depuis une partie en cours : pas en Ironman.</summary>
        public static bool CanLoadInGame(CampaignState state)
        {
            return state == null || !state.ironman;
        }

        /// <summary>Nom d'une sauvegarde automatique : « Départ en mission — G3X-219 ».</summary>
        public static string FormatAutosaveName(SaveTrigger trigger, string detail)
        {
            string name = trigger switch
            {
                SaveTrigger.CampaignStart => "Début de campagne",
                SaveTrigger.MissionStart => "Départ en mission",
                SaveTrigger.TurnStart => "Combat",
                SaveTrigger.MissionEnd => "Retour de mission",
                SaveTrigger.MonthlyReport => "Bilan mensuel",
                _ => "Sauvegarde automatique"
            };
            return string.IsNullOrWhiteSpace(detail) ? name : name + " — " + detail.Trim();
        }

        /// <summary>« Base », « En mission : G3X-219 » ou « En mission : G3X-219 (tour 5) ».</summary>
        public static string FormatLocation(CampaignState state)
        {
            if (state == null || !state.missionInProgress)
            {
                return "Base";
            }
            string location = string.IsNullOrEmpty(state.missionDestination) ? "En mission" : "En mission : " + state.missionDestination;
            return MissionSnapshot.HasCombat(state.missionSnapshot) ? location + $" (tour {state.missionSnapshot.turn})" : location;
        }

        /// <summary>Nom proposé pour une sauvegarde manuelle : « Sauvegarde du 4 janvier 2027 », ou « Combat — G3X-219 » en mission.</summary>
        public static string DefaultManualName(CampaignState state)
        {
            if (state != null && state.missionInProgress)
            {
                return string.IsNullOrEmpty(state.missionDestination) ? "Combat" : "Combat — " + state.missionDestination;
            }
            return state == null ? "Sauvegarde" : "Sauvegarde du " + CampaignRules.FormatDate(state.CurrentDate);
        }

        /// <summary>Nom tapé par le joueur, nettoyé (espaces, longueur, retours à la ligne) ; vide : nom proposé.</summary>
        public static string CleanName(string raw, CampaignState state)
        {
            string name = (raw ?? string.Empty).Replace('\n', ' ').Replace('\r', ' ').Trim();
            if (name.Length == 0)
            {
                return DefaultManualName(state);
            }
            return name.Length > MaxNameLength ? name.Substring(0, MaxNameLength).TrimEnd() : name;
        }

        public static string FormatKind(SaveKind kind)
        {
            return kind switch
            {
                SaveKind.Auto => "Automatique",
                SaveKind.Quick => "Rapide",
                SaveKind.Ironman => "Ironman",
                SaveKind.Turn => "Tour",
                _ => "Manuelle"
            };
        }

        /// <summary>« Campagne 2 · Vétéran · Ironman · Base · 4 janvier 2027 — 8 h 00 · 1 000 000 $ · 6 soldats ».</summary>
        public static string FormatSummary(SaveHeader header)
        {
            if (header == null)
            {
                return string.Empty;
            }
            string text = "Campagne " + header.campaignId + " · " + DifficultyRules.GetName(header.difficulty);
            if (header.ironman)
            {
                text += " · Ironman";
            }
            if (header.options != CampaignOption.None)
            {
                text += " · " + CampaignOptionRules.FormatCount(header.options);
            }
            if (header.campaignLost)
            {
                text += " · Campagne perdue";
            }
            if (header.campaignWon)
            {
                text += " · Campagne gagnée";
            }
            text += " · " + header.location + " · " + header.gameDate + " · " + CampaignRules.FormatBudget(header.budget)
                + " · " + header.soldiers + " soldat" + (header.soldiers > 1 ? "s" : string.Empty);
            return text;
        }

        /// <summary>« Enregistrée le 23/12/2026 à 14:32 » (heure locale du PC).</summary>
        public static string FormatSavedAt(long savedAtUtcTicks)
        {
            if (savedAtUtcTicks <= 0)
            {
                return "Date d'enregistrement inconnue";
            }
            DateTime local = new DateTime(savedAtUtcTicks, DateTimeKind.Utc).ToLocalTime();
            return "Enregistrée le " + local.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
                + " à " + local.ToString("HH:mm", CultureInfo.InvariantCulture);
        }

        /// <summary>Remplit l'en-tête d'après la partie (le nom, le type et l'heure sont donnés par l'appelant).</summary>
        public static void FillHeader(SaveHeader header, CampaignState state)
        {
            header.campaignId = state.campaignId;
            header.ironman = state.ironman;
            header.difficulty = state.difficulty;
            header.options = state.options;
            header.campaignLost = state.campaignLost;
            header.campaignWon = state.campaignWon;
            header.location = FormatLocation(state);
            header.gameDate = CampaignRules.FormatDate(state.CurrentDate) + " — " + CampaignRules.FormatTime(state.CurrentDate);
            header.budget = state.budget;
            header.soldiers = state.LivingSoldierCount;
            header.format = SaveFile.CurrentFormat;
        }
    }
}
