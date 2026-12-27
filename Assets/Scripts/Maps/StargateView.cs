using DoorToHeaven.Core;
using System.Collections;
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

        private static readonly Color IrisColor = new Color(0.52f, 0.55f, 0.60f); // métal clair (étape 72)

        private const int VortexParts = 3;
        private const float VortexDuration = 1.1f;

        private GameObject iris;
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

        /// <summary>
        /// Vortex instable (étape 142) : il jaillit de l'anneau sur cette longueur (mètres), puis se retire. Trois cylindres de plus en plus fins,
        /// de la matière du disque (provisoire).
        /// </summary>
        public void PlayVortex(float length)
        {
            if (eventHorizon != null && isActiveAndEnabled)
            {
                StartCoroutine(Burst(length));
            }
        }

        private IEnumerator Burst(float length)
        {
            var parts = new Transform[VortexParts];
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i] = Instantiate(eventHorizon, eventHorizon.transform.parent).transform;
                parts[i].name = "Vortex_" + i;
                parts[i].gameObject.SetActive(true);
            }
            Vector3 disc = eventHorizon.transform.localScale;
            for (float time = 0f; time < VortexDuration; time += Time.deltaTime)
            {
                float progress = Mathf.Sin(Mathf.PI * Mathf.Sqrt(time / VortexDuration)); // jaillit vite, se retire plus lentement
                for (int i = 0; i < parts.Length; i++)
                {
                    float share = (i + 1f) / parts.Length;
                    float reach = Mathf.Max(0.02f, length * share * progress);
                    float width = 1f - 0.24f * (i + 1);
                    // Le cylindre est couché : son axe Y suit l'avant de la porte, et il mesure 2 unités.
                    parts[i].localScale = new Vector3(disc.x * width, reach / 2f, disc.z * width);
                    parts[i].position = eventHorizon.transform.position + transform.forward * (reach / 2f);
                }
                yield return null;
            }
            foreach (Transform part in parts)
            {
                Destroy(part.gameObject);
            }
        }

        /// <summary>Iris fermé (étape 72) : un disque de métal bouche l'anneau jusqu'à la prochaine composition.</summary>
        public bool IsIrisClosed { get; private set; }

        /// <summary>Ferme l'iris sur les voyageurs annoncés ; les chevrons s'éteignent.</summary>
        public void CloseIris()
        {
            SetOpen(false);
            IsIrisClosed = true;
            if (iris == null && eventHorizon != null)
            {
                iris = Instantiate(eventHorizon, eventHorizon.transform.parent);
                iris.name = "Iris";
                var irisRenderer = iris.GetComponent<Renderer>();
                irisRenderer.sharedMaterial = chevronIdle; // même matière que les chevrons, d'une autre couleur
                var properties = new MaterialPropertyBlock();
                properties.SetColor("_BaseColor", IrisColor);
                irisRenderer.SetPropertyBlock(properties);
            }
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
            IsIrisClosed &= !IsOpen && !IsDialing; // l'ennemi a de nouveau un code : l'iris s'ouvre
            if (iris != null)
            {
                iris.SetActive(IsIrisClosed);
            }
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
