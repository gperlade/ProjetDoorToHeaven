using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Fenêtre DIRECTIVE DU MOIS (étape 98) : trois politiques, une à choisir. Elle s'ouvre toute seule une fois les nouvelles du mois lues,
    /// puis depuis la liste « À FAIRE » si le choix a été remis à plus tard. Créée au lancement par BaseScreenView. Le temps est en pause
    /// tant qu'elle est ouverte.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class DirectiveHud : MonoBehaviour
    {
        private const float ColumnWidth = 440f;
        private const float ColumnHeight = 330f;
        private const float ColumnGap = 20f;
        private const float HeaderHeight = 124f;
        private const float FooterHeight = 106f;
        private static readonly Color ShadeColor = new Color(0f, 0f, 0f, 0.55f);
        private static readonly Color WindowColor = new Color(0.02f, 0.03f, 0.04f, 0.97f);
        private static readonly Color ColumnColor = new Color(0.09f, 0.11f, 0.14f, 1f);

        private readonly List<RectTransform> columns = new List<RectTransform>();
        private readonly List<Text> texts = new List<Text>();
        private readonly List<Button> buttons = new List<Button>();
        private CampaignSettings settings;
        private BaseClock clock;
        private FundingReportHud news;
        private RectTransform window;
        private GameObject panel;
        private int resumeSpeed = -1;

        /// <summary>Prévient qu'une directive a été choisie.</summary>
        public event Action Changed;

        public bool IsOpen => panel != null && panel.activeSelf;
        internal IReadOnlyList<Button> Buttons => buttons;
        internal IReadOnlyList<Text> Texts => texts;

        /// <summary>Crée la fenêtre, fermée. model : un bouton de l'écran, copié pour ceux de la fenêtre. Null si aucune directive n'est réglée.</summary>
        public static DirectiveHud Create(CampaignSettings campaignSettings, BaseClock baseClock, Button model)
        {
            DirectiveRules rules = campaignSettings != null ? campaignSettings.StoryRules.Directives : null;
            if (rules == null || !rules.enabled || model == null)
            {
                return null;
            }
            Transform root = model.transform.parent;
            var hud = root.gameObject.AddComponent<DirectiveHud>();
            hud.settings = campaignSettings;
            hud.clock = baseClock;
            hud.Build(root, model, rules.choices);
            hud.news = root.GetComponent<FundingReportHud>();
            if (hud.news != null)
            {
                hud.news.Closed += hud.OnNewsClosed;
            }
            return hud;
        }

        private void OnDestroy()
        {
            if (news != null)
            {
                news.Closed -= OnNewsClosed;
            }
        }

        private void Build(Transform root, Button model, int count)
        {
            Font font = model.GetComponentInChildren<Text>(true).font;
            var center = new Vector2(0.5f, 0.5f);
            RectTransform shade = RuntimeUi.CreatePanel("DirectivePanel", root, center, Vector2.zero, Vector2.zero, ShadeColor);
            RuntimeUi.Stretch(shade, Vector2.zero, Vector2.zero);
            panel = shade.gameObject;
            window = RuntimeUi.CreatePanel("DirectiveWindow", shade, center, Vector2.zero, Vector2.zero, WindowColor);
            RuntimeUi.CreateText("DirectiveTitle", window, font, 36, FontStyle.Bold, TextAnchor.UpperCenter, Vector2.zero, new Vector2(0f, -16f)).text = "DIRECTIVE DU MOIS";
            RuntimeUi.CreateText("DirectiveInfo", window, font, 20, FontStyle.Normal, TextAnchor.UpperCenter, new Vector2(30f, 0f), new Vector2(-30f, -72f)).text =
                "Une seule politique à la fois. Elle est gratuite, et reste en vigueur jusqu'au prochain bilan mensuel.";
            for (int i = 0; i < count; i++)
            {
                int index = i;
                RectTransform column = RuntimeUi.CreatePanel("DirectiveColumn_" + (i + 1), window, new Vector2(0f, 1f),
                    new Vector2(ColumnGap + i * (ColumnWidth + ColumnGap), -HeaderHeight), new Vector2(ColumnWidth, ColumnHeight), ColumnColor);
                columns.Add(column);
                texts.Add(RuntimeUi.CreateText("DirectiveText_" + (i + 1), column, font, 22, FontStyle.Normal, TextAnchor.UpperLeft,
                    new Vector2(20f, 80f), new Vector2(-20f, -18f)));
                Button choose = RuntimeUi.CloneButton(model, column, "DirectiveButton_" + (i + 1), "CHOISIR");
                RuntimeUi.PlaceAtBottom(choose, new Vector2(0f, 18f), new Vector2(280f, 58f), () => Choose(index));
                buttons.Add(choose);
            }
            Button later = RuntimeUi.CloneButton(model, window, "DirectiveLaterButton", "PLUS TARD (Échap)");
            RuntimeUi.PlaceAtBottom(later, new Vector2(0f, 20f), new Vector2(340f, 62f), Close);
            panel.SetActive(false);
        }

        private void Update()
        {
            if (IsOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                UiEscape.Consume(); // Échap a servi : le menu pause ne s'ouvre pas
                Close();
            }
        }

        /// <summary>Toutes les nouvelles sont lues : la fenêtre s'ouvre une fois par mois sans qu'on la demande.</summary>
        private void OnNewsClosed()
        {
            CampaignState state = CampaignSession.Current;
            if (CampaignDirectives.IsPending(state) && !state.directives.seen)
            {
                Open();
            }
        }

        public void Open()
        {
            CampaignState state = CampaignSession.Current;
            if (IsOpen || !CampaignDirectives.IsPending(state) || CampaignBaseAttack.IsUnderAttack(state))
            {
                return;
            }
            state.directives.seen = true;
            if (clock != null)
            {
                resumeSpeed = clock.SpeedIndex;
                clock.Pause();
            }
            Refresh(state);
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
        }

        private void Refresh(CampaignState state)
        {
            int shown = Mathf.Min(state.directives.offers.Count, columns.Count);
            for (int i = 0; i < columns.Count; i++)
            {
                columns[i].gameObject.SetActive(i < shown);
                if (i < shown)
                {
                    texts[i].text = CampaignDirectives.FormatOffer(settings.StoryRules.Directives.Find(state.directives.offers[i]));
                }
            }
            window.sizeDelta = new Vector2(shown * ColumnWidth + (shown + 1) * ColumnGap, HeaderHeight + ColumnHeight + FooterHeight);
        }

        private void Choose(int index)
        {
            CampaignState state = CampaignSession.Current;
            if (state == null || index >= state.directives.offers.Count
                || !CampaignDirectives.Choose(state, state.directives.offers[index], settings.StoryRules))
            {
                return;
            }
            if (!CampaignSession.Checkpoint(SaveTrigger.Change, settings))
            {
                Debug.LogWarning("[DirectiveHud] La sauvegarde automatique a échoué.", this);
            }
            Close();
            Changed?.Invoke();
        }

        /// <summary>Ferme la fenêtre et rend au temps sa vitesse d'avant.</summary>
        public void Close()
        {
            panel.SetActive(false);
            if (clock != null && resumeSpeed > 0)
            {
                clock.SetSpeed(resumeSpeed);
            }
            resumeSpeed = -1;
        }
    }
}
