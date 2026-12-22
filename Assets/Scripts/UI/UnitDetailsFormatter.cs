using System.Globalization;
using System.Text;
using DoorToHeaven.Combat;
using DoorToHeaven.Skills;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Textes de la fenêtre de détail (F1), en texte enrichi (gras, couleurs). Fonctions sans état, publiques pour les tests.
    /// Colonne de gauche : état et caractéristiques. Colonne de droite : armes, compétence, passif, effets en cours.
    /// </summary>
    public static class UnitDetailsFormatter
    {
        private const string SectionColor = "#7FD8FF";
        private const string NoteColor = "#B8C4CC";

        /// <summary>Titre de la fenêtre : « ALPHA — SOLDAT », « GARDE A — ENNEMI ».</summary>
        public static string FormatTitle(string unitName, string className, bool isEnemy = false)
        {
            string title = string.IsNullOrEmpty(unitName) ? (isEnemy ? "ENNEMI" : "SOLDAT") : unitName.ToUpperInvariant();
            string subtitle = !string.IsNullOrEmpty(className) ? className : (isEnemy ? "Ennemi" : null);
            if (!string.IsNullOrEmpty(subtitle))
            {
                title += " — " + subtitle.ToUpperInvariant();
            }
            return title;
        }

        /// <summary>Signe d'un bonus : « +10 », « −15 » (vrai signe moins), « 0 ».</summary>
        public static string FormatSigned(int value)
        {
            if (value > 0)
            {
                return "+" + value;
            }
            return value < 0 ? "\u2212" + (-value) : "0";
        }

        /// <summary>Distance en cases : « 1 case », « 12 cases », « 2,5 cases ».</summary>
        public static string FormatCells(float cells)
        {
            string number = Mathf.Approximately(cells, Mathf.Round(cells))
                ? Mathf.RoundToInt(cells).ToString(CultureInfo.InvariantCulture)
                : cells.ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',');
            return number + (cells > 1f ? " cases" : " case");
        }

        /// <summary>
        /// Ligne des bonus de visée : « +10 (Fusil d'assaut), −15 (sous suppression), +15 en tir de réaction (Discipline) »,
        /// ou « aucun ».
        /// </summary>
        public static string FormatAimBonuses(UnitDetailsSheet sheet)
        {
            if (sheet == null || sheet.AimBonuses.Count == 0)
            {
                return "aucun";
            }

            var text = new StringBuilder();
            for (int i = 0; i < sheet.AimBonuses.Count; i++)
            {
                AimBonusSource bonus = sheet.AimBonuses[i];
                if (i > 0)
                {
                    text.Append(", ");
                }
                text.Append(FormatSigned(bonus.Value));
                if (!bonus.IsPermanent)
                {
                    text.Append(' ').Append(bonus.Condition);
                }
                text.Append(" (").Append(bonus.Source).Append(')');
            }
            return text.ToString();
        }

        /// <summary>Armure : « 2 / 2 », « 1 / 2, usure 1/3 » ou « détruite (0 / 2) ».</summary>
        public static string FormatArmor(int current, int max, int wear)
        {
            if (current <= 0)
            {
                return "détruite (0 / " + max + ")";
            }
            string text = current + " / " + max;
            if (wear > 0)
            {
                text += ", usure " + wear + "/" + ArmorRules.ClassicDamagePerArmorPoint;
            }
            return text;
        }

        /// <summary>Colonne de gauche : état puis caractéristiques.</summary>
        public static string FormatLeftColumn(UnitDetailsSheet sheet)
        {
            var text = new StringBuilder();
            AppendSection(text, "ÉTAT");
            if (sheet.HasHealth)
            {
                text.Append("Points de vie : ").Append(sheet.Health).Append(" / ").Append(sheet.MaxHealth).Append('\n');
            }
            if (sheet.HasArmor)
            {
                text.Append("Armure : ").Append(FormatArmor(sheet.Armor, sheet.MaxArmor, sheet.ArmorWear));
                if (!string.IsNullOrEmpty(sheet.ArmorName))
                {
                    text.Append(" (").Append(sheet.ArmorName).Append(')');
                }
                text.Append('\n');
            }
            if (sheet.HasActionPoints)
            {
                text.Append("Points d'action : ").Append(sheet.ActionPoints).Append(" / ").Append(sheet.MaxActionPoints).Append('\n');
            }
            if (sheet.HasAmmo)
            {
                text.Append("Munitions : ");
                if (sheet.InfiniteAmmo)
                {
                    text.Append("illimitées");
                }
                else
                {
                    text.Append(sheet.Ammo).Append(" / ").Append(sheet.Magazine);
                }
                text.Append('\n');
            }
            if (sheet.Grenades >= 0)
            {
                text.Append("Grenades : ").Append(sheet.Grenades).Append('\n');
            }

            text.Append('\n');
            AppendSection(text, "CARACTÉRISTIQUES");
            if (sheet.HasAim)
            {
                text.Append("Visée : ").Append(sheet.FinalAim).Append('\n');
                text.Append("Bonus de visée : ").Append(FormatAimBonuses(sheet)).Append('\n');
            }
            if (sheet.MovementRange > 0)
            {
                text.Append("Déplacement : ").Append(FormatCells(sheet.MovementRange)).Append(" par action\n");
            }
            if (sheet.VisionRange > 0f)
            {
                text.Append("Vue : ").Append(FormatCells(sheet.VisionRange)).Append('\n');
            }
            return text.ToString().TrimEnd('\n');
        }

        /// <summary>Colonne de droite : armes, compétence et passif (soldats seulement), effets en cours.</summary>
        public static string FormatRightColumn(UnitDetailsSheet sheet)
        {
            var text = new StringBuilder();
            AppendSection(text, "ARMES");
            bool hasWeapon = false;
            if (sheet.Weapon != null)
            {
                AppendWeapon(text, sheet.Weapon);
                hasWeapon = true;
            }
            if (sheet.Grenades >= 0 && sheet.Grenade != null)
            {
                AppendGrenade(text, sheet.Grenade, sheet.Grenades);
                hasWeapon = true;
            }
            if (!hasWeapon)
            {
                text.Append("aucune\n");
            }

            if (sheet.HasClass)
            {
                text.Append('\n');
                AppendSection(text, "COMPÉTENCE");
                AppendSkill(text, sheet);

                text.Append('\n');
                AppendSection(text, "PASSIF");
                AppendPassive(text, sheet.Passive);
            }

            text.Append('\n');
            AppendSection(text, "EFFETS EN COURS");
            text.Append(FormatEffects(sheet));
            return text.ToString().TrimEnd('\n');
        }

        /// <summary>Effets en cours, un par ligne, ou « aucun ».</summary>
        public static string FormatEffects(UnitDetailsSheet sheet)
        {
            var text = new StringBuilder();
            if (sheet.IsOnOverwatch)
            {
                text.Append("Vigilance : tire sur le premier ennemi qui bouge dans son cône\n");
            }
            if (sheet.IsHunkered)
            {
                text.Append("À l'abri : ").Append(FormatSigned(sheet.HunkerDefenseBonus)).Append(" en défense\n");
            }
            if (sheet.IsSuppressed)
            {
                text.Append("Sous suppression : ").Append(FormatSigned(-sheet.SuppressionAimPenalty))
                    .Append(" en visée, ne peut pas se déplacer\n");
            }
            return text.Length == 0 ? "aucun" : text.ToString().TrimEnd('\n');
        }

        private static void AppendSection(StringBuilder text, string title)
        {
            text.Append("<color=").Append(SectionColor).Append("><b>").Append(title).Append("</b></color>\n");
        }

        private static void AppendWeapon(StringBuilder text, WeaponData weapon)
        {
            text.Append("<b>").Append(weapon.DisplayName).Append("</b> : dégâts ").Append(weapon.MinDamage);
            if (weapon.MaxDamage != weapon.MinDamage)
            {
                text.Append(" à ").Append(weapon.MaxDamage);
            }
            text.Append(", portée ").Append(FormatCells(weapon.Range)).Append('\n');

            text.Append("<color=").Append(NoteColor).Append(">Critique ").Append(weapon.CriticalChance).Append(" % (")
                .Append(FormatSigned(weapon.CriticalBonusDamage)).Append(" dégâts)");
            text.Append(weapon.InfiniteAmmo ? " · munitions illimitées" : " · chargeur " + weapon.MagazineSize);
            if (weapon.AimModifier != 0)
            {
                text.Append(" · visée ").Append(FormatSigned(weapon.AimModifier));
            }
            if (weapon.DestroysArmor)
            {
                text.Append(" · destructrice d'armure");
            }
            if (weapon.CloseRangeBonus != 0)
            {
                text.Append(" · ").Append(FormatSigned(weapon.CloseRangeBonus)).Append(" à ")
                    .Append(FormatCells(weapon.CloseRangeCells)).Append(" ou moins");
            }
            text.Append("</color>\n");
        }

        private static void AppendGrenade(StringBuilder text, GrenadeData grenade, int remaining)
        {
            int zone = grenade.BlastRadius * 2 + 1;
            text.Append("<b>").Append(grenade.DisplayName).Append("</b> × ").Append(remaining).Append(" : dégâts ").Append(grenade.Damage)
                .Append(", zone ").Append(zone).Append(" × ").Append(zone).Append(", portée ").Append(FormatCells(grenade.ThrowRange)).Append('\n');
        }

        private static void AppendSkill(StringBuilder text, UnitDetailsSheet sheet)
        {
            SkillData skill = sheet.Skill;
            if (skill == null)
            {
                text.Append("aucune\n");
                return;
            }

            text.Append("<b>").Append(skill.DisplayName).Append("</b> : ").Append(FormatSkillState(skill, sheet.SkillRestTurns, sheet.SkillUsesLeft)).Append('\n');
            if (!string.IsNullOrEmpty(skill.Description))
            {
                text.Append("<color=").Append(NoteColor).Append('>').Append(skill.Description).Append("</color>\n");
            }
        }

        /// <summary>État de la compétence : « prête », « repos : 2 tours », suivi des utilisations restantes si elles sont limitées.</summary>
        public static string FormatSkillState(SkillData skill, int restTurns, int usesLeft)
        {
            string state;
            if (skill != null && skill.HasLimitedUses && usesLeft == 0)
            {
                state = "épuisée";
            }
            else if (restTurns > 0)
            {
                state = "repos : " + restTurns + (restTurns > 1 ? " tours" : " tour");
            }
            else
            {
                state = "prête";
            }

            if (skill != null && skill.HasLimitedUses)
            {
                state += " · utilisations : " + Mathf.Max(0, usesLeft) + " / " + skill.UsesPerMission;
            }
            return state;
        }

        private static void AppendPassive(StringBuilder text, PassiveData passive)
        {
            if (passive == null)
            {
                text.Append("aucun\n");
                return;
            }
            text.Append("<b>").Append(passive.DisplayName).Append("</b>\n");
            if (!string.IsNullOrEmpty(passive.Description))
            {
                text.Append("<color=").Append(NoteColor).Append('>').Append(passive.Description).Append("</color>\n");
            }
        }
    }
}
