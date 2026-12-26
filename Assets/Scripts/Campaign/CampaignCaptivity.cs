using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Maps;

namespace DoorToHeaven.Campaign
{
    /// <summary>Un soldat aux mains de l'ennemi (étape 63), sauvegardé dans la partie.</summary>
    [Serializable]
    public sealed class CapturedSoldier
    {
        public int soldierId;
        /// <summary>Temps avant qu'un informateur retrouve sa trace (en heures).</summary>
        public int hoursToTrace;
        /// <summary>Temps pour aller le chercher, une fois sa trace trouvée (en heures).</summary>
        public int hoursLeft;
        /// <summary>Fois où il a été déplacé avant d'être libéré.</summary>
        public int transfers;
        /// <summary>Monde où il est retenu ; adresse vide tant que sa trace n'est pas trouvée.</summary>
        public DiscoveredAddress address = new DiscoveredAddress();

        public bool IsFound => address != null && !string.IsNullOrEmpty(address.designation);
    }

    /// <summary>Résultat d'une mission partie libérer un soldat. L'ordre est sauvegardé : ne jamais renuméroter.</summary>
    public enum CaptiveOutcome
    {
        None = 0,
        Freed = 1,
        /// <summary>Tué pendant l'opération.</summary>
        Killed = 2,
        /// <summary>Emmené ailleurs : sa trace peut être retrouvée.</summary>
        Moved = 3,
        /// <summary>Emmené une fois de trop : on ne le reverra pas.</summary>
        Lost = 4
    }

    /// <summary>Réglages des soldats capturés (étape 63), créés par CampaignSettings.StoryRules.</summary>
    public sealed class CaptivityRules
    {
        /// <summary>Soldats emmenés au plus après une mission, les plus gradés d'abord ; les autres sont morts.</summary>
        public int MaxPerMission = 2;
        /// <summary>Temps pour retrouver leur trace, en jours (tiré au hasard entre les deux).</summary>
        public int TraceMinDays = 5;
        public int TraceMaxDays = 10;
        /// <summary>Temps pour aller les chercher, en jours.</summary>
        public int AnswerDays = 8;
        /// <summary>Déplacements possibles avant de perdre leur trace pour toujours.</summary>
        public int MaxTransfers = 1;
        /// <summary>Confiance perdue quand un prisonnier ne revient pas (comme un mort en mission).</summary>
        public int LostConfidence = 3;
        /// <summary>Points de vie à soigner au retour.</summary>
        public int MissingHealth = 3;
    }

    /// <summary>
    /// Soldats capturés (étape 63), logique pure et testable. Comme dans XCOM 2 : un soldat laissé à terre quand l'escouade se replie, ou
    /// quand elle est battue, n'est pas forcément mort ; l'ennemi l'emmène. Quelques jours plus tard, un informateur retrouve sa trace et la
    /// porte propose une mission de sauvetage. S'il est libéré, il revient avec son grade et ses compétences.
    /// </summary>
    public static class CampaignCaptivity
    {
        public const string Detail = "Prison de Montu.";

        /// <summary>Hasard par défaut (les tests passent le leur).</summary>
        private static readonly Random SharedRandom = new Random();

        public static bool IsNews(StoryNews news)
        {
            return news.type == StoryNewsType.CaptiveFound || news.type == StoryNewsType.CaptiveMoved || news.type == StoryNewsType.CaptiveLost;
        }

        /// <summary>Soldat retenu à cette adresse (null : aucun).</summary>
        public static CapturedSoldier Find(CampaignState state, string designation)
        {
            return string.IsNullOrEmpty(designation) ? null
                : state?.captives?.Find(captive => captive.IsFound && captive.address.designation == designation);
        }

        /// <summary>Ajoute à la porte les mondes où un soldat est retenu.</summary>
        public static void AddDestinations(CampaignState state, List<IGateDestination> result)
        {
            foreach (CapturedSoldier captive in state?.captives ?? new List<CapturedSoldier>())
            {
                if (captive.IsFound)
                {
                    result.Insert(0, captive.address);
                }
            }
        }

        /// <summary>
        /// Avant de compter les pertes d'une mission : parmi les soldats laissés derrière, l'ennemi emmène les plus gradés ; les autres
        /// rejoignent les morts. Sans règles (réglage coupé), tous sont morts.
        /// </summary>
        public static void ChooseCaptives(CampaignState state, MissionReport report, CaptivityRules rules)
        {
            report.capturedSoldierIds ??= new List<int>();
            var left = new List<SoldierRecord>();
            foreach (int id in report.capturedSoldierIds)
            {
                SoldierRecord soldier = state.FindSoldier(id);
                if (soldier != null && soldier.IsAlive)
                {
                    left.Add(soldier);
                }
            }
            left.Sort((first, second) => second.xp != first.xp ? second.xp.CompareTo(first.xp) : first.id.CompareTo(second.id));
            int max = rules != null && report.missionType != MissionType.BaseDefense && report.missionType != MissionType.Recapture ? Math.Max(0, rules.MaxPerMission) : 0;
            report.capturedSoldierIds.Clear();
            for (int i = 0; i < left.Count; i++)
            {
                (i < max ? report.capturedSoldierIds : report.deadSoldierIds).Add(left[i].id);
            }
        }

