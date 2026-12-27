using DoorToHeaven.Campaign;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>
    /// Une cache ennemie (étape 71) : un coffre posé au sol, qui ne gêne pas les déplacements. Un soldat voisin le prend pour
    /// 1 point d'action. CacheController tient le compte des tours et des matériaux.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MissionCache : MonoBehaviour, IMissionInteraction
    {
        [Tooltip("Repère qui tourne au-dessus du coffre.")]
        [SerializeField] private Transform beacon;
        [Tooltip("Partie lumineuse, colorée selon le contenu.")]
        [SerializeField] private Renderer[] glow = new Renderer[0];
        [SerializeField] private Color naquadahColor = new Color(2.6f, 0.55f, 0.05f);
        [SerializeField] private Color triniumColor = new Color(0.4f, 1.6f, 3f);

        private CacheController owner;

        public GridPosition Cell { get; private set; }
        public int TurnLimit { get; private set; }
        public int Naquadah { get; private set; }
        public int Trinium { get; private set; }
        public bool IsTaken { get; private set; }

        /// <summary>Évacuée par l'ennemi : trop tard.</summary>
        public bool IsLost { get; private set; }
        public bool IsAvailable => !IsTaken && !IsLost;

        public string Label => Naquadah > 0 ? "PRENDRE LE NAQUADAH" : "PRENDRE LE TRINIUM";
        public int Priority => 12; // après l'objectif et le DHD, avant un blessé à porter

        /// <summary>Réglage appliqué par les outils d'éditeur (construction du modèle).</summary>
        public void Configure(Transform marker, Renderer[] glowingParts)
        {
            beacon = marker;
            glow = glowingParts;
        }

        /// <summary>Point où l'interface pose son repère.</summary>
        public Vector3 MarkerPosition => transform.position + Vector3.up * 1.9f;

        /// <summary>Repère affiché à l'écran : contenu et tours restants. Vide si le coffre n'est plus là.</summary>
        public string GetMarkerText(int turn)
        {
            return IsAvailable ? CacheRules.FormatMarker(Naquadah > 0, TurnLimit - Mathf.Max(1, turn) + 1) : string.Empty;
        }

        internal void Setup(CacheController controller, GridPosition cell, int turnLimit, (int naquadah, int trinium) content)
        {
            owner = controller;
            Cell = cell;
            TurnLimit = turnLimit;
            Naquadah = content.naquadah;
            Trinium = content.trinium;
            ShowAs(Naquadah > 0 ? naquadahColor : triniumColor);
        }

        /// <summary>Couleur de la partie lumineuse. Sert aussi au butin (étape 167), qui reprend le modèle du coffre.</summary>
        internal void ShowAs(Color color)
        {
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", color);
            foreach (Renderer part in glow)
            {
                part.SetPropertyBlock(properties);
            }
        }

        public bool CanInteract(Unit unit)
        {
            TacticalGrid grid = owner != null ? owner.Grid : null;
            return IsAvailable && unit != null && !unit.IsCaptive && unit.Team == UnitTeam.Player && unit.IsPlacedOnGrid
                && InteractionRules.CanReach(grid, unit.GridPosition, Cell);
        }

        public void Interact(Unit unit) => owner.Take(this, unit);

        /// <summary>Le coffre n'est plus là : pris par un soldat, ou évacué.</summary>
        internal void Remove(bool taken)
        {
            IsTaken = taken;
            IsLost = !taken;
            gameObject.SetActive(false);
        }

        private void Update()
        {
            if (beacon != null)
            {
                beacon.localRotation = Quaternion.Euler(0f, Time.time * 70f, 0f);
            }
        }
    }
}
