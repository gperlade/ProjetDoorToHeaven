using System;
using System.Collections.Generic;
using System.Text;
using DoorToHeaven.Campaign;
using DoorToHeaven.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Fenêtre INTERCEPTION (étape 138) : le combat de nos F-302 contre un al'kesh, passe après passe. Elle montre la coque de chacun, ce qui
    /// s'est passé à la dernière passe et les manœuvres possibles, avec leurs chances. Le calcul est dans AirFight ; la campagne ne change
    /// qu'à la fin du combat. Créée au lancement par FundingReportHud.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InterceptionHud : MonoBehaviour
    {
        private const int MaxFighters = 3;
        private const float WindowWidth = 1240f;
        private const float WindowHeight = 800f;
        private const float Margin = 24f;
        private const float BarHeight = 22f;
        private static readonly Vector2 ManeuverSize = new Vector2(286f, 104f);
        private static readonly Color ShadeColor = new Color(0f, 0f, 0f, 0.7f);
        private static readonly Color WindowColor = new Color(0.02f, 0.03f, 0.04f, 1f);
        private static readonly Color BoxColor = new Color(0.09f, 0.11f, 0.14f, 1f);
        private static readonly Color EmptyBarColor = new Color(0.2f, 0.22f, 0.25f, 1f);
        private static readonly Color ScoutBarColor = new Color(0.86f, 0.3f, 0.2f, 1f);
        private static readonly Color FighterBarColor = new Color(0.35f, 0.72f, 0.95f, 1f);
        private static readonly (AirManeuver maneuver, string label)[] Maneuvers =
        {
            (AirManeuver.Distance, "À DISTANCE"), (AirManeuver.Attack, "ATTAQUE"), (AirManeuver.CloseRun, "PASSE SERRÉE"), (AirManeuver.Missile, "MISSILE")
        };

        /// <summary>Un appareil à l'écran : son cadre, son texte et sa barre de coque.</summary>
        private sealed class HullView
        {
            public RectTransform Box;
            public Text Label;
            public RectTransform Fill;
        }

        private readonly List<HullView> fighters = new List<HullView>();
        private readonly List<Button> maneuvers = new List<Button>();
        private CampaignSettings settings;
        private GameObject panel;
        private HullView scout;
        private Text info;
        private Text log;
        private Button breakOff;
        private Button close;
        private AirFight fight;
        private string outcome = string.Empty;

        /// <summary>Prévient que le combat est terminé et la fenêtre fermée.</summary>
        public event Action Closed;

        public bool IsOpen => panel != null && panel.activeSelf;
        internal AirFight Fight => fight;
        internal string OutcomeText => outcome;
        internal IReadOnlyList<Button> ManeuverButtons => maneuvers;
        internal Button BreakOffButton => breakOff;
        internal Button CloseButton => close;

        /// <summary>Crée la fenêtre, fermée. model : un bouton de l'écran, copié pour ceux de la fenêtre.</summary>
        public static InterceptionHud Create(CampaignSettings campaignSettings, Transform root, Button model)
        {
            var hud = root.gameObject.AddComponent<InterceptionHud>();
            hud.settings = campaignSettings;
            hud.Build(root, model);
            return hud;
        }

        private AirspaceRules Rules => settings.StoryRules.Airspace;

        private void Build(Transform root, Button model)
        {
            Font font = model.GetComponentInChildren<Text>(true).font;
            var center = new Vector2(0.5f, 0.5f);
            var top = new Vector2(0.5f, 1f);
            RectTransform shade = RuntimeUi.CreatePanel("InterceptionPanel", root, center, Vector2.zero, Vector2.zero, ShadeColor);
            RuntimeUi.Stretch(shade, Vector2.zero, Vector2.zero);
            panel = shade.gameObject;
            RectTransform window = RuntimeUi.CreatePanel("InterceptionWindow", shade, center, Vector2.zero, new Vector2(WindowWidth, WindowHeight), WindowColor);
            RuntimeUi.CreateText("InterceptionTitle", window, font, 36, FontStyle.Bold, TextAnchor.UpperCenter, Vector2.zero, new Vector2(0f, -16f)).text = "INTERCEPTION";
            info = RuntimeUi.CreateText("InterceptionInfo", window, font, 22, FontStyle.Normal, TextAnchor.UpperCenter, new Vector2(Margin, 0f), new Vector2(-Margin, -68f));

            scout = CreateHull("InterceptionScout", window, font, top, new Vector2(0f, -112f), new Vector2(WindowWidth - 2f * Margin, 104f), ScoutBarColor);
            float width = (WindowWidth - (MaxFighters + 1) * Margin) / MaxFighters;
            for (int i = 0; i < MaxFighters; i++)
            {
                fighters.Add(CreateHull("InterceptionFighter_" + (i + 1), window, font, new Vector2(0f, 1f), new Vector2(Margin + i * (width + Margin), -236f),
                    new Vector2(width, 104f), FighterBarColor));
            }

            RectTransform logBox = RuntimeUi.CreatePanel("InterceptionLogBox", window, top, new Vector2(0f, -360f), new Vector2(WindowWidth - 2f * Margin, 212f), BoxColor);
            log = RuntimeUi.CreateText("InterceptionLog", logBox, font, 23, FontStyle.Normal, TextAnchor.UpperLeft, new Vector2(22f, 10f), new Vector2(-22f, -14f));
            log.resizeTextForBestFit = true;
            log.resizeTextMinSize = 16;
            log.resizeTextMaxSize = 23;
            log.verticalOverflow = VerticalWrapMode.Truncate;

            float step = ManeuverSize.x + 14f;
            for (int i = 0; i < Maneuvers.Length; i++)
            {
                AirManeuver maneuver = Maneuvers[i].maneuver;
                Button button = RuntimeUi.CloneButton(model, window, "InterceptionManeuver_" + maneuver, Maneuvers[i].label);
                RuntimeUi.PlaceAtBottom(button, new Vector2((i - (Maneuvers.Length - 1) / 2f) * step, 104f), ManeuverSize, () => Play(maneuver));
                Text label = button.GetComponentInChildren<Text>(true);
                label.supportRichText = true;
                label.resizeTextForBestFit = false;
                label.fontSize = 24;
                maneuvers.Add(button);
            }
            breakOff = RuntimeUi.CloneButton(model, window, "InterceptionBreakOffButton", "ROMPRE LE COMBAT");
            RuntimeUi.PlaceAtBottom(breakOff, new Vector2(0f, 20f), new Vector2(360f, 64f), BreakOff);
            close = RuntimeUi.CloneButton(model, window, "InterceptionCloseButton", "RETOUR À LA BASE");
            RuntimeUi.PlaceAtBottom(close, new Vector2(0f, 20f), new Vector2(360f, 64f), Close);
            panel.SetActive(false);
        }

        private static HullView CreateHull(string name, Transform parent, Font font, Vector2 anchor, Vector2 position, Vector2 size, Color color)
        {
            RectTransform box = RuntimeUi.CreatePanel(name, parent, anchor, position, size, BoxColor);
            Text label = RuntimeUi.CreateText(name + "_Text", box, font, 23, FontStyle.Normal, TextAnchor.UpperLeft, new Vector2(20f, 0f), new Vector2(-20f, -14f));
            RectTransform bar = RuntimeUi.CreatePanel(name + "_Bar", box, new Vector2(0.5f, 0f), new Vector2(0f, 18f), new Vector2(size.x - 40f, BarHeight), EmptyBarColor);
            RectTransform fill = RuntimeUi.CreatePanel(name + "_Fill", bar, Vector2.zero, Vector2.zero, Vector2.zero, color);
            return new HullView { Box = box, Label = label, Fill = fill };
        }

        private void Update()
        {
            if (IsOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                UiEscape.Consume(); // pas de menu pause au milieu d'un combat ; à la fin, Échap ferme la fenêtre
                if (fight.IsOver)
                {
                    Close();
                }
            }
        }

        /// <summary>Tous les F-302 prêts décollent. Retourne false s'il n'y a personne à combattre, ou personne pour décoller.</summary>
        public bool Open()
        {
            fight = CampaignAirspace.CreateFight(CampaignSession.Current, Rules);
            if (fight == null)
            {
                return false;
            }
            outcome = string.Empty;
            Refresh();
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
            return true;
        }

        private void Play(AirManeuver maneuver)
        {
            if (CanPlay(maneuver) && fight.Play(maneuver))
            {
                AfterRound();
            }
        }

        private bool CanPlay(AirManeuver maneuver)
        {
            CampaignState state = CampaignSession.Current;
            return fight != null && !fight.IsOver && state != null
                && (maneuver != AirManeuver.Missile || (!fight.MissileUsed && state.naquadah >= Rules.MissileNaquadah));
        }

        private void BreakOff()
        {
            if (fight != null && fight.BreakOff())
            {
                AfterRound();
            }
        }

        private void AfterRound()
        {
            if (fight.IsOver)
            {
                outcome = CampaignAirspace.ApplyFight(CampaignSession.Current, fight, Rules, settings.DiscoveryRules);
                if (!CampaignSession.Checkpoint(SaveTrigger.Change, settings))
                {
                    Debug.LogWarning("[InterceptionHud] La sauvegarde automatique a échoué.", this);
                }
            }
            Refresh();
        }

        private void Close()
        {
            panel.SetActive(false);
            Closed?.Invoke();
        }

        // ------------------------------------------------------------------
        // Affichage
        // ------------------------------------------------------------------

        private void Refresh()
        {
            info.text = fight.IsOver ? string.Empty
                : fight.Round == fight.Rounds ? $"<b>Passe {fight.Round} sur {fight.Rounds}</b> — la dernière : ensuite, il saute en hyperespace."
                : $"<b>Passe {fight.Round} sur {fight.Rounds}</b> — après la dernière, il saute en hyperespace.";
            string shots = fight.ScoutShots > 1 ? $"   <color=#FF8A70>{fight.ScoutShots} tirs par passe</color>" : string.Empty;
            SetHull(scout, $"<b>AL'KESH</b>   coque {fight.ScoutHull} / {fight.MaxScoutHull}{shots}", fight.ScoutHull, fight.MaxScoutHull);
            for (int i = 0; i < fighters.Count; i++)
            {
                bool used = i < fight.Fighters.Count;
                fighters[i].Box.gameObject.SetActive(used);
                if (used)
                {
                    AirFighter fighter = fight.Fighters[i];
                    SetHull(fighters[i], fighter.IsFlying ? $"<b>{fighter.Name}</b>   coque {fighter.Hull} / {fighter.MaxHull}"
                        : $"<b>{fighter.Name}</b>   <color=#FF8A70>DÉTRUIT</color>", fighter.Hull, fighter.MaxHull);
                }
            }
            log.text = FormatLog();
            for (int i = 0; i < maneuvers.Count; i++)
            {
                maneuvers[i].gameObject.SetActive(!fight.IsOver);
                maneuvers[i].interactable = CanPlay(Maneuvers[i].maneuver);
                maneuvers[i].GetComponentInChildren<Text>(true).text = FormatManeuver(Maneuvers[i].maneuver, Maneuvers[i].label);
            }
            breakOff.gameObject.SetActive(!fight.IsOver);
            close.gameObject.SetActive(fight.IsOver);
        }

        private static void SetHull(HullView view, string text, int hull, int max)
        {
            view.Label.text = text;
            view.Fill.anchorMin = Vector2.zero;
            view.Fill.anchorMax = new Vector2(max > 0 ? Mathf.Clamp01((float)hull / max) : 0f, 1f);
            view.Fill.offsetMin = view.Fill.offsetMax = Vector2.zero;
        }

        private string FormatLog()
        {
            var text = new StringBuilder();
            foreach (AirShot shot in fight.Log)
            {
                string color = shot.Damage == 0 ? "#9AA3AD" : shot.ByScout ? "#FF8A70" : "#8FE388";
                text.Append(text.Length > 0 ? "\n" : string.Empty).Append("<color=").Append(color).Append('>').Append(shot.Text).Append("</color>");
            }
            if (outcome.Length > 0)
            {
                text.Append(text.Length > 0 ? "\n\n" : string.Empty).Append(outcome);
            }
            else if (text.Length == 0)
            {
                text.Append(fight.Fighters.Count > 1 ? "L'escadrille est au contact. À chaque passe, tous les F-302 suivent la même manœuvre, puis l'al'kesh répond."
                    : "Le F-302 est au contact. À chaque passe, il tire, puis l'al'kesh répond.");
                text.Append("\nTouché : la chance de chacun de nos tirs. Risque : celle de l'al'kesh.");
            }
            return text.ToString();
        }

        private string FormatManeuver(AirManeuver maneuver, string label)
        {
            string odds = $"touché {Rules.GetHitChance(maneuver)} %, risque {Rules.GetRisk(maneuver)} %";
            if (maneuver == AirManeuver.Missile)
            {
                odds = fight.MissileUsed ? "déjà tiré" : $"−{Rules.MissileDamage} à {Rules.MissileChance} %, puis attaque\ncoûte {Rules.MissileNaquadah} naquadah";
            }
            return $"<b>{label}</b>\n<size=18>{odds}</size>";
        }
    }
}
