using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.Combat;
using DoorToHeaven.Units;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Journal du combat (étape 128) : ce que l'écran a montré, ligne par ligne, avec un titre par tour. Il ne sait rien de plus que le joueur : les
    /// annonces (EnemyActionAnnouncer) et les textes flottants (FloatingTextView) s'y écrivent quand ils s'affichent, brouillard de guerre compris.
    /// </summary>
    public static class CombatLog
    {
        /// <summary>Les plus anciennes lignes s'effacent au-delà : de quoi relire une douzaine de tours.</summary>
        public const int MaxLines = 160;

        private const string SoldierColor = "#8FC8FF";
        private const string EnemyColor = "#FF9C8A";
        private const string TitleColor = "#E0B45A";

        private static readonly List<string> lines = new List<string>();
        private static string pendingTitle = string.Empty;

        public static event Action Changed;

        public static IReadOnlyList<string> Lines => lines;

        /// <summary>Nouvelle mission : page blanche.</summary>
        public static void Clear()
        {
            lines.Clear();
            pendingTitle = string.Empty;
            Changed?.Invoke();
        }

        /// <summary>Titre du tour ; écrit seulement s'il s'y passe quelque chose.</summary>
        public static void BeginTurn(int turn, bool isPlayer)
        {
            pendingTitle = FormatTitle(turn, isPlayer);
        }

        public static string FormatTitle(int turn, bool isPlayer)
        {
            return $"<color={TitleColor}><b>TOUR {turn} — {(isPlayer ? "NOTRE ÉQUIPE" : "ENNEMI")}</b></color>";
        }

        public static void Add(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            if (pendingTitle.Length > 0)
            {
                Append(pendingTitle);
                pendingTitle = string.Empty;
            }
            Append(text);
            Changed?.Invoke();
        }

        private static void Append(string line)
        {
            if (lines.Count >= MaxLines)
            {
                lines.RemoveAt(0);
            }
            lines.Add(line);
        }

        public static string Format()
        {
            var text = new StringBuilder();
            foreach (string line in lines)
            {
                text.Append(text.Length > 0 ? "\n" : string.Empty).Append(line);
            }
            return text.ToString();
        }

        // ------------------------------------------------------------------
        // Lignes
        // ------------------------------------------------------------------

        /// <summary>Nom d'un personnage dans la couleur de son camp.</summary>
        public static string Name(Unit unit)
        {
            return unit == null ? "?" : $"<color={(unit.Team == UnitTeam.Player ? SoldierColor : EnemyColor)}>{unit.DisplayName}</color>";
        }

        /// <summary>« Moreau → Jaffa (65 %) : −4 — éliminé ». chance négative : inconnue ou déjà annoncée.</summary>
        public static void AddShot(Unit shooter, Unit target, string result, int chance)
        {
            Add($"{Name(shooter)} → {Name(target)}{(chance >= 0 ? $" ({chance} %)" : string.Empty)} : {result}{FormatFall(target)}");
        }

        /// <summary>« Jaffa : FEU −2 ».</summary>
        public static void AddEffect(Unit unit, string text)
        {
            Add($"{Name(unit)} : {text}{FormatFall(unit)}");
        }

        /// <summary>Ce que ce personnage est devenu : à terre, éliminé ; vide s'il est debout.</summary>
        public static string FormatFall(Unit unit)
        {
            return unit == null ? string.Empty : unit.IsDowned ? " — <b>à terre</b>"
                : unit.IsEliminated || (unit.TryGetComponent(out Health health) && health.IsDead) ? " — <b>éliminé</b>" : string.Empty;
        }
    }
}
