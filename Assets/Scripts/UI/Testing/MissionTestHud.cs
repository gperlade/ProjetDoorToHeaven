using System;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI.Testing
{
    /// <summary>
    /// OUTIL DE TEST (étape 117) : boutons d'essai à droite du menu pause, en mission seulement. Ils servent à voir la suite (rapport, blessés,
    /// butin, répit…) sans jouer toute la mission. À retirer avec le dossier Testing, et la ligne MissionTestHud de PauseMenuHud.
    /// </summary>
    public sealed class MissionTestHud : MonoBehaviour
    {
        private const float Width = 330f;
        private const float RowHeight = 54f;
        private const float RowStep = 62f;
        private static readonly Color TestColor = new Color(0.38f, 0.18f, 0.48f, 1f);
        private int rows;

        /// <summary>Crée les boutons dans le menu pause. close : ferme le menu (le temps du combat reprend) avant d'agir.</summary>
        public static void Create(GameObject pausePanel, Button model, Action close)
        {
            if (pausePanel == null || model == null)
            {
                return;
            }
            var hud = pausePanel.AddComponent<MissionTestHud>();
            hud.Add(model, "TestWinButton", "GAGNER (TEST)", close, Win);
            hud.Add(model, "TestLoseButton", "PERDRE (TEST)", close, Lose);
            hud.Add(model, "TestLastEnemyButton", "UN SEUL ENNEMI (TEST)", close, () => Eliminate(1));
            hud.Add(model, "TestRefillButton", "ÉQUIPE À NEUF (TEST)", close, Refill);
            hud.Add(model, "TestLootButton", "UN BUTIN AU SOL (TEST)", close, DropLoot);
        }

        private void Add(Button model, string buttonName, string text, Action close, Action act)
        {
            Button button = RuntimeUi.CloneButton(model, transform, buttonName, text);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0.5f);
            rect.anchoredPosition = new Vector2(-40f, 100f - rows * RowStep);
            rect.sizeDelta = new Vector2(Width, RowHeight);
            button.image.color = TestColor;
            button.interactable = true;
            Text label = button.GetComponentInChildren<Text>(true);
            label.fontSize = 20;
            button.onClick.AddListener(() =>
            {
                close();
                act();
            });
            rows++;
        }

        /// <summary>Tous les ennemis tombent, réserves comprises : la zone est sécurisée, avec son butin.</summary>
        public static void Win() => Eliminate(0);

        /// <summary>Élimine les ennemis sauf quelques-uns. Les soldats se partagent les victoires (expérience).</summary>
        public static void Eliminate(int kept)
        {
            List<Unit> soldiers = Collect(UnitTeam.Player);
            soldiers.RemoveAll(soldier => soldier.IsCaptive || soldier.IsVehicle || !TargetFinder.IsInPlay(soldier));
            List<Unit> enemies = Collect(UnitTeam.Enemy);
            // Les réserves d'abord : l'ennemi gardé est de préférence déjà sur la carte.
            enemies.Sort((first, second) => second.IsInReserve.CompareTo(first.IsInReserve));
            for (int i = 0; i < enemies.Count - kept; i++)
            {
                if (enemies[i].IsInReserve || !enemies[i].TryGetComponent(out Health health))
                {
                    enemies[i].MarkEliminated();
                }
                else if (!health.IsDead)
                {
                    health.TakeDamage(health.Current, soldiers.Count > 0 ? soldiers[i % soldiers.Count] : null);
                }
            }
            FindAnyObjectByType<MissionController>()?.Reevaluate();
        }

        /// <summary>Tous les soldats tombent.</summary>
        public static void Lose()
        {
            foreach (Unit soldier in Collect(UnitTeam.Player))
            {
                if (!soldier.IsCaptive && soldier.TryGetComponent(out Health health) && !health.IsDead)
                {
                    health.TakeDamage(health.Current);
                }
            }
        }

        /// <summary>Points de vie, points d'action et munitions au maximum pour les soldats debout.</summary>
        public static void Refill()
        {
            foreach (Unit soldier in Collect(UnitTeam.Player))
            {
                if (!TargetFinder.IsInPlay(soldier))
                {
                    continue;
                }
                if (soldier.TryGetComponent(out Health health))
                {
                    health.Heal(health.Max);
                }
                if (soldier.TryGetComponent(out UnitActionPoints points))
                {
                    points.Refill();
                }
                if (soldier.TryGetComponent(out UnitAmmo ammo))
                {
                    ammo.Reload();
                }
            }
        }

                /// <summary>Un butin au hasard à trois cases ou plus d'un soldat (étape 167).</summary>
        public static void DropLoot()
        {
            var loot = FindAnyObjectByType<LootController>();
            TacticalGrid grid = FindAnyObjectByType<GridManager>()?.Grid;
            List<Unit> soldiers = Collect(UnitTeam.Player);
            if (loot == null || grid == null || soldiers.Count == 0 || loot.Drops.Count >= LootRules.MaxDrops)
            {
                return;
            }
            GridPosition from = soldiers[0].GridPosition;
            var free = new List<GridPosition>();
            for (int dz = -5; dz <= 5; dz++)
            {
                for (int dx = -5; dx <= 5; dx++)
                {
                    var cell = new GridPosition(from.X + dx, from.Z + dz);
                    if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) >= 3 && grid.TryGetCell(cell, out GridCell found) && found.IsWalkable && !found.IsOccupied)
                    {
                        free.Add(cell);
                    }
                }
            }
            if (free.Count > 0)
            {
                loot.Drop(free[UnityEngine.Random.Range(0, free.Count)], LootRules.Create((LootKind)UnityEngine.Random.Range(1, 4), 1));
            }
        }

private static List<Unit> Collect(UnitTeam team)
        {
            var units = new List<Unit>();
            foreach (Unit unit in FindObjectsByType<Unit>(FindObjectsInactive.Include))
            {
                if (unit.Team == team && !unit.IsEliminated && !unit.IsEvacuated && !unit.IsDetained)
                {
                    units.Add(unit);
                }
            }
            return units;
        }
    }
}
