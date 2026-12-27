using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Liste des personnages, en haut à gauche (GameDesign, section « Interface ») : une vignette par soldat de l'escouade,
    /// dans l'ordre de la touche Tab. Un clic sélectionne le soldat (la caméra se centre sur lui, comme pour un clic sur
    /// son modèle). Les vignettes sont copiées d'un modèle au démarrage ; elles ne sont mises à jour qu'aux changements
    /// de sélection et aux éliminations ; SquadTileStatus y ajoute la vie, les points d'action, les munitions et l'état. Le portrait viendra plus tard (Unit.Portrait) : en attendant, l'initiale du nom.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SquadListHud : MonoBehaviour
    {
        [Tooltip("Sélection des soldats. Si vide, elle est recherchée.")]
        [SerializeField] private UnitSelectionController selection;
        [Tooltip("Modèle de vignette (objet désactivé), copié pour chaque soldat dans le même parent.")]
        [SerializeField] private SquadListTile tileTemplate;

        /// <summary>Mentions des vignettes (étape 40d) : prisonnier à libérer, soldat rentré par la porte.</summary>
        public const string CaptiveText = "PRISONNIER";
        public const string EvacuatedText = "RENTRÉ";
        /// <summary>Soldat sous l'emprise d'un prêtre goa'uld (étape 119).</summary>
        public const string ControlledText = "NISH'TA";

        private readonly List<SquadListTile> tiles = new List<SquadListTile>();
        private readonly List<Unit> tileUnits = new List<Unit>();

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(UnitSelectionController unitSelection, SquadListTile template)
        {
            selection = unitSelection;
            tileTemplate = template;
        }

        /// <summary>Lettre affichée sans portrait (public pour les tests) : initiale du nom en majuscule, « ? » sans nom.</summary>
        public static string FormatInitial(string unitName)
        {
            if (string.IsNullOrWhiteSpace(unitName))
            {
                return "?";
            }
            return unitName.Trim().Substring(0, 1).ToUpperInvariant();
        }

        private void Awake()
        {
            if (selection == null)
            {
                selection = FindAnyObjectByType<UnitSelectionController>();
            }
            if (tileTemplate != null)
            {
                tileTemplate.gameObject.SetActive(false);
            }
        }

        // Start : la sélection a lu son escouade dans son Awake.
        private void Start()
        {
            if (selection == null || tileTemplate == null)
            {
                Debug.LogError("[SquadListHud] Sélection ou modèle de vignette manquant : la liste des personnages est désactivée.", this);
                enabled = false;
                return;
            }

            IReadOnlyList<Unit> squad = selection.Units;
            for (int i = 0; i < squad.Count; i++)
            {
                Unit unit = squad[i];
                SquadListTile tile = Instantiate(tileTemplate, tileTemplate.transform.parent);
                tile.name = "SquadTile_" + unit.DisplayName;
                tile.SetIdentity(unit.Portrait, unit.DisplayName);
                tile.SetEliminated(unit.IsEliminated);
                if (unit.TryGetComponent(out UnitRank rank))
                {
                    tile.SetRank(rank.Rank, rank.IsJaffa); // étape 34
                }
                else
                {
                    tile.SetRank(0, false);
                }
                tile.gameObject.SetActive(true);
                tile.Button.onClick.AddListener(() => OnTileClicked(unit));
                unit.Eliminated += OnUnitEliminated;
                unit.Evacuated += OnPresenceChanged;
                unit.CaptivityChanged += OnPresenceChanged;
                if (unit.TryGetComponent(out UnitDowned downed))
                {
                    downed.Changed += OnDownedChanged;
                }
                tiles.Add(tile);
                tileUnits.Add(unit);
                if (unit.IsCaptive || unit.IsControlled)
                {
                    tile.SetStatus(unit.IsCaptive ? CaptiveText : ControlledText);
                }
                SquadTileStatus.Attach(tile, unit, tile.Font);
            }

            selection.SelectionChanged += OnSelectionChanged;
            OnSelectionChanged(selection.SelectedUnit);
            SquadChatter.Create(this, tileUnits); // étape 135
            SquadOrdersHud.Create(this, tileTemplate.transform.parent, tileTemplate.Font); // étape 136
        }

        /// <summary>Vignette de ce soldat (null s'il n'en a pas).</summary>
        internal RectTransform FindTile(Unit unit)
        {
            int index = tileUnits.IndexOf(unit);
            return index >= 0 ? (RectTransform)tiles[index].transform : null;
        }

        private void OnDestroy()
        {
            if (selection != null)
            {
                selection.SelectionChanged -= OnSelectionChanged;
            }
            for (int i = 0; i < tileUnits.Count; i++)
            {
                if (tileUnits[i] != null)
                {
                    tileUnits[i].Eliminated -= OnUnitEliminated;
                    tileUnits[i].Evacuated -= OnPresenceChanged;
                    tileUnits[i].CaptivityChanged -= OnPresenceChanged;
                    if (tileUnits[i].TryGetComponent(out UnitDowned downed))
                    {
                        downed.Changed -= OnDownedChanged;
                    }
                }
            }
        }

        private void OnTileClicked(Unit unit)
        {
            selection.Select(unit);
            // Sinon la touche Entrée (« Submit » de l'interface) cliquerait à nouveau sur la vignette.
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        private void OnSelectionChanged(Unit selected)
        {
            for (int i = 0; i < tiles.Count; i++)
            {
                tiles[i].SetSelected(tileUnits[i] == selected);
            }
        }

        /// <summary>Soldat à terre, secouru ou mort (étape 33) : la vignette suit son état.</summary>
        private void OnDownedChanged(UnitDowned downed)
        {
            int index = tileUnits.IndexOf(downed.GetComponent<Unit>());
            if (index < 0)
            {
                return;
            }
            Unit unit = tileUnits[index];
            if (unit.IsEliminated)
            {
                tiles[index].SetEliminated(true);
            }
            else if (unit.IsDowned)
            {
                tiles[index].SetDowned(downed.TurnsLeft);
                tiles[index].SetSelected(false);
            }
            else
            {
                tiles[index].SetEliminated(false);
                tiles[index].SetSelected(unit == selection.SelectedUnit);
            }
        }

        /// <summary>Prisonnier libéré, soldat rentré par la porte (étape 40d), pris ou relâché par le Nish'ta (étape 119).</summary>
        private void OnPresenceChanged(Unit unit)
        {
            int index = tileUnits.IndexOf(unit);
            if (index < 0 || unit.IsDowned || unit.IsEliminated)
            {
                return; // à terre : OnDownedChanged s'en occupe
            }
            if (unit.IsEvacuated || unit.IsCaptive || unit.IsControlled)
            {
                tiles[index].SetStatus(unit.IsEvacuated ? EvacuatedText : unit.IsCaptive ? CaptiveText : ControlledText);
                tiles[index].SetSelected(false);
            }
            else
            {
                tiles[index].SetEliminated(false);
            }
        }

        private void OnUnitEliminated(Unit unit)
        {
            int index = tileUnits.IndexOf(unit);
            if (index >= 0)
            {
                tiles[index].SetEliminated(true);
                tiles[index].SetSelected(false);
            }
        }
    }
}
