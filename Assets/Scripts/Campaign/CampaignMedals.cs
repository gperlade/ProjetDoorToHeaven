using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.Skills;

namespace DoorToHeaven.Campaign
{
    /// <summary>Décorations (étape 144). Les valeurs sont sauvegardées : ne jamais les renuméroter (la prochaine : 7).</summary>
    public enum MedalType
    {
        None = 0,
        /// <summary>Dix missions.</summary>
        Air = 1,
        /// <summary>Trois ennemis éliminés dans la même mission.</summary>
        BronzeStar = 2,
        /// <summary>A relevé un camarade à terre.</summary>
        SilverStar = 3,
        /// <summary>Gravement blessé, et revenu.</summary>
        PurpleHeart = 4,
        /// <summary>A vaincu un ennemi d'exception.</summary>
        AirForceCross = 5,
        /// <summary>A tenu, et gagné, quand la moitié de l'équipe était tombée.</summary>
        Honor = 6
    }

    /// <summary>Une décoration reçue : laquelle, l'effet choisi par le commandant (0 ou 1), et si elle a été remise après la mort.</summary>
    [Serializable]
    public struct SoldierMedal
    {
        public MedalType type;
        public int choice;
        public bool posthumous;
    }

    /// <summary>Réglages des décorations, créés par CampaignSettings (étape 144).</summary>
    public sealed class MedalRules
    {
        /// <summary>Décorations proposées au plus après une mission, et portées au plus par un soldat (0 : aucune).</summary>
        public int PerMission = 2;
        public int PerSoldier = 3;
        public int MissionsForAir = 10;
        public int KillsForStar = 3;
        /// <summary>Soldats partis au moins, pour la Médaille d'honneur.</summary>
        public int MinHonorSquad = 3;
    }

    /// <summary>
    /// Décorations des soldats (étape 144), comme les médailles de XCOM : Enemy Within, avec de vraies décorations américaines. Un exploit en
    /// mission en rapporte une ; le commandant choisit alors entre deux effets, gardés pour toujours. Le pendant heureux des séquelles
    /// (CampaignTrauma). Un mort reçoit la sienne à titre posthume, sans choix. Logique pure testée.
    /// </summary>
    public static class CampaignMedals
    {
        public const string MedalColor = "#E8C060";

        /// <summary>De la plus rare à la plus courante : quand un soldat mérite plusieurs décorations, il reçoit la plus rare.</summary>
        public static readonly MedalType[] ByRarity =
            { MedalType.Honor, MedalType.AirForceCross, MedalType.SilverStar, MedalType.BronzeStar, MedalType.PurpleHeart, MedalType.Air };

        /// <summary>Un des deux effets d'une décoration.</summary>
        public readonly struct Effect
        {
            public string Button { get; }
            public string Text { get; }
            public SkillModifier[] Modifiers { get; }

            public Effect(string button, string text, params SkillModifier[] modifiers)
            {
                Button = button;
                Text = text;
                Modifiers = modifiers;
            }
        }

        public static string GetName(MedalType type)
        {
            switch (type)
            {
                case MedalType.Air: return "Médaille de l'Air";
                case MedalType.BronzeStar: return "Étoile de bronze";
                case MedalType.SilverStar: return "Étoile d'argent";
                case MedalType.PurpleHeart: return "Cœur violet";
                case MedalType.AirForceCross: return "Croix de l'Air Force";
                case MedalType.Honor: return "Médaille d'honneur";
                default: return string.Empty;
            }
        }

