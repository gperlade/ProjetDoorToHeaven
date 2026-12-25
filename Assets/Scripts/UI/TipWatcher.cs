using System;
using System.Collections.Generic;
using DoorToHeaven.Core;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Surveille des situations et demande le conseil correspondant (étape 60). Les conditions sont vérifiées quelques fois par seconde,
    /// dans l'ordre où elles sont ajoutées, et seulement pour les conseils pas encore lus : les autres systèmes ne savent rien des conseils.
    /// </summary>
    public abstract class TipWatcher : MonoBehaviour
    {
        private const float CheckInterval = 0.25f;

        [SerializeField] private TipHud hud;

        private readonly List<(string id, Func<bool> condition)> watched = new List<(string, Func<bool>)>();
        private float nextCheck;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(TipHud tipHud)
        {
            hud = tipHud;
        }

        /// <summary>Conseils surveillés par ce script (pour les tests).</summary>
        internal IEnumerable<string> WatchedIds
        {
            get
            {
                foreach ((string id, Func<bool> _) in watched)
                {
                    yield return id;
                }
            }
        }

        /// <summary>Vrai si le moment convient : le joueur a la main et rien d'autre n'est à lire. Appelé avant les conditions.</summary>
        protected abstract bool IsReady();

        protected void Watch(string id, Func<bool> condition)
        {
            watched.Add((id, condition));
        }

        private void Update()
        {
            if (hud == null || Time.unscaledTime < nextCheck)
            {
                return;
            }
            nextCheck = Time.unscaledTime + CheckInterval;
            if (!hud.CanShow || !IsReady())
            {
                return;
            }
            foreach ((string id, Func<bool> condition) in watched)
            {
                if (!GameOptionsStore.Current.IsTipSeen(id) && condition())
                {
                    hud.TryShow(id);
                    return;
                }
            }
        }
    }
}
