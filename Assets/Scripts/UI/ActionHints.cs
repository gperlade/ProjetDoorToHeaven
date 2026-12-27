using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Textes des info-bulles de la mission (étape 152) : ce que fait un bouton, son coût, et la raison pour laquelle il est grisé.
    /// Les raisons suivent les mêmes conditions que les contrôleurs, dans l'ordre où le joueur peut y remédier. Une touche s'écrit {Tactical/…}.
    /// </summary>
    internal static class ActionHints
    {
        internal const string NotYourTurn = "ce n'est pas votre tour.";
        internal const string OtherAction = "une autre action est en cours (Échap pour l'annuler).";
        internal const string NoSoldier = "choisissez d'abord un soldat.";
        internal const string Carrying = "il porte un blessé.";
        internal const string Moving = "un soldat se déplace.";
        internal const string NoPoints = "il n'a plus de point d'action.";
        internal const string EmptyWeapon = "son arme est vide.";
        internal const string FullMagazine = "le chargeur est plein.";
        internal const string NoCover = "aucune couverture à côté de lui.";
        private const string AllPoints = "Coût : tous ses points d'action restants.";

        /// <summary>Titre en gras, explication, coût, puis la raison en couleur si le bouton est grisé (vide : aucune).</summary>
        internal static string Compose(string title, string body, string cost, string reason)
        {
            string text = $"<b>{title}</b>\n{body}" + (string.IsNullOrEmpty(cost) ? string.Empty : "\n<color=#9FC7E8>" + cost + "</color>")
                + (string.IsNullOrEmpty(reason) ? string.Empty : "\n<color=#FF9A7A>Impossible : " + reason + "</color>");
            return ControlsCatalog.Format(text);
        }

        internal static string FormatCost(int points) => points <= 0 ? "Gratuit." : $"Coût : {points} point{(points > 1 ? "s" : string.Empty)} d'action.";

        /// <summary>Ce qui empêche d'agir, quelle que soit l'action : le tour, le mode, le soldat (vide : rien).</summary>
        internal static string GetCommonReason(Unit unit, bool isPlayerTurn, TacticalMode mode, IReadOnlyList<Unit> squad)
        {
            if (!isPlayerTurn)
            {
                return NotYourTurn;
            }
            if (mode != TacticalMode.Move)
            {
                return OtherAction;
            }
            if (unit == null || !unit.IsPlacedOnGrid)
            {
                return NoSoldier;
            }
            for (int i = 0; squad != null && i < squad.Count; i++)
            {
                if (squad[i] != null && squad[i].TryGetComponent(out UnitMovement movement) && movement.IsMoving)
                {
                    return Moving;
                }
            }
            return unit.IsCarrying ? Carrying : string.Empty;
        }

        /// <summary>Manque de points d'action (vide : il en a assez).</summary>
        internal static string GetPointsReason(Unit unit, int cost)
        {
            if (cost <= 0 || (unit.TryGetComponent(out UnitActionPoints points) && points.CanSpend(cost)))
            {
                return string.Empty;
            }
            return points == null || points.Current == 0 ? NoPoints : $"il faut {cost} points d'action, il lui en reste {points.Current}.";
        }

        internal static string GetShotReason(Unit unit, int cost)
        {
            return !unit.TryGetComponent(out Combatant combatant) || combatant.Weapon == null ? "il n'a pas d'arme."
                : !UnitAmmo.HasAmmo(unit) ? EmptyWeapon : GetPointsReason(unit, cost);
        }

        internal static string GetOverwatchReason(Unit unit, int cost)
        {
            return unit.TryGetComponent(out UnitOverwatch overwatch) && overwatch.IsActive ? "il est déjà en vigilance." : GetShotReason(unit, cost);
        }

        internal static string GetReloadReason(Unit unit, int cost)
        {
            return !unit.TryGetComponent(out UnitAmmo ammo) || ammo.IsFull ? FullMagazine
                : !ammo.IsReloadable ? "cette arme n'a qu'un chargeur pour la mission." : GetPointsReason(unit, cost);
        }

        internal static string GetHunkerReason(Unit unit, TacticalGrid grid)
        {
            return unit.IsVehicle ? "une machine ne se baisse pas."
                : unit.TryGetComponent(out UnitHunker hunker) && hunker.IsActive ? "il est déjà à l'abri."
                : grid != null && !CoverEvaluator.HasAnyCover(grid, unit.GridPosition) ? NoCover : GetPointsReason(unit, 1);
        }

        internal static string GetGrenadeReason(Unit unit, GrenadeData item, int left, bool hasPatient)
        {
            return left <= 0 ? "il n'en a plus."
                : item.IsWorn && UnitVeil.IsVeiled(unit) ? "il est déjà invisible."
                : item.Deploys == FieldDeviceKind.Medkit && !hasPatient ? "personne à soigner à côté de lui." : GetPointsReason(unit, 1);
        }

        internal static string GetSkillReason(Unit unit, UnitSkills skills, int slot, int cost, int turn)
        {
            SkillData skill = skills.GetSkill(slot);
            int rest = skills.GetRestTurnsLeft(slot, turn);
            if (skills.GetUsesLeft(slot) == 0)
            {
                return "il l'a déjà utilisée dans cette mission.";
            }
            if (rest > 0)
            {
                return $"en repos, encore {rest} tour{(rest > 1 ? "s" : string.Empty)}.";
            }
            string points = GetPointsReason(unit, cost);
            if (points.Length > 0)
            {
                return points;
            }
            switch (skill.Kind)
            {
                case SkillKind.AssaultMove:
                    return !UnitAmmo.HasAmmo(unit) ? EmptyWeapon : UnitSuppression.GetPenalty(unit) > 0 ? "il est sous le feu, il ne peut pas se déplacer."
                        : ShotController.GetShotCost(unit) > 1 ? "cette arme ne tire pas en courant." : string.Empty;
                case SkillKind.Suppression:
                case SkillKind.AimedShot:
                    return !UnitAmmo.HasAmmo(unit) ? EmptyWeapon : string.Empty;
                case SkillKind.Mark:
                case SkillKind.AncientWave:
                case SkillKind.Meditation:
                case SkillKind.Rally:
                    return string.Empty;
                case SkillKind.SecondWind:
                    return "il a déjà tous ses points d'action.";
                default:
                    return "personne à aider pour l'instant.";
            }
        }

        internal static string GetGroupReason(SquadMoveBlock block)
        {
            switch (block)
            {
                case SquadMoveBlock.NotYourTurn: return NotYourTurn;
                case SquadMoveBlock.EnemyInView: return "un ennemi est en vue, chacun doit être déplacé avec soin.";
                case SquadMoveBlock.NobodyCanMove: return "plus personne ne peut se déplacer.";
                default: return string.Empty;
            }
        }

        // ------------------------------------------------------------------
        // Textes de chaque bouton
        // ------------------------------------------------------------------

        internal static string FormatShot(int cost, string reason) => Compose("TIRER ({Tactical/AimMode})",
            "Viser un ennemi en vue. Les chances de toucher et les dégâts s'affichent avant de confirmer.", FormatCost(cost), reason);

        internal static string FormatOverwatch(string reason) => Compose("VIGILANCE ({Tactical/Overwatch})",
            "Surveiller une direction : il tirera sur le premier ennemi qui bouge devant lui pendant le tour adverse.", AllPoints, reason);

        internal static string FormatHunker(string reason) => Compose("ABRI ({Tactical/HunkerDown})",
            "Se baisser derrière sa couverture : jusqu'à votre prochain tour, l'ennemi a encore 20 % de chances en moins de le toucher, sauf de flanc.",
            AllPoints, reason);

        internal static string FormatReload(int cost, string reason) => Compose("RECHARGER ({Tactical/Reload})", "Remplir le chargeur.", FormatCost(cost), reason);

        internal static string FormatGrenade(GrenadeData item, string reason) => Compose(FieldDeviceRules.GetButtonName(item.Deploys) + " ({Tactical/Grenade})",
            $"{item.DisplayName} : {item.FormatStats()}." + (item.IsDevice || item.IsInstant ? string.Empty : " Touche toujours, vos soldats aussi, et ignore les couvertures."),
            FormatCost(1), reason);

        internal static string FormatMelee(string reason) => Compose("CORPS À CORPS ({Tactical/Melee})",
            "Frapper l'ennemi à côté de lui. Le coup touche toujours, et une couverture n'y fait rien.", FormatCost(MeleeRules.ActionCost), reason);

        internal static string FormatStabilize(string reason) => Compose("STABILISER ({Tactical/Stabilize})",
            "Relever le soldat à terre à côté de lui, avec 1 point de vie.", FormatCost(1), reason);

        internal static string FormatSwap(string weapon, string reason) => Compose("CHANGER D'ARME ({Tactical/SwapWeapon})",
            $"Prendre l'autre arme : {weapon}. L'arme de poing n'a qu'un chargeur pour toute la mission.", "Gratuit, tant qu'il lui reste un point d'action.", reason);

        internal static string FormatSkill(SkillData skill, int slot, int cost, int cooldown, int usesLeft, string reason)
        {
            string limits = FormatCost(cost) + (cooldown > 0 ? $" Repos : {cooldown} tour{(cooldown > 1 ? "s" : string.Empty)}." : string.Empty)
                + (usesLeft > 0 ? $" Encore {usesLeft} fois dans cette mission." : string.Empty);
            return Compose($"{skill.DisplayName.ToUpperInvariant()} ({SkillHud.GetSlotKey(slot)})", skill.Description, limits, reason);
        }

        internal static string FormatGroup(string reason) => Compose("GROUPE ({Tactical/GroupMove})",
            "Envoyer toute l'escouade autour d'une case, d'un seul {Tactical/MoveOrder}. Les repères montrent la place de chacun.",
            "Coût : le même que des déplacements séparés.", reason);

        internal static string FormatWatchAll(string reason) => Compose("VIGILANCE POUR TOUS ({Tactical/WatchAll}, deux fois)",
            "Mettre en vigilance tous ceux qui le peuvent, vers l'ennemi le plus proche ou l'avant de la caméra.", AllPoints, reason);

        internal static string FormatAirSupport(AirSupportPhase phase, string reason) => Compose("APPUI F-302 ({Tactical/AirSupport})",
            "Désigner une bande de 12 × 3 cases. Le F-302 la mitraille à la fin du tour : tous ceux qui s'y trouvent sont touchés, sauf sous un toit.",
            FormatCost(AirSupportRules.ActionCost) + " Une fois par mission.",
            phase == AirSupportPhase.Called ? "il est déjà en route." : phase == AirSupportPhase.Done ? "il est rentré à la base." : reason);

        /// <param name="exposed">Soldats à découvert en ce moment (étape 173) : dernier moment pour les déplacer.</param>
        internal static string FormatEndTurn(int stillActive, int exposed = 0) => Compose("FIN DE TOUR ({Tactical/EndTurn})", "L'ennemi joue ensuite, puis vos soldats retrouvent leurs points d'action.",
            (stillActive == 0 ? "Plus personne ne peut agir." : stillActive == 1 ? "1 soldat peut encore agir." : $"{stillActive} soldats peuvent encore agir.")
            + (exposed == 0 ? string.Empty : exposed == 1 ? "\n1 soldat est à découvert." : $"\n{exposed} soldats sont à découvert."), string.Empty);

        // ------------------------------------------------------------------
        // Vignettes de l'escouade
        // ------------------------------------------------------------------

        // ------------------------------------------------------------------
        // Ennemis en vue (étape 153)
        // ------------------------------------------------------------------

        /// <summary>Un ennemi en quelques lignes : son type, sa vie, ce que le soldat sélectionné peut contre lui, son état, et ce que fait le clic.</summary>
        internal static string FormatEnemy(EnemiesInViewHud.Entry entry)
        {
            Unit enemy = entry.Enemy;
            EnemyTypeData type = UnitEnemyType.GetData(enemy);
            bool hasOwnName = type == null || enemy.DisplayName.Contains(type.DisplayName);
            var lines = new List<string> { $"<b>{enemy.DisplayName}{(hasOwnName ? string.Empty : " — " + type.DisplayName)}</b>" };
            string health = FormatHealth(enemy);
            if (health.Length > 0)
            {
                lines.Add(health);
            }
            lines.Add(FormatReach(entry));
            string state = FormatEnemyState(SquadTileStatus.GetState(enemy));
            if (state.Length > 0)
            {
                lines.Add("<color=#FFD88A>" + state + "</color>");
            }
            lines.Add("<size=14><color=#A8B4C0>" + (entry.Reach == EnemiesInViewHud.Reach.Shootable ? "Clic : le viser" : "Clic : le montrer") + "</color></size>");
            return string.Join("\n", lines);
        }

        internal static string FormatReach(EnemiesInViewHud.Entry entry)
        {
            string distance = entry.Distance == 1 ? "à 1 case" : $"à {entry.Distance} cases";
            switch (entry.Reach)
            {
                case EnemiesInViewHud.Reach.Shootable:
                    return $"{entry.HitChance} % de le toucher, {distance}" + (entry.IsFlanked ? "\n<color=#FFD24A>Pris de flanc : sa couverture ne le protège pas.</color>" : string.Empty);
                case EnemiesInViewHud.Reach.Useless: return $"Arme sans effet sur lui, {distance}";
                case EnemiesInViewHud.Reach.TooFar: return $"Hors de portée, {distance}";
                default: return "Ce soldat ne le voit pas" + (entry.Distance > 0 ? ", " + distance : string.Empty);
            }
        }

        private static string FormatEnemyState(SquadTileStatus.State state)
        {
            switch (state)
            {
                case SquadTileStatus.State.Stunned: return "Assommé : il ne peut rien faire, et peut être capturé.";
                case SquadTileStatus.State.Shaken: return "Secoué.";
                case SquadTileStatus.State.Suppressed: return "Sous votre feu : il vise mal et ne bouge pas.";
                case SquadTileStatus.State.Overwatch: return "En vigilance : il tirera sur le premier qui bouge devant lui.";
                case SquadTileStatus.State.Hunkered: return "À l'abri : sa couverture le protège mieux.";
                default: return string.Empty;
            }
        }

        private static string FormatHealth(Unit unit)
        {
            if (!unit.TryGetComponent(out Health health))
            {
                return string.Empty;
            }
            string line = $"Vie {health.Current}/{health.Max}";
            line += unit.TryGetComponent(out UnitArmor armor) && armor.Current > 0 ? $"   Armure {armor.Current}" : string.Empty;
            return line + (unit.TryGetComponent(out UnitEnergyShield shield) && shield.Current > 0 ? $"   Bouclier {shield.Current}" : string.Empty);
        }

        /// <summary>Ce que veut dire l'état écrit sur la vignette (vide : rien de particulier).</summary>
        internal static string FormatState(SquadTileStatus.State state)
        {
            switch (state)
            {
                case SquadTileStatus.State.Stunned: return "Assommé : il ne peut rien faire ce tour-ci.";
                case SquadTileStatus.State.Aimed: return "Visé : un tireur d'élite tirera sur lui au début du tour ennemi. Sortez-le de sa vue.";
                case SquadTileStatus.State.Shaken: return "Secoué : 1 point d'action de moins et −10 en visée ce tour-ci.";
                case SquadTileStatus.State.Suppressed: return "Sous le feu : visée très réduite, et il ne peut pas se déplacer. Éliminer le tireur le libère.";
                case SquadTileStatus.State.EmptyWeapon: return "Arme vide : recharger ({Tactical/Reload}), ou prendre l'autre arme ({Tactical/SwapWeapon}).";
                case SquadTileStatus.State.Veiled: return "Invisible : personne ne le voit à plus de 4 cases, tant qu'il n'attaque pas.";
                case SquadTileStatus.State.Overwatch: return "En vigilance : il tirera sur le premier ennemi qui bouge devant lui.";
                case SquadTileStatus.State.Hunkered: return "À l'abri : sa couverture le protège mieux jusqu'à votre prochain tour.";
                case SquadTileStatus.State.Exposed: return "À découvert : un ennemi en vue peut tirer sur lui, et aucune couverture ne le protège de ce côté.";
                default: return string.Empty;
            }
        }

        /// <summary>Un soldat en quelques lignes, sans le sélectionner.</summary>
        internal static string FormatSoldier(Unit unit)
        {
            if (unit == null)
            {
                return string.Empty;
            }
            string name = UnitRank.GetRankedName(unit) + (unit.TryGetComponent(out UnitClass unitClass) && !string.IsNullOrEmpty(unitClass.DisplayName) ? " — " + unitClass.DisplayName : string.Empty);
            var lines = new List<string> { $"<b>{name}</b>" };
            if (unit.TryGetComponent(out Health _) && !unit.IsDowned && !unit.IsEliminated)
            {
                lines.Add(FormatHealth(unit));
                if (unit.TryGetComponent(out Combatant combatant) && combatant.Weapon != null)
                {
                    lines.Add(combatant.Weapon.DisplayName + (unit.TryGetComponent(out UnitAmmo ammo) && !ammo.IsInfinite && ammo.Max > 0 ? $" {ammo.Current}/{ammo.Max}" : string.Empty));
                }
                if (unit.TryGetComponent(out UnitGrenades grenades) && grenades.Remaining > 0)
                {
                    lines.Add($"{grenades.Data.DisplayName} ×{grenades.Remaining}");
                }
                string state = FormatState(SquadTileStatus.GetState(unit));
                if (state.Length > 0)
                {
                    lines.Add("<color=#FFD88A>" + state + "</color>");
                }
            }
            else if (unit.IsDowned)
            {
                lines.Add("À terre : un soldat à côté de lui peut le stabiliser ({Tactical/Stabilize}) ou le porter ({Tactical/Interact}).");
            }
            lines.Add("<size=14><color=#A8B4C0>{Tactical/UnitDetails} : sa fiche complète</color></size>");
            return ControlsCatalog.Format(string.Join("\n", lines));
        }
    }
}