        public static Effect[] GetEffects(MedalType type)
        {
            switch (type)
            {
                case MedalType.Air:
                    return new[]
                    {
                        new Effect("1 CASE DE PLUS", "1 case de plus par déplacement", new SkillModifier(PerkType.Mobility, 1)),
                        new Effect("RÉACTION +10 %", "+10 % de précision en tir de réaction", new SkillModifier(PerkType.ReactionAim, 10))
                    };
                case MedalType.BronzeStar:
                    return new[]
                    {
                        new Effect("CRITIQUE +10 %", "+10 % de coup critique", new SkillModifier(PerkType.CriticalChance, 10)),
                        new Effect("PRÉCISION +5 %", "+5 % de précision", new SkillModifier(PerkType.Aim, 5))
                    };
                case MedalType.SilverStar:
                    return new[]
                    {
                        new Effect("ESPRIT CLAIR", "jamais secoué, insensible au Nish'ta", new SkillModifier(PerkType.ClearMind, 1)),
                        new Effect("DÉFENSE +5 %", "5 % plus dur à toucher", new SkillModifier(PerkType.Defense, 5))
                    };
                case MedalType.PurpleHeart:
                    return new[]
                    {
                        new Effect("1 PV DE PLUS", "1 point de vie de plus", new SkillModifier(PerkType.Health, 1)),
                        new Effect("SURSIS +3 TOURS", "à terre, 3 tours de plus pour être secouru", new SkillModifier(PerkType.BleedOut, 3))
                    };
                case MedalType.AirForceCross:
                    return new[]
                    {
                        new Effect("PRÉCISION +10 %", "+10 % de précision", new SkillModifier(PerkType.Aim, 10)),
                        new Effect("1 DÉGÂT DE PLUS", "1 dégât de plus par tir réussi", new SkillModifier(PerkType.Damage, 1))
                    };
                case MedalType.Honor:
                    return new[]
                    {
                        new Effect("SE REMET SEUL", "récupère 1 point de vie par tour", new SkillModifier(PerkType.Regeneration, 1)),
                        new Effect("2 PV DE PLUS", "2 points de vie de plus", new SkillModifier(PerkType.Health, 2))
                    };
                default:
                    return Array.Empty<Effect>();
            }
        }

        public static Effect GetEffect(SoldierMedal medal)
        {
            Effect[] effects = GetEffects(medal.type);
            return effects.Length == 0 ? new Effect(string.Empty, string.Empty) : effects[Math.Max(0, Math.Min(effects.Length - 1, medal.choice))];
        }

