using UnityEngine;

namespace DoorToHeaven.Audio
{
    /// <summary>Ambiance sonore d'une scène fixe (menu principal, base). En mission, elle dépend de la carte : voir MissionSounds.</summary>
    [DisallowMultipleComponent]
    public sealed class SceneAmbience : MonoBehaviour
    {
        [SerializeField] private SoundId ambience = SoundId.None;

        /// <summary>Réglage appliqué par les outils d'éditeur.</summary>
        public void Configure(SoundId sound)
        {
            ambience = sound;
        }

        private void Start()
        {
            SoundPlayer.SetAmbience(ambience);
        }
    }
}
