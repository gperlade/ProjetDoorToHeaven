using System;
using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Fenêtre PORTE DES ÉTOILES (étape 32, validé le 2026-12-23), ouverte par « COMPOSER LA PORTE ».
    /// À gauche, les destinations disponibles (les destinations fixes, puis les adresses découvertes par les super-ordinateurs,
    /// étape 35) ; à droite, la destination choisie :
    /// désignation, description et adresse (6 symboles et le point d'origine de la Terre, composés automatiquement).
    /// « PRÉPARER L'ÉQUIPE » ouvre ensuite la préparation de l'équipe, qui lance la mission.
    /// Le temps est en pause tant que la fenêtre (puis la préparation) est ouverte.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GateScreenHud : MonoBehaviour
    {
        private const string MutedColor = "#8A8A8A";
        private const string HighlightColor = "#E0B45A";
        private const string ErrorColor = "#FF7F6E";

        [SerializeField] private CampaignSettings settings;
        [SerializeField] private BaseClock clock;
        [SerializeField] private Button openButton;
        [SerializeField] private GameObject panel;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button confirmButton;
        [SerializeField] private SquadPreparationHud preparation;

        [Header("Destinations")]
        [SerializeField] private RectTransform destinationsContent;
        [SerializeField] private PersonnelRow destinationTemplate;

        [Header("Destination choisie")]
        [SerializeField] private Text designationLabel;
        [SerializeField] private Text descriptionLabel;
        [SerializeField] private GlyphIcon[] glyphIcons = Array.Empty<GlyphIcon>();
        [SerializeField] private Text[] glyphNames = Array.Empty<Text>();
        [SerializeField] private Text messageLabel;
        [Tooltip("ENVOYER UNE SONDE (étape 51).")]
        [SerializeField] private Button probeButton;
        [SerializeField] private Text probeLabel;

        private readonly List<GameObject> destinationLines = new List<GameObject>();
        private readonly List<BaseRoomRecord> disabledRooms = new List<BaseRoomRecord>();
        private readonly List<int> dialSequence = new List<int>(GateGlyphs.AddressLength + 1);
        private readonly List<IGateDestination> available = new List<IGateDestination>();
        private int selectedIndex;
        private int resumeSpeed = -1;

        /// <summary>Une sonde vient de partir : le budget a changé.</summary>
        public event Action Changed;

        public bool IsOpen => panel != null && panel.activeSelf;

        /// <summary>Réglages appliqués par les outils d'éditeur.</summary>
        public void Configure(CampaignSettings campaignSettings, BaseClock baseClock, Button open, GameObject panelRoot, Button close,
            Button confirm, SquadPreparationHud preparationHud)
        {
            settings = campaignSettings;
            clock = baseClock;
            openButton = open;
            panel = panelRoot;
            closeButton = close;
            confirmButton = confirm;
            preparation = preparationHud;
        }

        public void ConfigureDetails(RectTransform destinationsParent, PersonnelRow destinationRow, Text designation, Text description,
            GlyphIcon[] icons, Text[] names, Text message)
        {
            destinationsContent = destinationsParent;
            destinationTemplate = destinationRow;
            designationLabel = designation;
            descriptionLabel = description;
            glyphIcons = icons ?? Array.Empty<GlyphIcon>();
            glyphNames = names ?? Array.Empty<Text>();
            messageLabel = message;
        }

        /// <summary>Bouton ENVOYER UNE SONDE (outils d'éditeur, étape 51).</summary>
        public void ConfigureProbe(Button button, Text label)
        {
            probeButton = button;
            probeLabel = label;
        }

        private const float ChooseButtonWidth = 130f;

        private void Awake()
        {
            panel?.SetActive(false);
            destinationTemplate?.gameObject.SetActive(false);
            if (destinationTemplate != null && destinationTemplate.PrimaryButton != null && destinationTemplate.Label != null)
            {
                // Étape 158 : « OPÉRATION ENNEMIE » ou « HA'TAK EN ORBITE » tient sur une ligne ; le bouton cède un peu de place.
                var button = (RectTransform)destinationTemplate.PrimaryButton.transform;
                float freed = button.sizeDelta.x - ChooseButtonWidth;
                button.sizeDelta = new Vector2(ChooseButtonWidth, button.sizeDelta.y);
                destinationTemplate.Label.rectTransform.offsetMax += new Vector2(freed, 0f);
            }
        }

        private void OnEnable()
        {
            openButton?.onClick.AddListener(OpenFromButton);
            closeButton?.onClick.AddListener(Close);
            confirmButton?.onClick.AddListener(Confirm);
            probeButton?.onClick.AddListener(SendProbe);
        }

        private void OnDisable()
        {
            openButton?.onClick.RemoveListener(OpenFromButton);
            closeButton?.onClick.RemoveListener(Close);
            confirmButton?.onClick.RemoveListener(Confirm);
            probeButton?.onClick.RemoveListener(SendProbe);
        }

        private void Update()
        {
            if (IsOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                DoorToHeaven.Core.UiEscape.Consume(); // Échap a servi : le menu pause ne s'ouvre pas
                Close();
            }
        }

        public void Open()
        {
            Open(null);
        }

        /// <summary>Ouvre la fenêtre sur cette destination (vide : la dernière choisie).</summary>
        public void Open(string designation)
        {
            CampaignState state = CampaignSession.Current;
            if (state == null || settings == null || panel == null || BaseClock.IsBlocked(state))
            {
                return;
            }
            if (clock != null)
            {
                resumeSpeed = clock.SpeedIndex;
                clock.Pause();
            }
            if (CampaignBaseAttack.IsUnderAttack(state))
            {
                // Étape 56 : l'ennemi tient la porte, la seule mission possible est la défense de la base ; étape 123 : ou la reconquête.
                preparation?.Open(CampaignBaseAttack.GetDestination(state), resumeSpeed);
                resumeSpeed = -1;
                return;
            }
            settings.GetGateDestinations(state, available);
            int count = available.Count;
            int wanted = string.IsNullOrEmpty(designation) ? -1
                : available.FindIndex(destination => destination != null && destination.Designation == designation);
            selectedIndex = wanted >= 0 ? wanted : count > 0 ? Mathf.Clamp(selectedIndex, 0, count - 1) : 0;
            panel.SetActive(true);
            panel.transform.SetAsLastSibling();
            Refresh();
        }

        private void OpenFromButton()
        {
            Open(null);
        }

        /// <summary>Ferme la fenêtre et rend au temps sa vitesse d'avant.</summary>
        public void Close()
        {
            panel?.SetActive(false);
            if (clock != null && resumeSpeed > 0)
            {
                clock.SetSpeed(resumeSpeed);
            }
            resumeSpeed = -1;
        }

        /// <summary>PRÉPARER L'ÉQUIPE : la préparation de l'équipe prend le relais (le temps reste en pause).</summary>
        private void Confirm()
        {
            CampaignState state = CampaignSession.Current;
            IGateDestination destination = GetSelected();
            if (state == null || destination == null || !IsGateOperational(state) || preparation == null)
            {
                return;
            }
            panel?.SetActive(false);
            preparation.Open(destination, resumeSpeed);
            resumeSpeed = -1;
        }

        /// <summary>ENVOYER UNE SONDE (étape 51) : son rapport s'affiche, et la mission qu'elle a vue est gardée pour l'équipe.</summary>
        private void SendProbe()
        {
            CampaignState state = CampaignSession.Current;
            IGateDestination destination = GetSelected();
            if (state == null || destination == null || !IsGateOperational(state))
            {
                return;
            }
            if (CampaignProbe.TrySend(state, destination, MissionPlanner.CreateCampaignPlan(state, settings, destination), settings.ProbeRules) == ProbeCheck.Ok)
            {
                CampaignSession.MarkDirty();
                Changed?.Invoke();
            }
            Refresh();
        }

        private void Select(int index)
        {
            selectedIndex = index;
            Refresh();
        }

        private IGateDestination GetSelected()
        {
            return selectedIndex >= 0 && selectedIndex < available.Count ? available[selectedIndex] : null;
        }

        private void Refresh()
        {
            CampaignState state = CampaignSession.Current;
            if (state == null || settings == null || !IsOpen)
            {
                return;
            }

            UiList.Clear(destinationLines);
            settings.GetGateDestinations(state, available);
            for (int i = 0; i < available.Count; i++)
            {
                IGateDestination destination = available[i];
                if (destination == null)
                {
                    continue;
                }
                int index = i;
                bool selected = i == selectedIndex;
                // Mission de l'histoire (étape 48) : signalée, en tête de liste.
                string text = selected ? $"<color={HighlightColor}><b>{destination.Designation}</b> — choisie</color>" : $"<b>{destination.Designation}</b>";
                if (CampaignStory.IsStoryDestination(state, settings.StoryRules, destination.Designation))
                {
                    text += $"\n<size=16><color={HighlightColor}>HISTOIRE</color></size>";
                }
                else if (CampaignDistress.IsDistress(state, destination.Designation))
                {
                    text += $"\n<size=16><color={ErrorColor}>APPEL À L'AIDE</color></size>"; // étape 49
                }
                else if (CampaignCaptivity.Find(state, destination.Designation) != null)
                {
                    text += $"\n<size=16><color={ErrorColor}>SOLDAT CAPTURÉ</color></size>"; // étape 63
                }
                else if (CampaignOperations.IsTarget(state, destination.Designation))
                {
                    text += $"\n<size=16><color={ErrorColor}>OPÉRATION ENNEMIE</color></size>"; // étape 67
                }
                else if (CampaignTrails.IsTarget(state, destination.Designation))
                {
                    text += $"\n<size=16><color={HighlightColor}>PISTE</color></size>"; // étape 74
                }
                else if (CampaignShips.IsShip(state, destination.Designation))
                {
                    text += $"\n<size=16><color={HighlightColor}>HA'TAK EN ORBITE</color></size>"; // étape 84
                }
                else if (CampaignAirspace.IsWreck(state, destination.Designation))
                {
                    text += $"\n<size=16><color={HighlightColor}>ÉPAVE D'AL'KESH</color></size>"; // étape 138
                }
                else if (CampaignOutpost.IsTarget(state, destination.Designation))
                {
                    text += $"\n<size=16><color={HighlightColor}>AVANT-POSTE ANCIEN</color></size>"; // étape 147
                }
                else if (CampaignTrust.IsTarget(state, destination.Designation))
                {
                    text += $"\n<size=16><color={HighlightColor}>LE TRUST</color></size>"; // étape 145
                }
                else if (CampaignReplicators.IsTarget(state, destination.Designation))
                {
                    text += $"\n<size=16><color={ErrorColor}>RÉPLICATEURS</color></size>"; // étape 85
                }
                UiList.AddRow(destinationLines, destinationTemplate, destinationsContent, text, selected ? null : () => Select(index), null);
            }

            IGateDestination chosen = GetSelected();
            SetText(designationLabel, chosen != null ? chosen.Designation : "Aucune destination");
            SetText(descriptionLabel, chosen != null ? chosen.Description : string.Empty);
            GateGlyphs.GetDialSequence(chosen != null ? chosen.Address : null, dialSequence);
            for (int i = 0; i < glyphIcons.Length; i++)
            {
                // Les 6 symboles de destination, puis le point d'origine en 7e position.
                int glyph = chosen != null && i < dialSequence.Count ? dialSequence[i] : 0;
                if (glyphIcons[i] != null)
                {
                    glyphIcons[i].SetGlyph(glyph);
                }
                if (i < glyphNames.Length)
                {
                    bool origin = i == glyphIcons.Length - 1;
                    SetText(glyphNames[i], glyph > 0
                        ? $"{i + 1}. {GateGlyphs.GetName(glyph)}" + (origin ? $"\n<color={MutedColor}>point d'origine</color>" : string.Empty)
                        : string.Empty);
                }
            }

            bool gate = IsGateOperational(state);
            GateAddressCheck check = chosen != null ? GateGlyphs.CheckAddress(chosen.Address) : GateAddressCheck.WrongLength;
            string message = !gate ? $"<color={ErrorColor}>Salle de la porte absente ou désactivée : départ impossible.</color>"
                : chosen == null ? $"<color={ErrorColor}>Aucune destination disponible.</color>"
                : check != GateAddressCheck.Ok ? $"<color={ErrorColor}>Adresse invalide : {GateGlyphs.FormatCheck(check)}</color>"
                : $"<color={MutedColor}>L'adresse sera composée automatiquement.</color>";
            RefreshProbe(state, chosen, gate && check == GateAddressCheck.Ok, ref message);
            if (chosen != null)
            {
                message = MissionAssignment.FormatBriefing(state, chosen) + "\n\n" + message; // étape 40d : type de mission et environnement
                if (CampaignFinale.IsFinale(state, settings.StoryRules, chosen.Designation))
                {
                    message = $"<color={HighlightColor}>{CampaignFinale.FormatDestination(state, settings.StoryRules)}</color>\n" + message; // étape 165
                }
                else if (CampaignStory.IsStoryDestination(state, settings.StoryRules, chosen.Designation))
                {
                    message = $"<color={HighlightColor}><b>MISSION DE L'HISTOIRE</b></color>\n" + message; // étape 48
                }
                else if (CampaignDistress.IsDistress(state, chosen.Designation))
                {
                    message = $"<color={ErrorColor}><b>APPEL À L'AIDE</b> — {CampaignDistress.FormatTimeLeft(state)} pour répondre</color>\n" + message;
                }
                else if (CampaignCaptivity.Find(state, chosen.Designation) != null)
                {
                    message = $"<color={ErrorColor}>{CampaignCaptivity.FormatDestination(state, chosen.Designation)}</color>\n" + message;
                }
                else if (CampaignOperations.IsTarget(state, chosen.Designation))
                {
                    message = $"<color={ErrorColor}>{CampaignOperations.FormatDestination(state, chosen.Designation)}</color>\n" + message;
                }
                else if (CampaignTrails.IsTarget(state, chosen.Designation))
                {
                    message = $"<color={HighlightColor}>{CampaignTrails.FormatDestination(state, chosen.Designation, settings.StoryRules)}</color>\n" + message;
                }
                else if (CampaignShips.IsShip(state, chosen.Designation))
                {
                    message = $"<color={HighlightColor}><b>HA'TAK À ABORDER</b> — il repart dans {CampaignShips.FormatTimeLeft(state)}</color>\n" + message;
                }
                else if (CampaignAirspace.IsWreck(state, chosen.Designation))
                {
                    message = $"<color={HighlightColor}><b>ÉPAVE À FOUILLER</b> — il n'en restera rien dans {CampaignAirspace.FormatTimeLeft(state)}</color>\n" + message;
                }
                else if (CampaignOutpost.IsTarget(state, chosen.Designation))
                {
                    message = $"<color={HighlightColor}>{CampaignOutpost.FormatDestination(state)}</color>\n" + message;
                }
                else if (CampaignTrust.IsTarget(state, chosen.Designation))
                {
                    message = $"<color={HighlightColor}>{CampaignTrust.FormatDestination(state, settings.StoryRules)}</color>\n" + message;
                }
                else if (CampaignReplicators.IsTarget(state, chosen.Designation))
                {
                    message = $"<color={ErrorColor}>{CampaignReplicators.FormatDestination(state)}</color>\n" + message;
                }
                string cover = CampaignPrometheus.FormatCover(state, chosen.Description); // étape 164
                message += cover.Length > 0 ? $"\n<color={HighlightColor}>{cover}</color>" : string.Empty;
            }
            SetText(messageLabel, message);
            if (confirmButton != null)
            {
                confirmButton.interactable = gate && chosen != null && check == GateAddressCheck.Ok;
            }
        }

        /// <summary>Bouton de la sonde, et son rapport à la place de la dernière ligne quand elle est passée.</summary>
        private void RefreshProbe(CampaignState state, IGateDestination chosen, bool canDial, ref string message)
        {
            ProbeRules rules = settings.ProbeRules;
            ProbeCheck check = CampaignProbe.Check(state, chosen, rules);
            if (probeButton != null)
            {
                probeButton.gameObject.SetActive(chosen != null && check != ProbeCheck.TestMap);
                probeButton.interactable = canDial && check == ProbeCheck.Ok;
            }
            SetText(probeLabel, CampaignProbe.FormatButton(check, rules));
            string report = chosen != null ? CampaignProbe.FormatReport(state, chosen.Designation, rules) : string.Empty;
            if (canDial && report.Length > 0)
            {
                message = $"<color={HighlightColor}>{report}</color>";
            }
            else if (canDial && CampaignProbe.FormatCheck(check).Length > 0)
            {
                message = $"<color={MutedColor}>{CampaignProbe.FormatCheck(check)}</color>";
            }
        }

        private bool IsGateOperational(CampaignState state)
        {
            BaseRules.GetDisabledRooms(state.facility.rooms, settings.FindRoom, disabledRooms);
            return BaseRules.HasActiveRoom(state.facility.rooms, RoomType.GateRoom, disabledRooms);
        }

        private static void SetText(Text label, string value)
        {
            if (label != null)
            {
                label.text = value;
            }
        }
    }
}
