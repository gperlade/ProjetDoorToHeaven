using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Skills;

namespace DoorToHeaven.Campaign
{
    /// <summary>Résultat de l'analyse de sang d'un soldat (étape 91). L'ordre est sauvegardé : ne jamais renuméroter.</summary>
    public enum AncientGeneStatus
    {
        /// <summary>Pas encore testé.</summary>
        Unknown = 0,
        Absent = 1,
        Carrier = 2
    }

    /// <summary>Pourquoi un pouvoir ne peut pas être éveillé.</summary>
    public enum AwakeningCheck
    {
        Ok = 0,
        NotCarrier,
        AlreadyAwakened,
        /// <summary>Blessé, en expédition, prisonnier…</summary>
        Unavailable,
        NotEnoughBudget,
        UnknownPower
    }

    /// <summary>Réglages du gène des Anciens (étape 91), créés par CampaignSettings.StoryRules.</summary>
    public sealed class AncientRules
    {
        /// <summary>Pouvoirs proposés à un porteur : il n'en éveille qu'un.</summary>
        public IReadOnlyList<SkillData> Powers = Array.Empty<SkillData>();
        /// <summary>Chances sur 100 qu'un humain porte le gène.</summary>
        public int CarrierChance = 30;
        public long AwakeningCost = 30000;
        /// <summary>Jours passés dans un lit d'infirmerie pour l'éveil (plus longtemps sans lit, comme une blessure).</summary>
        public int AwakeningDays = 8;
        public int MissionsPerLevel = 3;
        public int MaxLevel = 3;

        public SkillData FindPower(string id)
        {
            for (int i = 0; !string.IsNullOrEmpty(id) && i < Powers.Count; i++)
            {
                if (Powers[i] != null && Powers[i].name == id)
                {
                    return Powers[i];
                }
            }
            return null;
        }
    }

    /// <summary>
    /// Gène des Anciens (étape 91), logique pure et testable : l'équivalent des pouvoirs psioniques de XCOM. Une recherche fait tester tous
    /// les soldats ; quelques-uns portent le gène. Leur pouvoir s'éveille à l'infirmerie (un seul choix, définitif) et grandit avec les
    /// missions. Une sauvegarde désigne le pouvoir par le nom de son fichier (Assets/Data/Skills).
    /// Le pouvoir occupe un troisième emplacement de compétence en mission (UnitSkills.AncientSlot).
    /// </summary>
    public static class CampaignAncients
    {
        private const string Heading = "#7FD8E8";
        private static readonly Random SharedRandom = new Random();

        /// <summary>Vrai une fois la recherche terminée.</summary>
        public static bool IsUnlocked(CampaignState state) => state?.bonuses != null && state.bonuses.ancientGene > 0;

        /// <summary>Les Jaffas ne descendent pas des Anciens : le gène est resté sur Terre.</summary>
        public static bool CanCarry(SoldierRecord soldier) => soldier != null && string.IsNullOrEmpty(soldier.formerGod);

        /// <summary>
        /// Teste les soldats qui ne l'ont pas encore été : tous à la fin de la recherche (au moins un porteur, s'il y a un humain à la base),
        /// puis chaque recrue à son arrivée. Une nouvelle annonce les porteurs.
        /// </summary>
        public static void Progress(CampaignState state, StoryRules story, Random random = null)
        {
            AncientRules rules = story?.Ancients;
            if (rules == null || rules.Powers.Count == 0 || !IsUnlocked(state) || state.IsCampaignOver)
            {
                return;
            }
            List<SoldierRecord> found = null, humans = null;
            foreach (SoldierRecord soldier in state.soldiers)
            {
                if (soldier.gene != AncientGeneStatus.Unknown || !soldier.IsInService)
                {
                    continue;
                }
                soldier.gene = AncientGeneStatus.Absent;
                if (!CanCarry(soldier))
                {
                    continue;
                }
                (humans ??= new List<SoldierRecord>()).Add(soldier);
                if ((random ?? SharedRandom).Next(100) < rules.CarrierChance)
                {
                    (found ??= new List<SoldierRecord>()).Add(soldier);
                }
            }
            if (humans == null)
            {
                return;
            }
            bool first = !state.ancientGeneFound;
            if (found == null && first)
            {
                found = new List<SoldierRecord> { humans[(random ?? SharedRandom).Next(humans.Count)] };
            }
            if (found == null)
            {
                return;
            }
            state.ancientGeneFound = true;
            var names = new List<string>(found.Count);
            foreach (SoldierRecord carrier in found)
            {
                carrier.gene = AncientGeneStatus.Carrier;
                names.Add(carrier.FullName);
            }
            state.storyNews ??= new List<StoryNews>();
            state.storyNews.Add(new StoryNews { type = StoryNewsType.AncientGene, chapter = first ? 0 : 1, detail = JoinNames(names) });
        }

