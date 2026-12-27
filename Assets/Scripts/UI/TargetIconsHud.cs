using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Ciblage rapide (GameDesign, section « Combat ») : pendant toute visée d'un ennemi (tir, tir de l'Assaut éclair,
    /// tir de suppression), une rangée d'icônes au-dessus des boutons d'action, une par cible possible, de la meilleure
    /// à la moins bonne chance de toucher. Clic sur une icône : la cible est choisie et la caméra se tourne vers elle ;
    /// le tir reste à confirmer. La touche W fait la même chose avec la cible suivante (TargetingController).
    /// Les icônes sont copiées d'un modèle et réutilisées d'une visée à l'autre.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TargetIconsHud : MonoBehaviour
    {
        [Tooltip("Mode visée (sur Squad). Si vide, il est recherché.")]
        [SerializeField] private TargetingController targeting;
        [Tooltip("Modèle d'icône (objet désactivé), copié pour chaque cible dans le même parent.")]
        [SerializeField] private TargetIcon iconTemplate;

        private readonly List<TargetIcon> icons = new List<TargetIcon>();
        private readonly List<Unit> iconTargets = new List<Unit>();

        /// <summary>Modèle d'icône, repris par la rangée des ennemis en vue (étape 153).</summary>
        internal TargetIcon Template => iconTemplate;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(TargetingController targetingController, TargetIcon template)
        {
            targeting = targetingController;
            iconTemplate = template;
        }

        /// <summary>Le carré d'une icône n'a de place que pour deux lettres.</summary>
        private const int MaxLetters = 2;

        /// <summary>
        /// Lettre de la cible (public pour les tests) : dernier mot du nom en majuscules (« Garde A » donne « A »),
        /// les deux premières lettres du nom quand il n'a pas de lettre (« Mère des Réplicateurs » donne « MÈ »),
        /// « ? » sans nom.
        /// </summary>
        public static string FormatTargetLetter(string unitName)
        {
            if (string.IsNullOrWhiteSpace(unitName))
            {
                return "?";
            }
            string trimmed = unitName.Trim();
            int lastSpace = trimmed.LastIndexOf(' ');
            string lastWord = trimmed.Substring(lastSpace + 1);
            if (lastWord.Length > MaxLetters)
            {
                lastWord = trimmed.Substring(0, MaxLetters);
            }
            return lastWord.ToUpperInvariant();
        }

        /// <summary>
        /// Vrai si la visée a un taux de succès à afficher sous les icônes (public pour les tests). Le tir de suppression
        /// ne fait ni jet ni dégâts, l'Onde de force touche toujours : pas de pourcentage.
        /// </summary>
        public static bool ShowsHitChance(AimPurpose purpose)
        {
            return purpose != AimPurpose.Suppression && purpose != AimPurpose.Mark && purpose != AimPurpose.AncientWave;
        }

        /// <summary>Chance de toucher affichée sous l'icône (public pour les tests), bornée entre 0 et 100 : « 65 % ».</summary>
        public static string FormatHitChance(int hitChance)
        {
            return Mathf.Clamp(hitChance, 0, 100) + " %";
        }

        private void Awake()
        {
            if (targeting == null)
            {
                targeting = FindAnyObjectByType<TargetingController>();
            }
            if (iconTemplate != null)
            {
                iconTemplate.gameObject.SetActive(false);
            }
            if (targeting == null || iconTemplate == null)
            {
                Debug.LogError("[TargetIconsHud] Mode visée ou modèle d'icône manquant : le ciblage rapide par icônes est désactivé.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            targeting.AimStarted += Rebuild;
            targeting.AimEnded += Rebuild;
            targeting.TargetChanged += RefreshSelection;
            Rebuild();
        }

        private void OnDisable()
        {
            if (targeting != null)
            {
                targeting.AimStarted -= Rebuild;
                targeting.AimEnded -= Rebuild;
                targeting.TargetChanged -= RefreshSelection;
            }
        }

        /// <summary>Une icône par cible visible pendant la visée, aucune en dehors.</summary>
        private void Rebuild()
        {
            iconTargets.Clear();
            IReadOnlyList<Unit> targets = targeting.IsAiming ? targeting.VisibleTargets : null;
            IReadOnlyList<int> chances = targeting.TargetHitChances;
            int count = targets != null ? targets.Count : 0;
            bool showHitChance = ShowsHitChance(targeting.Purpose);

            for (int i = 0; i < count; i++)
            {
                TargetIcon icon = GetOrCreateIcon(i);
                Unit target = targets[i];
                iconTargets.Add(target);
                int chance = i < chances.Count ? chances[i] : 0;
                icon.SetContent(FormatTargetLetter(target.DisplayName), showHitChance ? FormatHitChance(chance) : null);
                icon.name = "TargetIcon_" + target.DisplayName;
                if (!icon.gameObject.activeSelf)
                {
                    icon.gameObject.SetActive(true);
                }
            }
            for (int i = count; i < icons.Count; i++)
            {
                if (icons[i].gameObject.activeSelf)
                {
                    icons[i].gameObject.SetActive(false);
                }
            }
            RefreshSelection();
        }

        private void RefreshSelection()
        {
            Unit current = targeting.IsAiming ? targeting.CurrentTarget : null;
            for (int i = 0; i < iconTargets.Count; i++)
            {
                icons[i].SetSelected(iconTargets[i] == current);
            }
        }

        private TargetIcon GetOrCreateIcon(int index)
        {
            if (index < icons.Count)
            {
                return icons[index];
            }

            TargetIcon icon = Instantiate(iconTemplate, iconTemplate.transform.parent);
            int iconIndex = index; // l'icône garde sa place : la cible est relue au moment du clic
            if (icon.Button != null)
            {
                icon.Button.onClick.AddListener(() => OnIconClicked(iconIndex));
            }
            icons.Add(icon);
            return icon;
        }

        private void OnIconClicked(int index)
        {
            if (index < iconTargets.Count)
            {
                targeting.SelectTarget(iconTargets[index]);
            }
            // Sinon la touche Entrée (« Submit » de l'interface) cliquerait à nouveau sur l'icône au lieu de tirer.
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
        }
    }
}
