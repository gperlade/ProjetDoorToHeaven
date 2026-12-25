using System.Collections.Generic;
using DoorToHeaven.Audio;
using DoorToHeaven.Campaign;
using DoorToHeaven.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Composition de la porte au départ d'une mission (étape 53), en plein écran : l'anneau tourne, les sept chevrons se
    /// verrouillent, le vortex jaillit, puis la mission s'ouvre. La scène de la mission se charge pendant l'animation.
    /// Clic, Espace, Entrée ou Échap : passer. Le déroulé est calculé par GateDialingTimeline.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GateDialingHud : MonoBehaviour
    {
        private const string LogPrefix = "[GateDialingHud] ";
        /// <summary>Un double clic sur LANCER LA MISSION ne doit pas passer l'animation.</summary>
        private const float SkipDelay = 0.3f;
        /// <summary>Unity charge une scène jusqu'à 90 %, puis attend l'autorisation de l'ouvrir.</summary>
        private const float LoadedProgress = 0.9f;
        private const float RippleTime = 2.4f;

        [SerializeField] private GameObject panel;
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text statusLabel;
        [Tooltip("Anneau intérieur, avec les 39 symboles : c'est lui qui tourne.")]
        [SerializeField] private RectTransform symbolRing;
        [Tooltip("Les 7 chevrons utilisés, dans l'ordre où ils se verrouillent.")]
        [SerializeField] private ChevronGraphic[] chevrons = System.Array.Empty<ChevronGraphic>();
        [SerializeField] private GlyphIcon currentGlyph;
        [SerializeField] private GlyphIcon[] sequenceIcons = System.Array.Empty<GlyphIcon>();
        [SerializeField] private RingGraphic vortex;
        [SerializeField] private RingGraphic horizon;
        [SerializeField] private RingGraphic[] ripples = System.Array.Empty<RingGraphic>();
        [SerializeField] private Color chevronOff = new Color(0.33f, 0.22f, 0.16f, 1f);
        [SerializeField] private Color chevronLocked = new Color(1f, 0.55f, 0.15f, 1f);

        private readonly List<int> dialSequence = new List<int>();
        private GateDialingTimeline timeline;
        private AsyncOperation loading;
        private string destinationName;
        private GateDialingFrame shown;
        private float elapsed;
        private bool leaving;

        public bool IsPlaying => timeline != null;

        /// <summary>Réglages appliqués par les outils d'éditeur.</summary>
        public void Configure(GameObject panelRoot, Text title, Text status, RectTransform ring, ChevronGraphic[] lockOrder, GlyphIcon current,
            GlyphIcon[] sequence, RingGraphic burst, RingGraphic surface, RingGraphic[] waves)
        {
            panel = panelRoot;
            titleLabel = title;
            statusLabel = status;
            symbolRing = ring;
            chevrons = lockOrder ?? System.Array.Empty<ChevronGraphic>();
            currentGlyph = current;
            sequenceIcons = sequence ?? System.Array.Empty<GlyphIcon>();
            vortex = burst;
            horizon = surface;
            ripples = waves ?? System.Array.Empty<RingGraphic>();
        }

        private void Awake()
        {
            panel?.SetActive(false);
        }

        /// <summary>
        /// Compose l'adresse, puis ouvre la scène. Faux si l'animation n'a pas lieu (désactivée dans les options, adresse absente,
        /// fenêtre incomplète) : c'est alors à l'appelant de charger la scène.
        /// </summary>
        public bool TryPlay(string designation, IReadOnlyList<int> address, string scene)
        {
            if (IsPlaying || panel == null || !GameOptionsStore.Current.gateAnimation || address == null || address.Count == 0)
            {
                return false;
            }
            loading = SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
            if (loading == null)
            {
                Debug.LogError(LogPrefix + $"Scène « {scene} » introuvable dans la liste des scènes du jeu.", this);
                return false;
            }
            loading.allowSceneActivation = false;

            GateGlyphs.GetDialSequence(address, dialSequence);
            timeline = new GateDialingTimeline(dialSequence);
            destinationName = designation;
            elapsed = 0f;
            leaving = false;
            SetText(titleLabel, "DESTINATION : " + designation);
            for (int i = 0; i < sequenceIcons.Length; i++)
            {
                sequenceIcons[i]?.SetGlyph(timeline.GetGlyph(i));
            }
            // Une scène attend d'être ouverte : ni menu pause, ni chargement rapide (F9) jusque-là.
            var pauseMenu = FindAnyObjectByType<PauseMenuHud>();
            if (pauseMenu != null)
            {
                pauseMenu.enabled = false;
            }
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
            shown = timeline.Evaluate(0f);
            Show(shown);
            SoundPlayer.Play(SoundId.GateTurn);
            return true;
        }

        private void Update()
        {
            if (!IsPlaying)
            {
                return;
            }
            // Le temps de la base est en pause : l'animation suit l'horloge réelle, sans saut si une image est très longue.
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            if (!leaving && elapsed > SkipDelay && IsSkipPressed())
            {
                Skip();
            }
            GateDialingFrame frame = timeline.Evaluate(elapsed);
            if (!leaving)
            {
                PlaySounds(shown, frame);
            }
            shown = frame;
            Show(frame);
            if (frame.Finished && loading.progress >= LoadedProgress)
            {
                loading.allowSceneActivation = true;
            }
        }

        /// <summary>L'anneau qui repart, le chevron qui se verrouille, puis le vortex (étape 54).</summary>
        private static void PlaySounds(GateDialingFrame before, GateDialingFrame now)
        {
            if (now.Locking > 0f && before.Locking <= 0f)
            {
                SoundPlayer.Play(SoundId.ChevronLock);
            }
            if (now.CurrentIndex > before.CurrentIndex)
            {
                SoundPlayer.Play(SoundId.GateTurn);
            }
            if (now.Burst > 0f && before.Burst <= 0f)
            {
                SoundPlayer.Play(SoundId.Vortex);
            }
        }

        /// <summary>Va directement à la fin : la mission s'ouvre dès qu'elle est chargée.</summary>
        public void Skip()
        {
            if (IsPlaying)
            {
                leaving = true;
                elapsed = Mathf.Max(elapsed, timeline.Duration);
            }
        }

        private static bool IsSkipPressed()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
            {
                UiEscape.Consume();
                return true;
            }
            return (keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame))
                || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
        }

        // ------------------------------------------------------------------
        // Affichage
        // ------------------------------------------------------------------

        private void Show(GateDialingFrame frame)
        {
            if (symbolRing != null)
            {
                symbolRing.localRotation = Quaternion.Euler(0f, 0f, frame.RingAngle);
            }
            for (int i = 0; i < chevrons.Length; i++)
            {
                float locked = i < frame.LockedCount ? 1f : i == frame.CurrentIndex ? frame.Locking : 0f;
                if (chevrons[i] != null)
                {
                    chevrons[i].color = Color.Lerp(chevronOff, chevronLocked, locked);
                }
            }
            for (int i = 0; i < sequenceIcons.Length; i++)
            {
                SetAlpha(sequenceIcons[i], i < frame.LockedCount ? 1f : i == frame.CurrentIndex ? frame.Locking : 0f);
            }
            if (currentGlyph != null)
            {
                // Le symbole recherché, au centre : discret pendant la rotation, vif au verrouillage.
                currentGlyph.SetGlyph(timeline.GetGlyph(frame.CurrentIndex));
                SetAlpha(currentGlyph, frame.CurrentIndex >= 0 ? Mathf.Lerp(0.35f, 1f, frame.Locking) : 0f);
            }
            ShowPassage(frame);
            SetText(statusLabel, FormatStatus(frame, destinationName));
        }

        private void ShowPassage(GateDialingFrame frame)
        {
            if (vortex != null)
            {
                // Le vortex jaillit vite au-delà de l'anneau, puis retombe dans la porte.
                float size = frame.Burst < 0.35f ? Mathf.SmoothStep(0f, 1f, frame.Burst / 0.35f) : Mathf.Lerp(1f, 0.7f, (frame.Burst - 0.35f) / 0.65f);
                vortex.rectTransform.localScale = Vector3.one * size;
                vortex.rectTransform.localRotation = Quaternion.Euler(0f, 0f, frame.Burst * 40f);
                SetAlpha(vortex, frame.Burst <= 0f ? 0f : 1f - Mathf.SmoothStep(0f, 1f, (frame.Burst - 0.35f) / 0.65f));
            }
            SetAlpha(horizon, frame.Horizon);
            for (int i = 0; i < ripples.Length; i++)
            {
                if (ripples[i] == null)
                {
                    continue;
                }
                // Rides qui partent du centre, l'une après l'autre.
                float phase = Mathf.Repeat(elapsed / RippleTime + i / (float)ripples.Length, 1f);
                ripples[i].rectTransform.localScale = Vector3.one * Mathf.Max(0.02f, phase);
                SetAlpha(ripples[i], frame.Horizon * (1f - phase) * 0.6f);
            }
        }

        internal static string FormatStatus(GateDialingFrame frame, string designation)
        {
            if (frame.CurrentIndex < 0)
            {
                return frame.Finished ? "L'équipe franchit la porte…" : $"Passage ouvert vers {designation}";
            }
            if (frame.Locking > 0f)
            {
                return frame.CurrentIndex == GateGlyphs.AddressLength
                    ? $"Chevron {frame.CurrentIndex + 1} verrouillé !" : $"Chevron {frame.CurrentIndex + 1} enclenché";
            }
            return frame.CurrentIndex == 0 ? "Composition de l'adresse…" : $"Chevron {frame.CurrentIndex} enclenché";
        }

        private static void SetAlpha(Graphic graphic, float alpha)
        {
            if (graphic != null && !Mathf.Approximately(graphic.color.a, alpha))
            {
                Color color = graphic.color;
                color.a = alpha;
                graphic.color = color;
            }
        }

        private static void SetText(Text label, string value)
        {
            if (label != null && label.text != value)
            {
                label.text = value;
            }
        }
    }
}
