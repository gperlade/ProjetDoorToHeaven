using DoorToHeaven.BaseManagement;
using DoorToHeaven.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Petite fenêtre des conseils (étape 60). En mission, elle se place à droite sans bloquer le jeu ; à la base, elle est au centre
    /// et arrête le temps. Un conseil est noté comme lu quand le joueur ferme la fenêtre, puis il ne revient plus.
    /// Les situations qui déclenchent un conseil sont surveillées par MissionTips et BaseTips.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TipHud : MonoBehaviour
    {
        /// <summary>Attente entre deux conseils, en secondes réelles : jamais une fenêtre juste derrière une autre.</summary>
        internal static float DelayBetweenTips { get; set; } = 3f;

        [SerializeField] private GameObject panel;
        [SerializeField] private Text titleLabel;
        [SerializeField] private Text bodyLabel;
        [SerializeField] private Button closeButton;
        [Tooltip("Bouton qui coupe tous les conseils (à remettre dans OPTIONS, onglet JEU).")]
        [SerializeField] private Button disableButton;
        [Tooltip("Base seulement : le temps s'arrête pendant la lecture.")]
        [SerializeField] private BaseClock clock;

        private TipData current;
        private float nextTipTime;
        private int resumeSpeed = -1;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(GameObject panelRoot, Text title, Text body, Button close, Button disable, BaseClock baseClock = null)
        {
            panel = panelRoot;
            titleLabel = title;
            bodyLabel = body;
            closeButton = close;
            disableButton = disable;
            clock = baseClock;
        }

        public bool IsOpen => panel != null && panel.activeSelf;

        /// <summary>Conseil affiché, ou null.</summary>
        public TipData Current => IsOpen ? current : null;

        /// <summary>Vrai si un conseil peut s'afficher maintenant.</summary>
        public bool CanShow => panel != null && !IsOpen && GameOptionsStore.Current.showTips && Time.unscaledTime >= nextTipTime;

        private void Awake()
        {
            panel?.SetActive(false);
        }

        private void OnEnable()
        {
            closeButton?.onClick.AddListener(Close);
            disableButton?.onClick.AddListener(DisableTips);
        }

        private void OnDisable()
        {
            closeButton?.onClick.RemoveListener(Close);
            disableButton?.onClick.RemoveListener(DisableTips);
        }

        /// <summary>Affiche un conseil. Retourne false s'il est déjà lu, inconnu, ou si le moment n'est pas bon.</summary>
        public bool TryShow(string id)
        {
            TipData tip = CanShow && !GameOptionsStore.Current.IsTipSeen(id) ? TipCatalog.Find(id) : null;
            if (tip == null)
            {
                return false;
            }
            current = tip;
            if (titleLabel != null)
            {
                titleLabel.text = tip.Title;
            }
            if (bodyLabel != null)
            {
                bodyLabel.text = TipCatalog.FormatBody(tip, InputSystem.actions);
            }
            if (clock != null)
            {
                resumeSpeed = clock.SpeedIndex;
                clock.Pause();
                panel.transform.SetAsLastSibling(); // par-dessus la fenêtre dont il parle
            }
            panel.SetActive(true);
            return true;
        }

        /// <summary>COMPRIS : le conseil est noté comme lu.</summary>
        public void Close()
        {
            if (!IsOpen)
            {
                return;
            }
            GameOptionsStore.Current.MarkTipSeen(current.Id);
            GameOptionsStore.Save();
            panel.SetActive(false);
            nextTipTime = Time.unscaledTime + DelayBetweenTips;
            if (clock != null && resumeSpeed > 0)
            {
                clock.SetSpeed(resumeSpeed);
            }
            resumeSpeed = -1;
            // Sinon la touche Entrée (« Submit » de l'interface) cliquerait de nouveau sur ce bouton.
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }

        private void DisableTips()
        {
            GameOptionsStore.Current.showTips = false;
            Close();
        }
    }
}
