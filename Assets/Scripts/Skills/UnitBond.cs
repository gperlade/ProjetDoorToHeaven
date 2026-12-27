using System;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Skills
{
    /// <summary>
    /// Binôme d'un soldat en mission (étape 64), posé par la campagne (CampaignMissionBridge) sur les deux soldats quand ils partent
    /// ensemble. Proches l'un de l'autre, ils visent mieux et sont plus durs à toucher (lu par ShotPrediction). Quand l'un tombe,
    /// l'autre a un bonus de visée pendant quelques tours (UnitBuffs, donc gardé par la sauvegarde en mission).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Unit))]
    public sealed class UnitBond : MonoBehaviour
    {
        private Unit unit;
        private Health partnerHealth;
        private int fallenAim;
        private int fallenTurns;

        /// <summary>Un soldat se bat pour son binôme qui vient de tomber (texte flottant).</summary>
        public static event Action<Unit, string> PartnerFell;

        public Unit Partner { get; private set; }
        public string LevelName { get; private set; } = string.Empty;
        public int Aim { get; private set; }
        public int Defense { get; private set; }
        public int Radius { get; private set; }

        /// <summary>Vrai si les deux soldats sont en jeu et assez proches.</summary>
        public bool IsActive => IsActiveAt(Unit.GridPosition);

        /// <summary>Même question si ce soldat se trouvait sur cette case.</summary>
        private bool IsActiveAt(GridPosition cell) => Partner != null && TargetFinder.IsInPlay(Unit) && TargetFinder.IsInPlay(Partner)
            && UnitEnemyType.IsWithinRadius(Partner.GridPosition, cell, Radius);

        private Unit Unit => unit != null ? unit : unit = GetComponent<Unit>();

        public void Configure(Unit partner, string levelName, int aim, int defense, int radius, int aimWhenFallen, int turnsWhenFallen)
        {
            Unsubscribe();
            Partner = partner;
            LevelName = levelName ?? string.Empty;
            Aim = aim;
            Defense = defense;
            Radius = radius;
            fallenAim = aimWhenFallen;
            fallenTurns = turnsWhenFallen;
            if (isActiveAndEnabled)
            {
                Subscribe();
            }
        }

        private void OnEnable() => Subscribe();

        private void OnDisable() => Unsubscribe();

        private void Subscribe()
        {
            Unsubscribe();
            partnerHealth = Partner != null ? Partner.GetComponent<Health>() : null;
            if (partnerHealth != null)
            {
                partnerHealth.Died += OnPartnerDown;
            }
        }

        private void Unsubscribe()
        {
            if (partnerHealth != null)
            {
                partnerHealth.Died -= OnPartnerDown;
            }
            partnerHealth = null;
        }

        private void OnPartnerDown(Health health)
        {
            if (fallenAim <= 0 || !TargetFinder.IsInPlay(Unit))
            {
                return;
            }
            string label = "Pour " + Partner.DisplayName;
            UnitBuffs buffs = TryGetComponent(out UnitBuffs existing) ? existing : gameObject.AddComponent<UnitBuffs>();
            buffs.Apply(BuffType.Aim, fallenAim, 0, fallenTurns, label);
            PartnerFell?.Invoke(Unit, label + " !");
        }

        /// <summary>Bonus de visée du tireur, placé sur cette case, grâce à son binôme (0 : aucun, ou trop loin).</summary>
        public static int GetAimBonus(Unit shooter, GridPosition cell, out string label) => Get(shooter, cell, true, out label);

        /// <summary>Malus des tirs contre cette cible grâce à son binôme (0 : aucun, ou trop loin).</summary>
        public static int GetDefense(Unit target, out string label) => Get(target, target != null ? target.GridPosition : default, false, out label);

        private static int Get(Unit owner, GridPosition cell, bool aim, out string label)
        {
            label = null;
            if (owner == null || !owner.TryGetComponent(out UnitBond bond) || !bond.IsActiveAt(cell))
            {
                return 0;
            }
            label = "Binôme";
            return aim ? bond.Aim : bond.Defense;
        }

        /// <summary>Ligne de la fenêtre de détail (F1) ; vide sans binôme dans la mission.</summary>
        public static string Format(Unit owner)
        {
            if (owner == null || !owner.TryGetComponent(out UnitBond bond) || bond.Partner == null)
            {
                return string.Empty;
            }
            string effect = (bond.Aim > 0 ? $"+{bond.Aim} en visée" : string.Empty)
                + (bond.Aim > 0 && bond.Defense > 0 ? ", " : string.Empty)
                + (bond.Defense > 0 ? $"+{bond.Defense} en défense" : string.Empty);
            string state = bond.IsActive ? effect
                : TargetFinder.IsInPlay(bond.Partner) ? $"trop loin ({effect} à {bond.Radius} cases ou moins)" : "hors de combat";
            return $"Binôme avec {bond.Partner.DisplayName} : {state}";
        }
    }
}