        // ------------------------------------------------------------------
        // Éveil et niveaux
        // ------------------------------------------------------------------

        public static bool IsAwakened(SoldierRecord soldier) => soldier != null && !string.IsNullOrEmpty(soldier.ancientPower);

        /// <summary>Pouvoir éveillé d'un soldat, ou null.</summary>
        public static SkillData GetPower(SoldierRecord soldier, AncientRules rules) => IsAwakened(soldier) ? rules?.FindPower(soldier.ancientPower) : null;

        /// <summary>1 à l'éveil, puis un niveau toutes les MissionsPerLevel missions ; 0 sans pouvoir.</summary>
        public static int GetLevel(SoldierRecord soldier, AncientRules rules)
        {
            return IsAwakened(soldier) && rules != null
                ? Math.Min(rules.MaxLevel, 1 + soldier.ancientMissions / Math.Max(1, rules.MissionsPerLevel)) : 0;
        }

        /// <summary>Missions avant le niveau suivant (0 au niveau le plus haut).</summary>
        public static int GetMissionsToNextLevel(SoldierRecord soldier, AncientRules rules)
        {
            int level = GetLevel(soldier, rules);
            return level == 0 || level >= rules.MaxLevel ? 0 : level * Math.Max(1, rules.MissionsPerLevel) - soldier.ancientMissions;
        }

        /// <summary>Ajoute à result ce que donnent les niveaux : à chacun, +1 de puissance, puis une utilisation de plus ou un tour de repos de moins.</summary>
        public static void CollectModifiers(SkillData power, int level, List<SkillModifier> result)
        {
            if (power == null || level <= 1 || result == null)
            {
                return;
            }
            result.Add(new SkillModifier(PerkType.SkillPower, level - 1, power.Kind));
            result.Add(new SkillModifier(power.HasLimitedUses ? PerkType.SkillUses : PerkType.SkillCooldown, level - 1, power.Kind));
        }

        public static AwakeningCheck Check(CampaignState state, SoldierRecord soldier, string powerId, AncientRules rules)
        {
            if (state == null || soldier == null || rules == null || soldier.gene != AncientGeneStatus.Carrier)
            {
                return AwakeningCheck.NotCarrier;
            }
            if (IsAwakened(soldier))
            {
                return AwakeningCheck.AlreadyAwakened;
            }
            if (rules.FindPower(powerId) == null)
            {
                return AwakeningCheck.UnknownPower;
            }
            if (!soldier.IsAvailable)
            {
                return AwakeningCheck.Unavailable;
            }
            return state.budget < rules.AwakeningCost ? AwakeningCheck.NotEnoughBudget : AwakeningCheck.Ok;
        }

        /// <summary>Éveille un pouvoir : il est payé tout de suite, et le soldat passe quelques jours à l'infirmerie.</summary>
        public static AwakeningCheck TryAwaken(CampaignState state, SoldierRecord soldier, string powerId, AncientRules rules, MedicalRules medical)
        {
            AwakeningCheck check = Check(state, soldier, powerId, rules);
            if (check != AwakeningCheck.Ok)
            {
                return check;
            }
            state.budget -= rules.AwakeningCost;
            soldier.ancientPower = powerId;
            soldier.ancientMissions = 0;
            soldier.awakening = true;
            soldier.status = SoldierStatus.Wounded;
            soldier.woundPoints = Math.Max(1, rules.AwakeningDays * BaseConstruction.HoursPerDay * (medical ?? MedicalRules.Default).NoBedSlowdown);
            return AwakeningCheck.Ok;
        }

        /// <summary>Retour de mission : le pouvoir de chaque survivant grandit. Les nouveaux niveaux sont notés dans le rapport.</summary>
        public static void ApplyMission(CampaignState state, MissionReport report, StoryRules story)
        {
            AncientRules rules = story?.Ancients;
            if (state == null || report?.sentSoldierIds == null || rules == null)
            {
                return;
            }
            var news = new List<string>();
            foreach (int id in report.sentSoldierIds)
            {
                SoldierRecord soldier = state.FindSoldier(id);
                SkillData power = GetPower(soldier, rules);
                if (power == null || !soldier.IsInService)
                {
                    continue;
                }
                int before = GetLevel(soldier, rules);
                soldier.ancientMissions++;
                int level = GetLevel(soldier, rules);
                if (level > before)
                {
                    news.Add($"{soldier.ShortName} : {power.DisplayName}, niveau {level}");
                }
            }
            report.ancientNews = string.Join("\n", news);
        }

