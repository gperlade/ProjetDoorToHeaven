using System;
using System.Collections.Generic;
using DoorToHeaven.Skills;

namespace DoorToHeaven.Campaign
{
    /// <summary>Qualités et défauts d'un soldat (étape 113, option Soldats inégaux), tirés une fois pour toutes et sauvegardés.</summary>
    [Serializable]
    public struct SoldierTalent
    {
        /// <summary>Faux tant que rien n'a été tiré (option absente, ou recrue pas encore connue).</summary>
        public bool drawn;
        public int aim;
        public int health;
        public int move;
    }

    /// <summary>
    /// Soldats inégaux (étape 113), comme dans XCOM 2 : précision de −10 à +10, 1 point de vie et 1 case de plus ou de moins.
    /// Les tirages s'équilibrent : un soldat très précis est plus fragile ou plus lent. Sans l'option, personne n'a de qualité.
    /// </summary>
    public static class CampaignTalents
    {
        private const int AimStep = 5;
        private static readonly List<SoldierTalent> Choices = CreateChoices();
        private static readonly Random SharedRandom = new Random();

        /// <summary>Tirages possibles : leur valeur totale reste entre −1 et +1 (5 de précision ou une case valent 1, un point de vie vaut 2).</summary>
        internal static IReadOnlyList<SoldierTalent> AllChoices => Choices;

        private static List<SoldierTalent> CreateChoices()
        {
            var choices = new List<SoldierTalent>();
            for (int aim = -2; aim <= 2; aim++)
            {
                for (int health = -1; health <= 1; health++)
                {
                    for (int move = -1; move <= 1; move++)
                    {
                        bool neutral = aim == 0 && health == 0 && move == 0;
                        if (!neutral && Math.Abs(aim + 2 * health + move) <= 1)
                        {
                            choices.Add(new SoldierTalent { drawn = true, aim = aim * AimStep, health = health, move = move });
                        }
                    }
                }
            }
            return choices;
        }

        public static SoldierTalent Draw(Random random) => Choices[(random ?? SharedRandom).Next(Choices.Count)];

        /// <summary>Tire les qualités de tous ceux qui n'en ont pas encore : soldats, recrues en route, candidats. Sans l'option : rien.</summary>
        public static void Ensure(CampaignState state, Random random = null)
        {
            if (state == null || !CampaignOptionRules.Has(state.options, CampaignOption.UnequalSoldiers))
            {
                return;
            }
            foreach (SoldierRecord soldier in state.soldiers)
            {
                soldier.talent = soldier.talent.drawn ? soldier.talent : Draw(random);
            }
            foreach (IncomingRecruit recruit in state.incomingRecruits ?? new List<IncomingRecruit>())
            {
                recruit.talent = recruit.talent.drawn ? recruit.talent : Draw(random);
            }
            foreach (RecruitCandidate candidate in state.candidates ?? new List<RecruitCandidate>())
            {
                candidate.talent = candidate.talent.drawn ? candidate.talent : Draw(random);
            }
        }

        /// <summary>Ajoute ses qualités aux effets permanents du soldat, comme une compétence.</summary>
        public static void CollectModifiers(SoldierRecord soldier, List<SkillModifier> modifiers)
        {
            if (soldier == null || !soldier.talent.drawn)
            {
                return;
            }
            Add(modifiers, PerkType.Aim, soldier.talent.aim);
            Add(modifiers, PerkType.Health, soldier.talent.health);
            Add(modifiers, PerkType.Mobility, soldier.talent.move);
        }

        private static void Add(List<SkillModifier> modifiers, PerkType type, int value)
        {
            if (value != 0)
            {
                modifiers.Add(new SkillModifier(type, value));
            }
        }

        /// <summary>« précision +10, 1 PV de moins, 1 case de plus », ou vide.</summary>
        public static string Format(SoldierTalent talent)
        {
            var parts = new List<string>();
            if (talent.aim != 0)
            {
                parts.Add($"précision {(talent.aim > 0 ? "+" : "−")}{Math.Abs(talent.aim)}");
            }
            AddCount(parts, talent.health, "PV");
            AddCount(parts, talent.move, "case");
            return string.Join(", ", parts);
        }

        private static void AddCount(List<string> parts, int value, string unit)
        {
            if (value != 0)
            {
                parts.Add($"{Math.Abs(value)} {unit} de {(value > 0 ? "plus" : "moins")}");
            }
        }
    }
}
