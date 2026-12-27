using System.Globalization;
using System.Text;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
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
                text.Append(sheet.Grenade != null && sheet.Grenade.IsDevice ? "Objet : " : "Grenades : ").Append(sheet.Grenades).Append('\n');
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
                text.Append("Vue : ").Append(FormatCells(sheet.VisionRange))
                    .Append(sheet.VisionReducedByNight ? $" ({MissionConditionRules.GetDarkness(MissionConditions.Current)})\n" : "\n");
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
                AppendWeapon(text, sheet.Weapon, !sheet.IsEnemy, sheet.VisionReducedByNight ? sheet.VisionRange : float.PositiveInfinity);
                hasWeapon = true;
            }
            if (sheet.StowedWeapon != null)
            {
                AppendStowedWeapon(text, sheet);
            }
            if (sheet.WeaponModule.Length > 0)
            {
                text.Append("Pièce d'arme : ").Append(sheet.WeaponModule).Append('\n');
            }
            if (sheet.Grenades >= 0 && sheet.Grenade != null)
            {
                AppendGrenade(text, sheet.Grenade, sheet.Grenades);
                hasWeapon = true;
            }
            if (sheet.Gear.Length > 0)
            {
                text.Append(sheet.Gear).Append('\n'); // accessoire (étape 120)
            }
            if (!hasWeapon)
            {
                text.Append("aucune\n");
            }

            if (sheet.HasClass)
            {
                text.Append('\n');
                AppendSection(text, sheet.SpecialSkill != null || sheet.AncientSkill != null ? "COMPÉTENCES" : "COMPÉTENCE");
                AppendSkill(text, sheet.Skill, sheet.SkillRestTurns, sheet.SkillUsesLeft, sheet.SkillUsesMax, SkillHud.GetSlotKey(UnitSkills.ClassSlot));
                if (sheet.SpecialSkill != null)
                {
                    AppendSkill(text, sheet.SpecialSkill, sheet.SpecialSkillRestTurns, sheet.SpecialSkillUsesLeft, sheet.SpecialSkillUsesMax,
                        SkillHud.GetSlotKey(UnitSkills.SpecialSlot));
                }
                if (sheet.AncientSkill != null)
                {
                    AppendSkill(text, sheet.AncientSkill, sheet.AncientSkillRestTurns, sheet.AncientSkillUsesLeft, sheet.AncientSkillUsesMax,
                        SkillHud.GetSlotKey(UnitSkills.AncientSlot));
                }
                if (sheet.TreeSkills.Count > 0)
                {
                    text.Append('\n');
                    AppendSection(text, "ARBRE DE COMPÉTENCES");
                    if (!string.IsNullOrEmpty(sheet.Specialization))
                    {
                        text.Append("Spécialisation : <b>").Append(sheet.Specialization).Append("</b>\n");
                    }
                    text.Append("<color=").Append(NoteColor).Append('>').Append(string.Join(" · ", sheet.TreeSkills)).Append("</color>\n");
                }

                text.Append('\n');
                AppendSection(text, "PASSIF");
                AppendPassive(text, sheet.Passive);
            }

            if (sheet.IsEnemy && (sheet.EnemyTraits.Length > 0 || sheet.EnemyDescription.Length > 0))
            {
                text.Append('\n');
                AppendSection(text, "CAPACITÉS");
                if (sheet.EnemyTraits.Length > 0)
                {
                    text.Append(sheet.EnemyTraits).Append('\n');
                }
                if (sheet.EnemyDescription.Length > 0)
                {
                    text.Append("<color=").Append(NoteColor).Append('>').Append(sheet.EnemyDescription).Append("</color>\n");
                }
                if (sheet.EnemyAdvice.Length > 0)
                {
                    text.Append("<b>Conseil :</b> ").Append(sheet.EnemyAdvice).Append('\n');
                }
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
            if (sheet.VeilTurns > 0)
            {
                text.Append("Voilé : invisible à plus de ").Append(UnitVeil.RevealRadius).Append(" cases, ").Append(FieldDeviceRules.FormatTurns(sheet.VeilTurns))
                    .Append(" ; attaquer ou être blessé l'éteint\n");
            }
            if (sheet.NishtaTurns > 0)
            {
                text.Append("Sous Nish'ta : tire sur ses camarades encore ").Append(FieldDeviceRules.FormatTurns(sheet.NishtaTurns))
                    .Append(" ; le secouer, le toucher au zat ou abattre le prêtre le libère\n");
            }
            if (sheet.IsStunned)
            {
                text.Append("Assommé : perd son prochain tour ; un second tir de zat'nik'tel le neutralise\n");
            }
            if (sheet.ShieldMax > 0)
            {
                text.Append("Bouclier personnel : ").Append(sheet.ShieldPoints).Append(" / ").Append(sheet.ShieldMax)
                    .Append(sheet.ShieldPoints > 0 ? " (arrête les tirs et les explosions)" : " (tombé)").Append('\n');
            }
            if (sheet.IsSuppressed)
            {
                text.Append("Sous suppression : ").Append(FormatSigned(-sheet.SuppressionAimPenalty))
                    .Append(" en visée, ne peut pas se déplacer\n");
            }
            if (!string.IsNullOrEmpty(sheet.Morale))
            {
                text.Append(sheet.Morale).Append('\n');
            }
            if (!string.IsNullOrEmpty(sheet.Bond))
            {
                text.Append(sheet.Bond).Append('\n');
            }
            foreach (ActiveBuff buff in sheet.Buffs)
            {
                text.Append(FormatBuff(buff)).Append('\n');
            }
            return text.Length == 0 ? "aucun" : text.ToString().TrimEnd('\n');
        }

        private static void AppendSection(StringBuilder text, string title)
        {
            text.Append("<color=").Append(SectionColor).Append("><b>").Append(title).Append("</b></color>\n");
        }

        /// <summary>Arme qui n'est pas en main, en une ligne : « Zat'nik'tel (en réserve, 3/3) : dégâts 1, portée 12 ».</summary>
        private static void AppendStowedWeapon(StringBuilder text, UnitDetailsSheet sheet)
        {
            WeaponData weapon = sheet.StowedWeapon;
            text.Append("<b>").Append(weapon.DisplayName).Append("</b> (en réserve, ")
                .Append(weapon.InfiniteAmmo ? "∞" : sheet.StowedRounds + "/" + sheet.StowedMagazine).Append(") : dégâts ").Append(weapon.MinDamage);
            if (weapon.MaxDamage != weapon.MinDamage)
            {
                text.Append(" à ").Append(weapon.MaxDamage);
            }
            text.Append(", portée ").Append(Mathf.RoundToInt(weapon.Range)).Append('\n');
        }

        /// <summary>Une arme et ses particularités. sightRange : distance de vue ; si elle est plus courte que la portée (la nuit), elle est indiquée.</summary>
        private static void AppendWeapon(StringBuilder text, WeaponData weapon, bool showMelee, float sightRange)
        {
            text.Append("<b>").Append(weapon.DisplayName).Append("</b> : dégâts ").Append(weapon.MinDamage);
            if (weapon.MaxDamage != weapon.MinDamage)
            {
                text.Append(" à ").Append(weapon.MaxDamage);
            }
            text.Append(", portée ").Append(FormatCells(weapon.Range));
            if (sightRange * weapon.SightMultiplier < weapon.Range)
            {
                // Étape 40c : on ne tire pas au-delà de sa vue.
                text.Append(" (").Append(FormatCells(sightRange * weapon.SightMultiplier)).Append(" : ")
                    .Append(MissionConditionRules.GetDarkness(MissionConditions.Current)).Append(')');
            }
            text.Append('\n');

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
            if (weapon.StunsTarget)
            {
                text.Append(" · assomme, puis neutralise");
            }
            if (weapon.CloseRangeBonus != 0)
            {
                text.Append(" · ").Append(FormatSigned(weapon.CloseRangeBonus)).Append(" à ")
                    .Append(FormatCells(weapon.CloseRangeCells)).Append(" ou moins");
            }
            if (weapon.ShotCost > 1)
            {
                text.Append(" · un tir prend ").Append(weapon.ShotCost).Append(" points d'action"); // étape 132
            }
            if (weapon.MovementModifier != 0)
            {
                text.Append(" · ").Append(FormatSigned(weapon.MovementModifier)).Append(" case par déplacement");
            }
            text.Append("</color>\n");
            if (!showMelee)
            {
                return; // ennemis : leur attaque au contact est dans CAPACITÉS
            }
            MeleeAttack melee = MeleeRules.FromWeapon(weapon);
            text.Append("<color=").Append(NoteColor).Append(">Au contact (touche ").Append(ControlsCatalog.GetKeys("Tactical/Melee")).Append(") : ").Append(melee.Name).Append(", ")
                .Append(melee.MinDamage).Append(melee.MaxDamage != melee.MinDamage ? " à " + melee.MaxDamage : string.Empty)
                .Append(" dégâts</color>\n");
        }

        /// <summary>Portée d'un lancer dans cette mission (étape 93 : plus loin en faible gravité).</summary>
        private static float GetThrowRange(GrenadeData grenade) => grenade.ThrowRange + MissionConditionRules.GetThrowBonus(MissionConditions.Current);

        private static void AppendGrenade(StringBuilder text, GrenadeData grenade, int remaining)
        {
            if (grenade.IsInstant)
            {
                text.Append("<b>").Append(grenade.DisplayName).Append("</b> × ").Append(remaining).Append(" : ").Append(grenade.FormatStats()).Append('\n');
                return;
            }
            if (grenade.IsDevice)
            {
                text.Append("<b>").Append(grenade.DisplayName).Append("</b> × ").Append(remaining).Append(" : ").Append(grenade.FormatStats())
                    .Append(", portée ").Append(FormatCells(GetThrowRange(grenade))).Append('\n');
                return;
            }
            int zone = grenade.BlastRadius * 2 + 1;
            text.Append("<b>").Append(grenade.DisplayName).Append("</b> × ").Append(remaining).Append(" : ")
                .Append(grenade.StunsVictims ? "assomme" : "dégâts " + grenade.Damage)
                .Append(", zone ").Append(zone).Append(" × ").Append(zone).Append(grenade.LeavesFire ? ", puis " + grenade.FormatFire() : string.Empty)
                .Append(", portée ").Append(FormatCells(GetThrowRange(grenade))).Append('\n');
        }

        /// <summary>Effet temporaire d'une compétence (étape 37) : « Bouclier personnel : +25 en défense ».</summary>
        public static string FormatBuff(ActiveBuff buff)
        {
            switch (buff.Type)
            {
                case BuffType.Aim:
                    return buff.Label + " : " + FormatSigned(buff.Value) + " en visée";
                case BuffType.Defense:
                    return buff.Label + " : " + FormatSigned(buff.Value) + " en défense";
                default:
                    string text = buff.Label + " : les tirs contre lui ont " + FormatSigned(buff.Value) + " pour toucher";
                    return buff.Secondary > 0 ? text + " et " + FormatSigned(buff.Secondary) + " % de critique" : text;
            }
        }

        private static void AppendSkill(StringBuilder text, SkillData skill, int restTurns, int usesLeft, int usesMax, string key)
        {
            if (skill == null)
            {
                text.Append("aucune\n");
                return;
            }

            text.Append("<b>").Append(skill.DisplayName).Append("</b> (").Append(key).Append(") : ")
                .Append(FormatSkillState(skill, restTurns, usesLeft, usesMax)).Append('\n');
            if (!string.IsNullOrEmpty(skill.Description))
            {
                text.Append("<color=").Append(NoteColor).Append('>').Append(skill.Description).Append("</color>\n");
            }
        }

        /// <summary>État de la compétence : « prête », « repos : 2 tours », suivi des utilisations restantes si elles sont limitées.</summary>
        public static string FormatSkillState(SkillData skill, int restTurns, int usesLeft)
        {
            return FormatSkillState(skill, restTurns, usesLeft, skill != null ? skill.UsesPerMission : 0);
        }

        /// <summary>État de la compétence, avec le nombre d'utilisations par mission compétences de l'arbre comprises.</summary>
        public static string FormatSkillState(SkillData skill, int restTurns, int usesLeft, int usesMax)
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
                state += " · utilisations : " + Mathf.Max(0, usesLeft) + " / " + Mathf.Max(usesMax, skill.UsesPerMission);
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