        /// <summary>Le soldat est emmené : il perd son équipement et ne compte plus à la base (ni lit, ni solde).</summary>
        public static void Capture(CampaignState state, SoldierRecord soldier, CaptivityRules rules, Random random = null)
        {
            soldier.status = SoldierStatus.Captured;
            soldier.woundPoints = 0;
            CampaignArmory.ClearEquipment(soldier);
            state.captives ??= new List<CapturedSoldier>();
            state.captives.Add(new CapturedSoldier { soldierId = soldier.id, hoursToTrace = DrawDelay(rules, random) });
        }

        /// <summary>Le temps passe : une trace est retrouvée, ou un prisonnier que personne n'est venu chercher est emmené ailleurs.</summary>
        public static void Progress(CampaignState state, int hours, StoryRules story, DiscoveryRules discovery, Random random = null)
        {
            CaptivityRules rules = story?.Captivity;
            if (state?.captives == null || rules == null || discovery == null || hours <= 0 || state.IsCampaignOver)
            {
                return;
            }
            random ??= SharedRandom;
            for (int i = state.captives.Count - 1; i >= 0; i--)
            {
                CapturedSoldier captive = state.captives[i];
                if (!captive.IsFound)
                {
                    captive.hoursToTrace -= hours;
                    if (captive.hoursToTrace <= 0)
                    {
                        FindTrace(state, captive, rules, discovery, random);
                    }
                    continue;
                }
                captive.hoursLeft -= hours;
                if (captive.hoursLeft <= 0)
                {
                    string designation = captive.address.designation;
                    CaptiveOutcome outcome = Move(state, captive, rules, random);
                    AddNews(state, outcome == CaptiveOutcome.Lost ? StoryNewsType.CaptiveLost : StoryNewsType.CaptiveMoved, captive.soldierId, designation);
                }
            }
        }

        private static void FindTrace(CampaignState state, CapturedSoldier captive, CaptivityRules rules, DiscoveryRules discovery, Random random)
        {
            captive.address = CampaignDiscovery.CreateAddress(state, discovery, random);
            captive.address.description = $"{discovery.Environments[random.Next(discovery.Environments.Count)]}. {Detail}";
            captive.hoursToTrace = 0;
            captive.hoursLeft = Math.Max(1, rules.AnswerDays) * BaseConstruction.HoursPerDay;
            AddNews(state, StoryNewsType.CaptiveFound, captive.soldierId, captive.address.designation);
        }

        /// <summary>L'ennemi l'emmène ailleurs : il faut retrouver sa trace, ou il est perdu si c'est arrivé trop souvent.</summary>
        private static CaptiveOutcome Move(CampaignState state, CapturedSoldier captive, CaptivityRules rules, Random random)
        {
            captive.transfers++;
            captive.address = new DiscoveredAddress();
            captive.hoursLeft = 0;
            if (captive.transfers <= rules.MaxTransfers)
            {
                captive.hoursToTrace = DrawDelay(rules, random);
                return CaptiveOutcome.Moved;
            }
            Bury(state, captive, rules);
            return CaptiveOutcome.Lost;
        }

        private static void Bury(CampaignState state, CapturedSoldier captive, CaptivityRules rules)
        {
            SoldierRecord soldier = state.FindSoldier(captive.soldierId);
            if (soldier != null)
            {
                soldier.status = SoldierStatus.Dead;
                soldier.lostInCaptivity = true;
                soldier.deathDay = state.day + 1;
            }
            state.captives.Remove(captive);
            state.periodDeaths++;
            state.confidence = Math.Clamp(state.confidence - rules.LostConfidence, 0, 100);
        }

        /// <summary>Mission vers la prison : le prisonnier de la carte est ce soldat.</summary>
        public static void PreparePlan(CampaignState state, IGateDestination destination, MissionPlan plan)
        {
            CapturedSoldier captive = Find(state, destination?.Designation);
            SoldierRecord soldier = captive != null ? state.FindSoldier(captive.soldierId) : null;
            if (soldier != null && plan != null)
            {
                plan.captiveSoldierId = soldier.id;
                plan.captiveClassId = soldier.classId;
            }
        }

        /// <summary>Retour de la mission : il est libre, mort pendant l'opération, ou emmené ailleurs.</summary>
        public static void ApplyMission(CampaignState state, MissionReport report, StoryRules story, MedicalRules medical, Random random = null)
        {
            CapturedSoldier captive = Find(state, report?.destination);
            if (captive == null)
            {
                return;
            }
            CaptivityRules rules = story?.Captivity ?? new CaptivityRules();
            SoldierRecord soldier = state.FindSoldier(captive.soldierId);
            report.captiveSoldierId = captive.soldierId;
            if (soldier == null)
            {
                state.captives.Remove(captive);
            }
            else if (report.victory && report.rescued != null && report.rescued.soldierId == captive.soldierId)
            {
                state.captives.Remove(captive);
                soldier.status = SoldierStatus.Active;
                CampaignMedical.ApplyWound(soldier, rules.MissingHealth, medical, CampaignMedical.GetHealingSpeed(state));
                report.captiveOutcome = CaptiveOutcome.Freed;
            }
            else if (report.captiveKilled)
            {
                Bury(state, captive, rules);
                report.captiveOutcome = CaptiveOutcome.Killed;
            }
            else
            {
                report.captiveOutcome = Move(state, captive, rules, random);
            }
        }

