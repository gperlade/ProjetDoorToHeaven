using System.Collections.Generic;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using UnityEngine;

namespace DoorToHeaven.Audio
{
    /// <summary>Sons de la base (étape 54) : chantier, recherche ou fabrication terminés, recrue arrivée, soldat guéri, adresse trouvée, nouvelles.</summary>
    [DisallowMultipleComponent]
    public sealed class BaseSounds : MonoBehaviour
    {
        [Tooltip("Horloge de la base. Si vide, elle est recherchée.")]
        [SerializeField] private BaseClock clock;

        private void Awake()
        {
            if (clock == null)
            {
                clock = FindAnyObjectByType<BaseClock>();
            }
        }

        private void OnEnable()
        {
            if (clock != null)
            {
                clock.ProjectsCompleted += OnProjectsCompleted;
                clock.RecruitsArrived += OnSoldiersChanged;
                clock.SoldiersHealed += OnSoldiersChanged;
                clock.AddressesDiscovered += OnAddressesDiscovered;
                clock.TechnologyCompleted += OnTechnologyCompleted;
                clock.NewsReady += OnNewsReady;
            }
        }

        private void OnDisable()
        {
            if (clock != null)
            {
                clock.ProjectsCompleted -= OnProjectsCompleted;
                clock.RecruitsArrived -= OnSoldiersChanged;
                clock.SoldiersHealed -= OnSoldiersChanged;
                clock.AddressesDiscovered -= OnAddressesDiscovered;
                clock.TechnologyCompleted -= OnTechnologyCompleted;
                clock.NewsReady -= OnNewsReady;
            }
        }

        private void OnProjectsCompleted(IReadOnlyList<BaseProject> projects) => SoundPlayer.Play(SoundId.ProjectDone);

        private void OnSoldiersChanged(IReadOnlyList<SoldierRecord> soldiers) => SoundPlayer.Play(SoundId.ProjectDone);

        private void OnAddressesDiscovered(IReadOnlyList<DiscoveredAddress> addresses) => SoundPlayer.Play(SoundId.ProjectDone);

        private void OnTechnologyCompleted(TechnologyResults results) => SoundPlayer.Play(SoundId.ProjectDone);

        private void OnNewsReady() => SoundPlayer.Play(SoundId.News);
    }
}
