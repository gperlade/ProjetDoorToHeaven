using System.Collections.Generic;
using System.Text;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Interface de la grenade, placée sur le Canvas "TacticalHud" :
    /// - bouton "GRENADE (5)" avec le nombre de grenades restantes (il devient "ANNULER (Échap)" pendant la visée) ;
    /// - panneau d'aide en bas au centre pendant la visée : personnages touchés (tir ami signalé), rochers détruits,
    ///   ou raison pour laquelle le lancer est impossible.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GrenadeHud : MonoBehaviour
    {
        private const string CancelButtonLabel = "ANNULER\n<size=16>(Échap)</size>";
        private const string WarningColor = "#FF8A70";

        [Tooltip("Visée de la grenade. Si vide, celle de la scène est recherchée.")]
        [SerializeField] private GrenadeController grenade;

        [Header("Panneau d'aide")]
        [SerializeField] private GameObject panel;
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text detailsLabel;
        [SerializeField] private Text hintLabel;

        [Header("Bouton")]
        [SerializeField] private Button grenadeButton;
        [SerializeField] private Text grenadeButtonText;

        private readonly StringBuilder builder = new StringBuilder();
        private SabotageObjective generator;
        private bool generatorSearched;
        private EvacuationObjective village;
        private bool villageSearched;
        private int shownGrenades = -1;
        private bool shownChoosing;
        private FieldDeviceKind shownDevice;
        private Unit shownPatient;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(GrenadeController controller, GameObject panelRoot, Text title, Text details, Text hint,
            Button button, Text buttonText)
        {
            grenade = controller;
            panel = panelRoot;
            titleLabel = title;
            detailsLabel = details;
            hintLabel = hint;
            grenadeButton = button;
            grenadeButtonText = buttonText;
        }

        /// <summary>Texte du bouton hors visée : « GRENADE (5) ×1 » (public pour les tests).</summary>
        /// <param name="patient">Trousse de secours (étape 120) : le soldat qu'elle soignerait.</param>
        public static string FormatButtonLabel(int remainingGrenades, FieldDeviceKind device = FieldDeviceKind.None, string patient = null)
        {
            return FieldDeviceRules.GetButtonName(device) + " ×" + Mathf.Max(0, remainingGrenades)
                + ControlsCatalog.Format("\n<size=16>({Tactical/Grenade})") + (string.IsNullOrEmpty(patient) ? string.Empty : " " + patient) + "</size>";
        }

        private void Awake()
        {
            if (detailsLabel != null)
            {
                detailsLabel.horizontalOverflow = HorizontalWrapMode.Wrap; // étape 131 : la liste des touchés est plus longue
            }
            if (grenade == null)
            {
                grenade = FindAnyObjectByType<GrenadeController>();
            }
            if (grenade == null)
            {
                Debug.LogError("[GrenadeHud] Aucun GrenadeController trouvé : l'interface de la grenade est désactivée.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            grenade.ChoiceStarted += RefreshPanel;
            grenade.ChoiceEnded += RefreshPanel;
            grenade.PreviewChanged += RefreshPanel;
            KeyBindings.Changed += ForgetShownLabel;
            if (grenadeButton != null)
            {
                grenadeButton.onClick.AddListener(OnGrenadeButtonClicked);
            }
            RefreshPanel();
        }

        private void OnDisable()
        {
            grenade.ChoiceStarted -= RefreshPanel;
            grenade.ChoiceEnded -= RefreshPanel;
            grenade.PreviewChanged -= RefreshPanel;
            KeyBindings.Changed -= ForgetShownLabel;
            if (grenadeButton != null)
            {
                grenadeButton.onClick.RemoveListener(OnGrenadeButtonClicked);
            }
        }

        private void Update()
        {
            bool interactable = grenade.IsChoosing || grenade.CanStartGrenade;
            if (grenadeButton != null && grenadeButton.interactable != interactable)
            {
                grenadeButton.interactable = interactable;
            }

            // Le texte du bouton n'est réécrit que si le nombre de grenades ou la visée change.
            int remaining = grenade.SelectedUnitGrenades;
            FieldDeviceKind device = grenade.Item.Deploys; // étape 90 : FUMIGÈNE, LEURRE, BALISE
            Unit patient = remaining > 0 ? grenade.Patient : null; // étape 120
            if (remaining != shownGrenades || grenade.IsChoosing != shownChoosing || device != shownDevice || patient != shownPatient)
            {
                shownPatient = patient;
                shownDevice = device;
                shownGrenades = remaining;
                shownChoosing = grenade.IsChoosing;
                if (grenadeButtonText != null)
                {
                    grenadeButtonText.text = shownChoosing ? CancelButtonLabel : FormatButtonLabel(remaining, device, patient != null ? patient.DisplayName : null);
                }
            }
        }

        /// <summary>Touche changée dans les options : le texte du bouton sera réécrit à la prochaine image.</summary>
        private void ForgetShownLabel()
        {
            shownGrenades = -1;
        }

        private void OnGrenadeButtonClicked()
        {
            if (grenade.IsChoosing)
            {
                grenade.CancelGrenade();
            }
            else
            {
                grenade.TryStartGrenade();
            }

            // Sinon la touche Entrée (« Submit » de l'interface) cliquerait à nouveau sur le bouton.
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        private void RefreshPanel()
        {
            if (panel != null)
            {
                panel.SetActive(grenade.IsChoosing);
            }
            if (!grenade.IsChoosing)
            {
                return;
            }

            GrenadeData data = grenade.Item;
            SetText(titleLabel, data.DisplayName.ToUpperInvariant());
            SetText(detailsLabel, BuildDetails(data));
            SetText(hintLabel, "Clic gauche : lancer   ·   Échap ou clic droit : annuler");
        }

        private string BuildDetails(GrenadeData data)
        {
            builder.Clear();
            if (!grenade.HasTarget)
            {
                builder.Append("Visez une case avec la souris.");
            }
            else if (grenade.TargetStatus != GrenadeTargetStatus.Valid)
            {
                builder.Append("<color=").Append(WarningColor).Append('>')
                    .Append(GrenadeRules.Describe(grenade.TargetStatus)).Append("</color> : lancer impossible.");
            }
            else if (data.IsDevice)
            {
                AppendDevice(data);
            }
            else
            {
                IReadOnlyList<Unit> victims = grenade.PreviewUnits;
                if (victims.Count == 0)
                {
                    builder.Append("Aucun personnage touché.");
                }
                else
                {
                    builder.Append("Touchés : ");
                    for (int i = 0; i < victims.Count; i++)
                    {
                        if (i > 0)
                        {
                            builder.Append(", ");
                        }
                        Unit victim = victims[i];
                        if (victim.Team == UnitTeam.Player)
                        {
                            builder.Append("<color=").Append(WarningColor).Append('>').Append(victim.DisplayName).Append(" (tir ami)</color>");
                        }
                        else
                        {
                            builder.Append(victim.DisplayName);
                        }
                        if (data.Damage > 0)
                        {
                            builder.Append(" (").Append(DamageForecast.ForDamage(victim, data.Damage, true, false).FormatLoss(victim.Team == UnitTeam.Player)).Append(')'); // étape 131
                        }
                    }
                }

                AppendCovers();
                AppendGenerator(data);
                AppendVillagers(data);
            }

            if (data.IsDevice)
            {
                builder.Append("\nSans bruit : pas d'alerte   ·   Coût : 1 point d'action.");
            }
            else if (data.StunsVictims)
            {
                builder.Append("\nAssomme : prochain tour perdu   ·   Coût : 1 point d'action.");
            }
            else
            {
                if (data.LeavesFire)
                {
                    builder.Append("\nPuis feu ").Append(FieldDeviceRules.FormatTurns(data.DeviceTurns)).Append(" : ").Append(data.DevicePower)
                        .Append(" par tour, armure ignorée."); // étape 124
                }
                builder.Append("\nDégâts : ").Append(data.Damage).Append("   ·   Coût : 1 point d'action.");
            }
            return builder.ToString();
        }

        /// <summary>Ce qui sera détruit : rochers, caisses et murets ; murs, portes et fenêtres (étape 121).</summary>
        private void AppendCovers()
        {
            int covers = 0;
            int walls = 0;
            foreach (DestructibleCover cover in grenade.PreviewCovers)
            {
                if (cover != null)
                {
                    covers += cover.IsBuildingPart ? 0 : 1;
                    walls += cover.IsBuildingPart ? 1 : 0;
                }
            }
            if (covers > 0)
            {
                builder.Append("\nRochers détruits : ").Append(covers);
            }
            if (walls > 0)
            {
                builder.Append(covers > 0 ? "   ·   " : "\n").Append("Brèche dans le bâtiment : ").Append(walls).Append(" m");
            }
        }

        /// <summary>Objet posé (étape 90) : ce qu'il fera sur cette case.</summary>
        private void AppendDevice(GrenadeData data)
        {
            string turns = data.DeviceTurns > 1 ? $"{data.DeviceTurns} tours" : "1 tour";
            switch (data.Deploys)
            {
                case FieldDeviceKind.Smoke:
                    IReadOnlyList<Unit> inside = grenade.ProtectedUnits;
                    builder.Append("Dans la fumée : ").Append(inside.Count == 0 ? "personne" : string.Empty);
                    for (int i = 0; i < inside.Count; i++)
                    {
                        builder.Append(i > 0 ? ", " : string.Empty).Append(inside[i].DisplayName);
                    }
                    builder.Append(". Pour les toucher : −").Append(data.DevicePower).Append(" pendant ").Append(turns).Append('.');
                    break;
                case FieldDeviceKind.Decoy:
                    builder.Append("Les ennemis qui le voient lui tirent dessus d'abord : ").Append(data.DevicePower).Append(" tirs, ").Append(turns).Append('.');
                    break;
                case FieldDeviceKind.Scanner:
                    builder.Append("Montre tous les ennemis de la zone, même derrière les murs, pendant ").Append(turns).Append('.');
                    break;
            }
        }

        /// <summary>Évacuation (étape 109), habitants cachés (étape 149) : ceux que la grenade tuerait.</summary>
        private void AppendVillagers(GrenadeData data)
        {
            if (!villageSearched)
            {
                villageSearched = true;
                village = FindAnyObjectByType<EvacuationObjective>();
            }
            string warning = data.Damage <= 0 ? string.Empty
                : EvacuationObjective.FormatBlastWarning(village, grenade.BlastCells) + InhabitantController.FormatBlastWarning(grenade.BlastCells); // jamais les deux
            if (warning.Length > 0)
            {
                builder.Append('\n').Append(warning);
            }
        }

        /// <summary>Mission de sabotage (étape 76) : ce que la grenade ferait au générateur, avec le danger de son explosion.</summary>
        private void AppendGenerator(GrenadeData data)
        {
            if (!generatorSearched)
            {
                generatorSearched = true;
                generator = FindAnyObjectByType<SabotageObjective>();
            }
            if (generator == null || data.StunsVictims || !generator.IsInBlast(grenade.TargetCell, data.BlastRadius))
            {
                return;
            }
            int left = Mathf.Max(0, generator.Toughness - data.Damage);
            builder.Append("\n<color=").Append(WarningColor).Append('>').Append(left > 0
                ? $"Générateur abîmé : solidité {left} / {SabotageObjective.MaxToughness}"
                : $"Générateur DÉTRUIT : {SabotageObjective.BlastDamage} dégâts à {SabotageObjective.BlastRadius} cases autour").Append("</color>");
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