        private static int DrawDelay(CaptivityRules rules, Random random)
        {
            int min = Math.Max(1, rules.TraceMinDays) * BaseConstruction.HoursPerDay;
            return (random ?? SharedRandom).Next(min, Math.Max(min, rules.TraceMaxDays * BaseConstruction.HoursPerDay) + 1);
        }

        private static void AddNews(CampaignState state, StoryNewsType type, int soldierId, string designation)
        {
            state.storyNews ??= new List<StoryNews>();
            state.storyNews.Add(new StoryNews { type = type, chapter = soldierId, detail = designation });
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        private static string GetName(CampaignState state, int soldierId) => state?.FindSoldier(soldierId)?.FullName ?? "Un soldat";

        /// <summary>Une ligne par prisonnier : « Lena Weber, prisonnier sur G4K-731 — 6 j 4 h », ou « on cherche sa trace ».</summary>
        public static string FormatProgressLines(CampaignState state)
        {
            var lines = new List<string>();
            foreach (CapturedSoldier captive in state?.captives ?? new List<CapturedSoldier>())
            {
                lines.Add(captive.IsFound
                    ? $"<color=#FF8A70><b>{GetName(state, captive.soldierId)} : prison de {captive.address.designation} — {CampaignMedical.FormatDuration(captive.hoursLeft)}</b></color>"
                    : $"{GetName(state, captive.soldierId)} : aux mains de l'ennemi, trace recherchée");
            }
            return string.Join("\n", lines);
        }

        /// <summary>« SOLDAT CAPTURÉ : Lena Weber — 6 j 4 h pour agir » (fenêtre de la porte), ou vide.</summary>
        public static string FormatDestination(CampaignState state, string designation)
        {
            CapturedSoldier captive = Find(state, designation);
            return captive == null ? string.Empty
                : $"<b>SOLDAT CAPTURÉ</b> : {GetName(state, captive.soldierId)} — {CampaignMedical.FormatDuration(captive.hoursLeft)} pour agir";
        }

        public static string FormatNewsTitle(StoryNews news)
        {
            return news.type == StoryNewsType.CaptiveFound ? "SOLDAT RETROUVÉ" : news.type == StoryNewsType.CaptiveMoved ? "TRACE PERDUE" : "DISPARITION";
        }

        public static string FormatNewsBody(StoryNews news, CampaignState state, StoryRules story)
        {
            CaptivityRules rules = story?.Captivity ?? new CaptivityRules();
            string name = GetName(state, news.chapter);
            switch (news.type)
            {
                case StoryNewsType.CaptiveFound:
                    CapturedSoldier captive = Find(state, news.detail);
                    string time = captive != null ? CampaignMedical.FormatDuration(captive.hoursLeft) : $"{rules.AnswerDays} j";
                    string chances = captive != null && captive.transfers >= rules.MaxTransfers
                        ? "C'est sans doute notre dernière chance."
                        : "Passé ce délai, l'ennemi l'emmènera ailleurs.";
                    return $"Un Jaffa rebelle a vu <b>{name}</b> dans une prison de Montu, sur <b>{news.detail}</b>.\n\n"
                        + "Envoyez une équipe : il faut ouvrir sa cellule, puis ramener le prisonnier par la porte. Il a gardé son grade et ses compétences.\n\n"
                        + $"<b>Temps pour agir : {time}</b> (bouton COMPOSER LA PORTE). {chances}";
                case StoryNewsType.CaptiveMoved:
                    return $"Personne n'est venu. La prison de {news.detail} est vide : l'ennemi a emmené <b>{name}</b> ailleurs.\n\n"
                        + "Nos informateurs cherchent à nouveau sa trace.";
                default:
                    return $"La prison de {news.detail} est vide, et plus personne n'a vu <b>{name}</b>. Le commandement arrête les recherches.\n\n"
                        + $"Son nom rejoint le mémorial.\n\nConfiance du gouvernement : −{rules.LostConfidence}";
            }
        }

        /// <summary>Ligne du rapport d'une mission de libération (vide pour les autres).</summary>
        public static string FormatReport(CampaignState state, MissionReport report)
        {
            if (report == null || report.captiveOutcome == CaptiveOutcome.None)
            {
                return string.Empty;
            }
            string name = GetName(state, report.captiveSoldierId);
            switch (report.captiveOutcome)
            {
                case CaptiveOutcome.Freed: return $"{name} est libre et revient à la base.";
                case CaptiveOutcome.Killed: return $"{name} est mort pendant l'opération.";
                case CaptiveOutcome.Moved: return $"{name} a été emmené ailleurs : nos informateurs cherchent sa trace.";
                default: return $"{name} a disparu : les recherches sont arrêtées.";
            }
        }
    }
}