        public static bool Has(SoldierRecord soldier, MedalType type)
        {
            foreach (SoldierMedal medal in soldier?.medals ?? new List<SoldierMedal>())
            {
                if (medal.type == type)
                {
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------
        // Mérite
        // ------------------------------------------------------------------

        /// <summary>Vrai si ce que ce soldat vient de faire mérite cette décoration. Ses missions et ses résultats sont déjà comptés.</summary>
        public static bool Deserves(MedalType type, SoldierRecord soldier, MissionReport report, MedalRules rules)
        {
            SoldierMissionResult result = soldier != null && report != null ? report.FindResult(soldier.id) : null;
            if (result == null || rules == null)
            {
                return false;
            }
            switch (type)
            {
                case MedalType.Air: return soldier.IsInService && soldier.missions >= rules.MissionsForAir;
                case MedalType.BronzeStar: return result.kills >= rules.KillsForStar;
                case MedalType.SilverStar: return result.savedComrade;
                case MedalType.PurpleHeart: return soldier.IsInService && (result.downed || (result.maxHealth > 0 && result.missingHealth * 2 >= result.maxHealth));
                case MedalType.AirForceCross: return result.defeatedChampion;
                case MedalType.Honor: return report.victory && soldier.IsInService && !result.downed && result.kills > 0 && IsHalfOfSquadFallen(report, rules);
                default: return false;
            }
        }

        /// <summary>Vrai pour les ennemis d'exception de la Croix de l'Air Force, par leur clé (EnemyTypeData.Key).</summary>
        public static bool IsChampion(string enemyKey)
        {
            return enemyKey == "goauld" || enemyKey == "ashrak" || enemyKey == "mere" || enemyKey == "montu" || enemyKey == "kull"
                || enemyKey == CampaignTrust.DirectorKey;
        }

        private static bool IsHalfOfSquadFallen(MissionReport report, MedalRules rules)
        {
            int fallen = 0;
            foreach (int id in report.sentSoldierIds)
            {
                fallen += report.deadSoldierIds.Contains(id) || report.capturedSoldierIds.Contains(id) || (report.FindResult(id)?.downed ?? false) ? 1 : 0;
            }
            return report.sentSoldierIds.Count >= rules.MinHonorSquad && fallen * 2 >= report.sentSoldierIds.Count;
        }

        /// <summary>La plus rare des décorations que ce soldat mérite et n'a pas encore ; None s'il n'y en a pas, ou s'il en porte déjà assez.</summary>
        public static MedalType Choose(SoldierRecord soldier, MissionReport report, MedalRules rules)
        {
            if (soldier == null || rules == null || (soldier.medals != null && soldier.medals.Count >= rules.PerSoldier))
            {
                return MedalType.None;
            }
            foreach (MedalType type in ByRarity)
            {
                if (!Has(soldier, type) && Deserves(type, soldier, report, rules))
                {
                    return type;
                }
            }
            return MedalType.None;
        }

        /// <summary>
        /// Retour de mission, une fois tout compté : une décoration au plus par soldat, les plus rares d'abord. Un vivant attend le choix du
        /// commandant (annonce à deux boutons) ; un mort la reçoit tout de suite.
        /// </summary>
        public static void ApplyMission(CampaignState state, MissionReport report, MedalRules rules)
        {
            if (state == null || report?.sentSoldierIds == null || rules == null || rules.PerMission <= 0 || state.IsCampaignOver)
            {
                return;
            }
            report.medalNews = string.Empty;
            var earned = new List<(SoldierRecord soldier, MedalType type)>();
            foreach (int id in report.sentSoldierIds)
            {
                SoldierRecord soldier = state.FindSoldier(id);
                MedalType type = Choose(soldier, report, rules);
                if (type != MedalType.None)
                {
                    earned.Add((soldier, type));
                }
            }
            earned.Sort((first, second) => first.type != second.type
                ? Array.IndexOf(ByRarity, first.type).CompareTo(Array.IndexOf(ByRarity, second.type)) : first.soldier.id.CompareTo(second.soldier.id));
            var lines = new List<string>();
            for (int i = 0; i < earned.Count && i < rules.PerMission; i++)
            {
                (SoldierRecord soldier, MedalType type) = earned[i];
                bool alive = soldier.IsInService;
                lines.Add($"{soldier.ShortName}, <color={MedalColor}>{GetName(type)}</color>{(alive ? string.Empty : soldier.IsAlive ? " (prisonnier)" : " à titre posthume")}");
                if (alive)
                {
                    Announce(state, soldier, type);
                }
                else
                {
                    Give(soldier, type, 0, !soldier.IsAlive);
                }
            }
            if (lines.Count > 0)
            {
                report.medalNews = (lines.Count > 1 ? "Décorations : " : "Décoration : ") + string.Join(" ; ", lines) + ".";
            }
        }

        /// <summary>Annonce à deux boutons : le commandant choisit l'effet avant de remettre la décoration.</summary>
        public static void Announce(CampaignState state, SoldierRecord soldier, MedalType type)
        {
            state.storyNews ??= new List<StoryNews>();
            state.storyNews.Add(new StoryNews { type = StoryNewsType.MedalEarned, chapter = (int)type, detail = soldier.id.ToString() });
        }

        private static void Give(SoldierRecord soldier, MedalType type, int choice, bool posthumous)
        {
            soldier.medals ??= new List<SoldierMedal>();
            if (!Has(soldier, type))
            {
                soldier.medals.Add(new SoldierMedal { type = type, choice = choice, posthumous = posthumous });
            }
        }

        // ------------------------------------------------------------------
        // Choix du commandant
        // ------------------------------------------------------------------

        public static bool IsNews(StoryNews news) => news.type == StoryNewsType.MedalEarned;

        private static SoldierRecord GetSoldier(CampaignState state, StoryNews news) => int.TryParse(news.detail, out int id) ? state.FindSoldier(id) : null;

        /// <summary>Vrai quand la nouvelle affichée est une décoration à remettre à un soldat encore là.</summary>
        public static bool IsDecision(CampaignState state) => TryGetDecision(state, out _, out _);

        private static bool TryGetDecision(CampaignState state, out SoldierRecord soldier, out MedalType type)
        {
            soldier = null;
            type = MedalType.None;
            if (state?.storyNews == null || state.storyNews.Count == 0 || !IsNews(state.storyNews[0]))
            {
                return false;
            }
            type = (MedalType)state.storyNews[0].chapter;
            soldier = GetSoldier(state, state.storyNews[0]);
            return soldier != null && soldier.IsAlive && GetEffects(type).Length > 1;
        }

        public static string GetButton(CampaignState state, int index) => TryGetDecision(state, out _, out MedalType type) ? GetEffects(type)[index].Button : string.Empty;

        /// <summary>Remet la décoration avec cet effet (0 ou 1) et retire la nouvelle.</summary>
        public static bool Decide(CampaignState state, int index)
        {
            if (!TryGetDecision(state, out SoldierRecord soldier, out MedalType type) || index < 0 || index > 1)
            {
                return false;
            }
            Give(soldier, type, index, false);
            state.storyNews.RemoveAt(0);
            return true;
        }

        // ------------------------------------------------------------------
        // Effets et textes
        // ------------------------------------------------------------------

        /// <summary>Ajoute l'effet de chaque décoration aux effets permanents du soldat, comme une compétence.</summary>
        public static void CollectModifiers(SoldierRecord soldier, List<SkillModifier> modifiers)
        {
            foreach (SoldierMedal medal in soldier?.medals ?? new List<SoldierMedal>())
            {
                SkillModifier[] effects = GetEffect(medal).Modifiers;
                if (effects != null)
                {
                    modifiers.AddRange(effects);
                }
            }
        }

        public static string FormatNewsTitle() => "DÉCORATION";

        public static string FormatNewsBody(StoryNews news, CampaignState state)
        {
            var type = (MedalType)news.chapter;
            SoldierRecord soldier = GetSoldier(state, news);
            if (soldier == null || !soldier.IsAlive)
            {
                return $"{GetName(type)} : le soldat n'est plus là pour la recevoir.";
            }
            Effect[] effects = GetEffects(type);
            return $"<b><color={MedalColor}>{GetName(type)}</color></b> pour {soldier.FullName}.\n"
                + $"{GetReason(type)}\n\nToute la base est réunie devant la porte. Que retiendra-t-on de cet exploit\u00A0?\n\n"
                + $"• <b>{effects[0].Button}</b> : {effects[0].Text}.\n• <b>{effects[1].Button}</b> : {effects[1].Text}.\n\nCet effet est définitif.";
        }

        /// <summary>Pourquoi cette décoration.</summary>
        public static string GetReason(MedalType type)
        {
            switch (type)
            {
                case MedalType.Air: return "Dix missions de l'autre côté de la porte.";
                case MedalType.BronzeStar: return "Au moins trois ennemis hors de combat en une seule mission.";
                case MedalType.SilverStar: return "A relevé un camarade à terre, au milieu du combat.";
                case MedalType.PurpleHeart: return "Gravement blessé au combat, et revenu.";
                case MedalType.AirForceCross: return "A vaincu un ennemi que tous redoutaient.";
                case MedalType.Honor: return "La moitié de l'équipe était tombée ; la mission est gagnée.";
                default: return string.Empty;
            }
        }

        /// <summary>Fiche du soldat : « Étoile de bronze : +10 % de coup critique », une ligne par décoration ; vide sans décoration.</summary>
        public static string FormatSheet(SoldierRecord soldier)
        {
            var text = new StringBuilder();
            foreach (SoldierMedal medal in soldier?.medals ?? new List<SoldierMedal>())
            {
                text.Append(text.Length > 0 ? "\n" : string.Empty).Append($"<color={MedalColor}>{GetName(medal.type)}</color> : {GetEffect(medal).Text}");
            }
            return text.ToString();
        }

        /// <summary>Liste du personnel : « 2 décorations », ou vide.</summary>
        public static string FormatMark(SoldierRecord soldier)
        {
            int count = soldier?.medals != null ? soldier.medals.Count : 0;
            return count == 0 ? string.Empty : $"<color={MedalColor}>{count} décoration{(count > 1 ? "s" : string.Empty)}</color>";
        }

        /// <summary>« Étoile de bronze, Cœur violet », pour le mémorial et le bilan ; vide sans décoration.</summary>
        public static string FormatNames(SoldierRecord soldier)
        {
            var names = new List<string>();
            foreach (SoldierMedal medal in soldier?.medals ?? new List<SoldierMedal>())
            {
                names.Add(GetName(medal.type));
            }
            return string.Join(", ", names);
        }
    }
}
