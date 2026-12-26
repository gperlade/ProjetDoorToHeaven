using System;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Core;
using UnityEngine;

namespace DoorToHeaven.BaseManagement
{
    /// <summary>
    /// Horloge de la base (validé le 2026-12-22, comme dans XCOM) : le temps passe heure par heure pendant qu'on est à la base,
    /// et les chantiers avancent. Vitesses : pause, ×1 (1 heure par seconde), ×6, ×24 (1 jour par seconde).
    /// Le temps se met en pause tout seul quand un chantier se termine ou qu'une recrue arrive, pour que le joueur le remarque.
    /// Le 1er de chaque mois, le bilan mensuel est fait (CampaignFunding) : le temps se met en pause et reste arrêté
    /// tant que le bilan n'a pas été lu, ou si la campagne est terminée. Une nouvelle de l'histoire (étape 48) l'arrête aussi.
    /// Les blessés guérissent avec le temps (étape 33) : un message s'affiche. Les pauses automatiques (guérison, adresse, chantier)
    /// se choisissent dans le menu des options (GameOptions, étape 44).
    /// Au retour de mission, le temps reste arrêté tant que le rapport de mission n'a pas été lu.
    /// Une recherche ou un programme d'entraînement terminé (étape 46) met aussi le temps en pause, comme un chantier.
    /// Les super-ordinateurs calculent de nouvelles adresses (étape 35) : le temps se met en pause quand une adresse est trouvée
    /// (sauf choix contraire dans les options).
    /// Pendant une attaque de la base (étape 56), le temps reste en pause jusqu'au combat ; les fenêtres de la base restent utilisables.
    /// La partie est sauvegardée à chaque chantier terminé, à chaque bilan et quand le jeu est quitté.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BaseClock : MonoBehaviour
    {
        private const string LogPrefix = "[BaseClock] ";

        /// <summary>Heures de jeu par seconde réelle, pour chaque vitesse (la première est la pause).</summary>
        public static readonly int[] HoursPerSecond = { 0, 1, 6, 24 };

        /// <summary>Noms des vitesses, affichés sur les boutons.</summary>
        public static readonly string[] SpeedLabels = { "PAUSE", "×1", "×6", "×24" };

        [SerializeField] private CampaignSettings settings;
        [Tooltip("Vitesse au lancement de la scène (index dans HoursPerSecond : 0 pause, 1 ×1, 2 ×6, 3 ×24).")]
        [SerializeField, Range(0, 3)] private int startingSpeed = 1;

        private readonly List<BaseProject> completedBuffer = new List<BaseProject>();
        private readonly List<SoldierRecord> arrivedBuffer = new List<SoldierRecord>();
        private readonly List<SoldierRecord> healedBuffer = new List<SoldierRecord>();
        private readonly List<DiscoveredAddress> discoveredBuffer = new List<DiscoveredAddress>();
        private readonly TechnologyResults technologyBuffer = new TechnologyResults();
        private float pendingHours;

        /// <summary>Vitesse choisie (index dans HoursPerSecond).</summary>
        public int SpeedIndex { get; private set; }
        public bool IsPaused => SpeedIndex == 0;

        /// <summary>Prévient qu'au moins une heure est passée.</summary>
        public event Action TimeAdvanced;

        /// <summary>Prévient que des chantiers viennent de se terminer (la liste n'est valable que pendant l'appel).</summary>
        public event Action<IReadOnlyList<BaseProject>> ProjectsCompleted;

        /// <summary>Prévient que des recrues viennent d'arriver à la base (la liste n'est valable que pendant l'appel).</summary>
        public event Action<IReadOnlyList<SoldierRecord>> RecruitsArrived;

        /// <summary>Prévient que des soldats viennent de guérir (la liste n'est valable que pendant l'appel).</summary>
        public event Action<IReadOnlyList<SoldierRecord>> SoldiersHealed;

        /// <summary>Prévient que des adresses viennent d'être trouvées (la liste n'est valable que pendant l'appel).</summary>
        public event Action<IReadOnlyList<DiscoveredAddress>> AddressesDiscovered;

        /// <summary>Prévient que des recherches ou des programmes d'entraînement viennent de se terminer (valable pendant l'appel).</summary>
        public event Action<TechnologyResults> TechnologyCompleted;

        /// <summary>Prévient que quelque chose attend d'être lu : bilan mensuel, nouvelle de l'histoire ou fin de campagne.</summary>
        public event Action NewsReady;

        /// <summary>Vrai quand le temps ne peut pas avancer : rapport de mission, bilan ou nouvelle à lire, ou campagne terminée.</summary>
        public static bool IsBlocked(CampaignState state)
        {
            return state != null && (state.IsCampaignOver || state.missionReportPending
                || (state.pendingReports != null && state.pendingReports.Count > 0)
                || (state.storyNews != null && state.storyNews.Count > 0));
        }

        /// <summary>Prévient que la vitesse a changé.</summary>
        public event Action<int> SpeedChanged;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(CampaignSettings campaignSettings)
        {
            settings = campaignSettings;
        }

        public void SetSpeed(int index)
        {
            int clamped = CampaignBaseAttack.IsUnderAttack(CampaignSession.Current) ? 0 : Mathf.Clamp(index, 0, HoursPerSecond.Length - 1);
            if (clamped == SpeedIndex)
            {
                return;
            }
            SpeedIndex = clamped;
            pendingHours = 0f;
            SpeedChanged?.Invoke(SpeedIndex);
        }

        public void Pause()
        {
            SetSpeed(0);
        }

        private void Awake()
        {
            SpeedIndex = CampaignBaseAttack.IsUnderAttack(CampaignSession.Current) ? 0 : Mathf.Clamp(startingSpeed, 0, HoursPerSecond.Length - 1);
        }

        private void Update()
        {
            CampaignState state = CampaignSession.Current;
            if (state == null || IsPaused || IsBlocked(state) || CampaignBaseAttack.IsUnderAttack(state))
            {
                return;
            }

            pendingHours += HoursPerSecond[SpeedIndex] * Time.unscaledDeltaTime;
            int hours = Mathf.FloorToInt(pendingHours);
            if (hours <= 0)
            {
                return;
            }
            pendingHours -= hours;
            Advance(state, hours);
        }

        /// <summary>
        /// OUTIL DE TEST (étape 117) : passe ces heures tout de suite, ou moins si quelque chose doit être lu ou si la base est attaquée. Avec 0,
        /// montre seulement ce qui vient de changer.
        /// </summary>
        public void Skip(int hours)
        {
            CampaignState state = CampaignSession.Current;
            if (state == null)
            {
                return;
            }
            while (hours > 0 && !IsBlocked(state) && !CampaignBaseAttack.IsUnderAttack(state))
            {
                hours -= Advance(state, hours);
            }
            CampaignSession.MarkDirty();
            TimeAdvanced?.Invoke();
            if (IsBlocked(state))
            {
                Pause();
                NewsReady?.Invoke();
            }
        }

        /// <summary>Fait passer ces heures et prévient les autres écrans. Retourne les heures passées : on s'arrête au premier événement.</summary>
        private int Advance(CampaignState state, int hours)
        {
            // Heure par heure : on s'arrête à la première heure où un chantier se termine, une recrue arrive, un soldat guérit,
            // une adresse est trouvée ou un bilan tombe.
            completedBuffer.Clear();
            arrivedBuffer.Clear();
            healedBuffer.Clear();
            discoveredBuffer.Clear();
            technologyBuffer.Clear();
            FundingRules funding = settings != null ? settings.FundingRules : null;
            MedicalRules medical = settings != null ? settings.MedicalRules : null;
            DiscoveryRules discovery = settings != null ? settings.DiscoveryRules : null;
            TechnologyRules technology = settings != null ? settings.TechnologyRules : null;
            StoryRules story = settings != null ? settings.StoryRules : null;
            int passed = 0;
            for (; passed < hours && completedBuffer.Count == 0 && arrivedBuffer.Count == 0 && healedBuffer.Count == 0
                && discoveredBuffer.Count == 0 && technologyBuffer.IsEmpty && !IsBlocked(state); passed++)
            {
                CampaignRules.AdvanceHours(state, 1, completedBuffer, funding, arrivedBuffer, medical, healedBuffer, discovery, discoveredBuffer,
                    technology, technologyBuffer, story);
            }
            CampaignSession.MarkDirty(); // le temps a passé
            TimeAdvanced?.Invoke();

            if (IsBlocked(state))
            {
                Pause();
                Save(state.pendingReports != null && state.pendingReports.Count > 0 ? SaveTrigger.MonthlyReport : SaveTrigger.Change);
                NewsReady?.Invoke();
            }

            if (healedBuffer.Count > 0)
            {
                if (GameOptionsStore.Current.pauseOnHealed)
                {
                    Pause();
                }
                Save();
                SoldiersHealed?.Invoke(healedBuffer);
            }

            if (discoveredBuffer.Count > 0)
            {
                if (GameOptionsStore.Current.pauseOnAddressFound)
                {
                    Pause();
                }
                Save();
                AddressesDiscovered?.Invoke(discoveredBuffer);
            }

            if (completedBuffer.Count == 0 && arrivedBuffer.Count == 0 && technologyBuffer.IsEmpty)
            {
                return passed;
            }
            if (GameOptionsStore.Current.pauseOnProjectDone)
            {
                Pause();
            }
            Save();
            if (completedBuffer.Count > 0)
            {
                ProjectsCompleted?.Invoke(completedBuffer);
            }
            if (arrivedBuffer.Count > 0)
            {
                RecruitsArrived?.Invoke(arrivedBuffer);
            }
            if (!technologyBuffer.IsEmpty)
            {
                TechnologyCompleted?.Invoke(technologyBuffer);
            }
            return passed;
        }

        private void OnApplicationQuit()
        {
            Save(SaveTrigger.Exit); // Ironman : la partie est écrite ; partie normale : rien (comme dans XCOM 2)
        }

        /// <summary>Moment de sauvegarde (étape 36) : écrit en Ironman, ou en partie normale pour les moments clés.</summary>
        private void Save(SaveTrigger trigger = SaveTrigger.Change)
        {
            if (!CampaignSession.Checkpoint(trigger, settings))
            {
                Debug.LogWarning(LogPrefix + "La sauvegarde automatique a échoué.", this);
            }
        }
    }
}
