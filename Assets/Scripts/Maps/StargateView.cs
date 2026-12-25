using DoorToHeaven.Core;
using UnityEngine;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Porte des étoiles d'une carte de mission (étape 40) : le vortex (horizon des événements) et les chevrons allumés
    /// pendant l'arrivée de l'escouade (phase de déploiement) ; la porte se ferme quand la mission commence. Le DHD la rouvre pour le retour (ExtractionController).
    /// Défense de la base (étape 56) : fermée au départ, elle s'ouvre à chaque vague d'ennemis (ReinforcementController).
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
        private bool staysClosed;

        public bool IsOpen { get; private set; }

        /// <summary>Chevrons allumés sans vortex : quelqu'un compose notre adresse (étape 56).</summary>
        public bool IsDialing { get; private set; }

        /// <summary>Réglages appliqués par les outils d'éditeur (construction du modèle de la porte).</summary>
        public void Configure(GameObject horizon, Renderer[] chevronRenderers, Material idle, Material lit)
        {
            eventHorizon = horizon;
            chevrons = chevronRenderers ?? new Renderer[0];
            chevronIdle = idle;
            chevronLit = lit;
        }

        /// <summary>Défense de la base (étape 56) : la porte est fermée quand la mission commence, l'équipe est déjà là.</summary>
        public void KeepClosedAtStart()
        {
            staysClosed = true;
        }

        /// <summary>Ouvre (vortex et chevrons allumés) ou ferme la porte.</summary>
        public void SetOpen(bool open)
        {
            IsOpen = open;
            IsDialing = false;
            Refresh();
        }

        /// <summary>Allume les chevrons sans ouvrir le vortex : la porte s'ouvrira au prochain tour ennemi (étape 56).</summary>
        public void ShowDialing()
        {
            IsDialing = true;
            Refresh();
        }

        private void Refresh()
        {
            if (eventHorizon != null)
            {
                eventHorizon.SetActive(IsOpen);
            }
            Material material = IsOpen || IsDialing ? chevronLit : chevronIdle;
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
            openForArrival = !staysClosed && turnManager != null && turnManager.IsDeployment;
            if (staysClosed)
            {
                Refresh(); // garde les chevrons déjà rallumés par la reprise d'une sauvegarde
            }
            else
            {
                SetOpen(openForArrival);
            }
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
