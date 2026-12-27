using System;
using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// État d'un soldat sur sa vignette (étape 134) : points d'action, munitions, vie, et son nom ou ce qui lui arrive (vigilance, assommé…).
    /// Toute l'escouade se lit ainsi d'un coup d'œil, sans sélectionner chaque soldat. Ajouté par SquadListHud au démarrage ;
    /// caché sous le voile (éliminé, à terre, prisonnier…).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SquadTileStatus : MonoBehaviour
    {
        /// <summary>Ce que la vignette écrit à la place du nom ; du plus urgent au moins urgent.</summary>
        internal enum State { None, Stunned, Aimed, Shaken, Suppressed, EmptyWeapon, Veiled, Overwatch, Hunkered, Exposed }

        /// <summary>Valeurs affichées : la vignette n'est redessinée que si l'une d'elles change.</summary>
        internal readonly struct Summary : IEquatable<Summary>
        {
            public readonly int Health;
            public readonly int MaxHealth;
            public readonly int Shield;
            public readonly int Points;
            public readonly int MaxPoints;
            /// <summary>-1 : sans munitions à compter (bâton à énergie, pas d'arme).</summary>
            public readonly int Ammo;
            public readonly int MaxAmmo;
            public readonly State State;

            public Summary(int health, int maxHealth, int shield, int points, int maxPoints, int ammo, int maxAmmo, State state)
            {
                Health = health;
                MaxHealth = maxHealth;
                Shield = shield;
                Points = points;
                MaxPoints = maxPoints;
                Ammo = ammo;
                MaxAmmo = maxAmmo;
                State = state;
            }

            public bool Equals(Summary other)
            {
                return Health == other.Health && MaxHealth == other.MaxHealth && Shield == other.Shield && Points == other.Points
                    && MaxPoints == other.MaxPoints && Ammo == other.Ammo && MaxAmmo == other.MaxAmmo && State == other.State;
            }
        }

        private const float RefreshDelay = 0.1f;
        private const float PipSize = 12f;
        private const float PipStep = 16f;
        private const int MaxNameLength = 12;

        private static readonly Color PipColor = new Color(1f, 0.82f, 0.3f);
        private static readonly Color SpentColor = new Color(0.3f, 0.33f, 0.38f);
        private static readonly Color BarBackColor = new Color(0.02f, 0.03f, 0.04f, 0.9f);
        private static readonly Color StripColor = new Color(0.02f, 0.03f, 0.04f, 0.6f);
        private static readonly Color GoodColor = new Color(0.22f, 0.62f, 0.32f);
        private static readonly Color HurtColor = new Color(0.78f, 0.56f, 0.12f);
        private static readonly Color CriticalColor = new Color(0.8f, 0.2f, 0.16f);
        private static readonly Color NameColor = new Color(0.82f, 0.86f, 0.9f);
        private static readonly Color DangerColor = new Color(1f, 0.55f, 0.4f);
        private static readonly Color ReadyColor = new Color(0.45f, 0.95f, 1f);

        private readonly List<Image> pips = new List<Image>();
        private SquadListTile tile;
        private Unit unit;
        private Health health;
        private UnitActionPoints points;
        private UnitAmmo ammo;
        private RectTransform root;
        private Image healthFill;
        private Text healthLabel;
        private Text ammoLabel;
        private Text stateLabel;
        private Summary shown;
        private bool hasShown;
        private float nextRefresh;

        internal Summary Shown => shown;
        internal Text StateLabel => stateLabel;
        internal bool IsShown => root != null && root.gameObject.activeSelf;

        public static SquadTileStatus Attach(SquadListTile tile, Unit unit, Font font)
        {
            var status = tile.gameObject.AddComponent<SquadTileStatus>();
            status.tile = tile;
            status.unit = unit;
            unit.TryGetComponent(out status.health);
            unit.TryGetComponent(out status.points);
            unit.TryGetComponent(out status.ammo);
            status.Build(font);
            status.Refresh();
            return status;
        }

        /// <summary>Nom court : le nom entier s'il tient, sinon son dernier mot.</summary>
        internal static string FormatName(string unitName)
        {
            string name = (unitName ?? string.Empty).Trim();
            return name.Length <= MaxNameLength ? name : name.Substring(name.LastIndexOf(' ') + 1);
        }

        internal static string FormatState(State state)
        {
            switch (state)
            {
                case State.Stunned: return "ASSOMMÉ";
                case State.Aimed: return "VISÉ"; // étape 137
                case State.Shaken: return "SECOUÉ";
                case State.Suppressed: return "SOUS LE FEU";
                case State.EmptyWeapon: return "ARME VIDE";
                case State.Veiled: return "INVISIBLE";
                case State.Overwatch: return "VIGILANCE";
                case State.Hunkered: return "À L'ABRI";
                case State.Exposed: return "À DÉCOUVERT"; // étape 173
                default: return string.Empty;
            }
        }

        /// <summary>État le plus urgent d'un soldat (visible pour les tests).</summary>
        internal static State GetState(Unit unit)
        {
            if (UnitStun.IsStunned(unit))
            {
                return State.Stunned;
            }
            if (UnitPreparedShot.FindAgainst(unit) != null)
            {
                return State.Aimed;
            }
            if (unit.TryGetComponent(out UnitMorale morale) && morale.IsActive)
            {
                return State.Shaken;
            }
            if (UnitSuppression.GetPenalty(unit) > 0)
            {
                return State.Suppressed;
            }
            if (!UnitAmmo.HasAmmo(unit))
            {
                return State.EmptyWeapon;
            }
            if (UnitVeil.IsVeiled(unit))
            {
                return State.Veiled;
            }
            if (unit.TryGetComponent(out UnitOverwatch overwatch) && overwatch.IsActive)
            {
                return State.Overwatch;
            }
            if (unit.TryGetComponent(out UnitHunker hunker) && hunker.IsActive)
            {
                return State.Hunkered;
            }
            return SquadExposure.IsExposed(unit) ? State.Exposed : State.None; // en dernier : la case survolée a déjà prévenu
        }

        private static Color GetStateColor(State state)
        {
            return state == State.None ? NameColor : state >= State.Veiled && state != State.Exposed ? ReadyColor : DangerColor;
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextRefresh)
            {
                Refresh();
            }
        }

        /// <summary>Relit le soldat et ne redessine que ce qui a changé.</summary>
        internal void Refresh()
        {
            nextRefresh = Time.unscaledTime + RefreshDelay;
            bool visible = unit != null && health != null && !tile.HasOverlay;
            if (root.gameObject.activeSelf != visible)
            {
                root.gameObject.SetActive(visible);
            }
            if (!visible)
            {
                return;
            }
            bool counted = ammo != null && !ammo.IsInfinite && ammo.Max > 0;
            var summary = new Summary(health.Current, health.Max,
                unit.TryGetComponent(out UnitEnergyShield shield) ? shield.Current : 0,
                points != null ? points.Current : 0, points != null ? points.Max : 0,
                counted ? ammo.Current : -1, counted ? ammo.Max : -1, GetState(unit));
            if (!hasShown || !summary.Equals(shown))
            {
                hasShown = true;
                shown = summary;
                Draw();
            }
        }

        private void Draw()
        {
            float part = shown.MaxHealth > 0 ? Mathf.Clamp01((float)shown.Health / shown.MaxHealth) : 0f;
            healthFill.rectTransform.anchorMax = new Vector2(part, 1f);
            healthFill.color = part > 0.5f ? GoodColor : part > 0.25f ? HurtColor : CriticalColor;
            healthLabel.text = shown.Shield > 0 ? $"{shown.Health}/{shown.MaxHealth} <color=#7FD8FF>+{shown.Shield}</color>"
                : $"{shown.Health}/{shown.MaxHealth}";

            int count = Mathf.Max(shown.Points, shown.MaxPoints);
            while (pips.Count < count)
            {
                pips.Add(RuntimeUi.CreatePanel("ActionPoint_" + (pips.Count + 1), root, new Vector2(0f, 1f),
                    new Vector2(6f + pips.Count * PipStep, -6f), new Vector2(PipSize, PipSize), PipColor).GetComponent<Image>());
                pips[pips.Count - 1].raycastTarget = false;
            }
            for (int i = 0; i < pips.Count; i++)
            {
                pips[i].enabled = i < count;
                pips[i].color = i < shown.Points ? PipColor : SpentColor;
            }

            ammoLabel.enabled = shown.Ammo >= 0;
            ammoLabel.text = $"{Mathf.Max(0, shown.Ammo)}/{Mathf.Max(0, shown.MaxAmmo)}";
            ammoLabel.color = shown.Ammo <= 1 ? DangerColor : NameColor;

            stateLabel.text = shown.State == State.None ? FormatName(unit.DisplayName) : FormatState(shown.State);
            stateLabel.color = GetStateColor(shown.State);
        }

        private void Build(Font font)
        {
            root = RuntimeUi.CreatePanel("Status", transform, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, Color.clear);
            RuntimeUi.Stretch(root, Vector2.zero, Vector2.zero);
            root.GetComponent<Image>().enabled = false; // un simple cadre : les clics vont à la vignette
            tile.PlaceUnderOverlay(root);

            RectTransform strip = RuntimeUi.CreatePanel("StateStrip", root, new Vector2(0.5f, 0f), new Vector2(0f, 21f), new Vector2(88f, 17f), StripColor);
            strip.GetComponent<Image>().raycastTarget = false;
            stateLabel = RuntimeUi.CreateText("StateLabel", strip, font, 13, FontStyle.Bold, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);
            stateLabel.resizeTextForBestFit = true;
            stateLabel.resizeTextMinSize = 9;
            stateLabel.resizeTextMaxSize = 13;
            stateLabel.verticalOverflow = VerticalWrapMode.Truncate;

            RectTransform bar = RuntimeUi.CreatePanel("HealthBar", root, new Vector2(0.5f, 0f), new Vector2(0f, 4f), new Vector2(88f, 15f), BarBackColor);
            bar.GetComponent<Image>().raycastTarget = false;
            RectTransform fill = RuntimeUi.CreatePanel("Fill", bar, Vector2.zero, Vector2.zero, Vector2.zero, GoodColor);
            RuntimeUi.Stretch(fill, new Vector2(1f, 1f), new Vector2(-1f, -1f));
            healthFill = fill.GetComponent<Image>();
            healthFill.raycastTarget = false;
            healthLabel = RuntimeUi.CreateText("HealthLabel", bar, font, 12, FontStyle.Bold, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);

            ammoLabel = RuntimeUi.CreateText("AmmoLabel", root, font, 13, FontStyle.Bold, TextAnchor.UpperLeft, new Vector2(6f, 0f), new Vector2(0f, -22f));
        }
    }
}