        // ------------------------------------------------------------------
        // Textes
        // ------------------------------------------------------------------

        public static bool IsNews(StoryNews news) => news.type == StoryNewsType.AncientGene;

        public static string FormatNewsTitle() => "LE GÈNE DES ANCIENS";

        public static string FormatNewsBody(StoryNews news, StoryRules story)
        {
            AncientRules rules = story?.Ancients ?? new AncientRules();
            bool several = news.detail.Contains(" et ");
            var text = new StringBuilder();
            text.Append(news.chapter == 0
                ? "Les Anciens ont bâti les portes des étoiles, puis se sont mêlés aux humains. Le laboratoire a comparé le sang de tous nos soldats au leur.\n\n"
                : "Chaque recrue passe désormais l'analyse de sang.\n\n");
            text.Append("<b>").Append(news.detail).Append("</b> ").Append(several ? "portent leur gène." : "porte leur gène.").Append("\n\n");
            text.Append("Ce pouvoir dort encore. Un porteur peut en éveiller <b>un seul</b> :\n");
            foreach (SkillData power in rules.Powers)
            {
                if (power != null)
                {
                    text.Append("• <b>").Append(power.DisplayName).Append("</b> : ").Append(LowerFirst(power.Description)).Append('\n');
                }
            }
            text.Append("\nFenêtre PERSONNEL, bouton FICHE du soldat, puis GÈNE DES ANCIENS. L'éveil coûte ")
                .Append(CampaignRules.FormatBudget(rules.AwakeningCost)).Append(" et ").Append(rules.AwakeningDays).Append(" jours à l'infirmerie.");
            return text.ToString();
        }

        /// <summary>Rappel dans la liste du personnel : seulement pour un porteur dont le pouvoir dort encore.</summary>
        public static string FormatMark(SoldierRecord soldier)
        {
            return soldier != null && soldier.gene == AncientGeneStatus.Carrier && !IsAwakened(soldier)
                ? $"<color={Heading}>gène des Anciens à éveiller</color>" : string.Empty;
        }

        /// <summary>« Onde de force, niveau 2 sur 3 (niveau suivant dans 1 mission) », ou ce qui empêche d'avoir un pouvoir.</summary>
        public static string FormatProgress(SoldierRecord soldier, AncientRules rules)
        {
            SkillData power = GetPower(soldier, rules);
            if (power == null)
            {
                return "Pouvoir à éveiller";
            }
            if (soldier.awakening)
            {
                return $"{power.DisplayName} : éveil en cours à l'infirmerie";
            }
            int missions = GetMissionsToNextLevel(soldier, rules);
            return $"{power.DisplayName}, niveau {GetLevel(soldier, rules)} sur {rules.MaxLevel}"
                + (missions > 0 ? $" (niveau suivant dans {missions} mission{(missions > 1 ? "s" : string.Empty)})" : string.Empty);
        }

        /// <summary>Phrase sous le bouton d'éveil quand il est impossible ; vide s'il est possible.</summary>
        public static string FormatCheck(AwakeningCheck check)
        {
            switch (check)
            {
                case AwakeningCheck.Ok: return string.Empty;
                case AwakeningCheck.NotCarrier: return "Ce soldat ne porte pas le gène.";
                case AwakeningCheck.AlreadyAwakened: return "Son pouvoir est déjà éveillé.";
                case AwakeningCheck.Unavailable: return "Impossible pour l'instant : le soldat doit être à la base, en bonne santé.";
                case AwakeningCheck.NotEnoughBudget: return "Budget insuffisant.";
                default: return "Pouvoir inconnu.";
            }
        }

        private static string LowerFirst(string text) => string.IsNullOrEmpty(text) ? string.Empty : char.ToLower(text[0]) + text.Substring(1);

        /// <summary>« Ren, Sofia et Marc ».</summary>
        private static string JoinNames(List<string> names)
        {
            return names.Count <= 1 ? string.Concat(names)
                : string.Join(", ", names.GetRange(0, names.Count - 1)) + " et " + names[names.Count - 1];
        }
    }
}
