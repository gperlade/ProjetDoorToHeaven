using DoorToHeaven.Core;
using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Porte des étoiles d'une carte de mission (étape 40) : le vortex (horizon des événements) et les chevrons allumés
    /// pendant l'arrivée de l'escouade (phase de déploiement) ; la porte se ferme quand la mission commence. Le DHD la rouvre pour le retour (ExtractionController).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StargateView : MonoBehaviour
    {
        [SerializeField] private GameObject eventHorizon;
        [SerializeField] private Renderer[] chevrons = new Renderer[0];
        [SerializeField] private Material chevronIdle;
        [SerializeField] private Material chevronLit;

        private TurnManager turnManager;
        private bool openForArrival;

        public bool IsOpen { get; private set; }

        /// <summary>Réglages appliqués par les outils d'éditeur (construction du modèle de la porte).</summary>
        public void Configure(GameObject horizon, Renderer[] chevronRenderers, Material idle, Material lit)
        {
            eventHorizon = horizon;
            chevrons = chevronRenderers ?? new Renderer[0];
            chevronIdle = idle;
            chevronLit = lit;
        }

        /// <summary>Ouvre (vortex et chevrons allumés) ou ferme la porte.</summary>
        public void SetOpen(bool open)
        {
            IsOpen = open;
            if (eventHorizon != null)
            {
                eventHorizon.SetActive(open);
            }
            Material material = open ? chevronLit : chevronIdle;
            if (material == null)
            {
                return;
            }
            foreach (Renderer chevron in chevrons)
            {
                if (chevron != null)
                {
                    chevron.sharedMaterial = material;
                }
            }
        }

        private void Start()
        {
            turnManager = FindAnyObjectByType<TurnManager>();
            openForArrival = turnManager != null && turnManager.IsDeployment;
            SetOpen(openForArrival);
            if (turnManager != null)
            {
                turnManager.PhaseChanged += OnPhaseChanged;
            }
        }

        private void OnDestroy()
        {
            if (turnManager != null)
            {
                turnManager.PhaseChanged -= OnPhaseChanged;
            }
        }

        private void OnPhaseChanged(TurnPhase phase)
        {
            // Étape 40d : la porte rouverte au DHD pour le retour reste ouverte jusqu'à la fin de la mission.
            if (openForArrival && phase != TurnPhase.Deployment)
            {
                openForArrival = false;
                SetOpen(false);
            }
        }
    }
}
