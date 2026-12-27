using System;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Bilan du tour ennemi (étape 172) : ce que l'escouade a perdu pendant que l'ennemi jouait, en une ligne, au début de notre tour. On compare
    /// l'état de chaque soldat avant et après ; rien n'est écrit quand le tour a été calme.
    /// </summary>
    public sealed class EnemyTurnRecap
    {
        /// <summary>Au-delà, les autres soldats sont seulement comptés : la ligne doit se lire d'un coup d'œil.</summary>
        public const int MaxNames = 3;

        private sealed class Before
        {
            public int Health;
            public bool Stunned;
        }

        private readonly Dictionary<Unit, Before> soldiers = new Dictionary<Unit, Before>();
        private readonly List<Unit> enemies = new List<Unit>();
        private int fallen;

        /// <summary>Début du tour ennemi : l'état de chacun.</summary>
        public void Begin(IEnumerable<Unit> units)
        {
            Clear();
            foreach (Unit unit in units)
            {
                if (unit == null || !TargetFinder.IsInPlay(unit))
                {
                    continue;
                }
                if (unit.Team == UnitTeam.Player)
                {
                    soldiers[unit] = new Before { Health = GetHealth(unit), Stunned = UnitStun.IsStunned(unit) };
                }
                else
                {
                    enemies.Add(unit);
                    unit.Eliminated += OnEnemyEliminated;
                }
            }
        }

        /// <summary>Début de notre tour : la ligne à lire, ou un texte vide si rien n'a changé.</summary>
        public string End()
        {
            var losses = new List<(int Gravity, string Text)>();
            foreach (KeyValuePair<Unit, Before> entry in soldiers)
            {
                Unit unit = entry.Key;
                if (unit == null || unit.IsEvacuated)
                {
                    continue;
                }
                int lost = entry.Value.Health - GetHealth(unit);
                if (unit.IsDowned || unit.IsEliminated)
                {
                    losses.Add((unit.IsEliminated ? 1000 : 900, unit.DisplayName + (unit.IsEliminated ? " : mort au combat" : " à terre")));
                }
                else if (lost > 0 || (UnitStun.IsStunned(unit) && !entry.Value.Stunned))
                {
                    bool stunned = UnitStun.IsStunned(unit) && !entry.Value.Stunned;
                    losses.Add((lost + (stunned ? 100 : 0), unit.DisplayName + (stunned ? " assommé" : string.Empty) + (lost > 0 ? $" −{lost} PV" : string.Empty)));
                }
            }
            losses.Sort((a, b) => b.Gravity.CompareTo(a.Gravity));
            string text = Format(losses.ConvertAll(loss => loss.Text), fallen);
            Clear();
            return text;
        }

        /// <summary>Un ennemi tombé hors de notre vue n'est pas annoncé : le bilan n'en sait pas plus que le joueur.</summary>
        private void OnEnemyEliminated(Unit enemy) => fallen += UnitVisibility.IsVisibleToPlayer(enemy) ? 1 : 0;

        /// <summary>Oublie le tour en cours (aussi quand la mission se ferme).</summary>
        public void Clear()
        {
            foreach (Unit enemy in enemies)
            {
                if (enemy != null)
                {
                    enemy.Eliminated -= OnEnemyEliminated;
                }
            }
            enemies.Clear();
            soldiers.Clear();
            fallen = 0;
        }

        /// <summary>« TOUR ENNEMI : Moreau à terre, Sato −3 PV ; 1 ennemi éliminé ». Le plus grave d'abord.</summary>
        public static string Format(IReadOnlyList<string> losses, int fallenEnemies)
        {
            int count = losses != null ? losses.Count : 0;
            var parts = new List<string>(2);
            if (count > 0)
            {
                var names = new List<string>(MaxNames + 1);
                for (int i = 0; i < Math.Min(count, MaxNames); i++)
                {
                    names.Add(losses[i]);
                }
                if (count > MaxNames)
                {
                    int others = count - MaxNames;
                    names.Add(others > 1 ? $"{others} autres touchés" : "1 autre touché");
                }
                parts.Add(string.Join(", ", names));
            }
            if (fallenEnemies > 0)
            {
                parts.Add(fallenEnemies > 1 ? $"{fallenEnemies} ennemis éliminés" : "1 ennemi éliminé");
            }
            return parts.Count > 0 ? "TOUR ENNEMI : " + string.Join(" ; ", parts) : string.Empty;
        }

        private static int GetHealth(Unit unit) => unit.TryGetComponent(out Health health) ? health.Current : 0;
    }
}
