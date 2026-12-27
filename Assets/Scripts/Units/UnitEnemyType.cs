using System.Collections.Generic;
using System.Text;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Maps;
using UnityEngine;

namespace DoorToHeaven.Units
{
    /// <summary>
    /// Type d'un ennemi (étape 38), placé sur chaque ennemi par la construction de la scène (lettre du plan → type).
    /// Au démarrage, il applique les caractéristiques du type : points de vie, précision, arme, armure, grenade,
    /// déplacement, bouclier personnel, et une teinte et une taille provisoires du modèle.
    /// Il s'exécute avant les autres scripts, comme UnitClass pour les soldats.
    /// Il porte aussi l'aura de l'officier : bonus de précision des autres ennemis proches (GetAuraAimBonus).
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)]
    public sealed class UnitEnemyType : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly List<UnitEnemyType> ActiveTypes = new List<UnitEnemyType>();

        [Tooltip("Type de l'ennemi (fichier de données dans Assets/Data/Enemies/).")]
        [SerializeField] private EnemyTypeData data;

        private int aimBonus;
        private int healthBonus;
        private int shieldPercent = 100;
        private Unit unit;
        private MaterialPropertyBlock propertyBlock;

        public EnemyTypeData Data => data;
        public Unit Unit => unit != null ? unit : unit = GetComponent<Unit>();

        /// <summary>Change le type et l'applique tout de suite. Les bonus viennent de la difficulté de la campagne (étape 52).</summary>
        public void Configure(EnemyTypeData typeData, int aim = 0, int health = 0)
        {
            data = typeData;
            aimBonus = aim;
            healthBonus = health;
            Apply();
        }

        /// <summary>
        /// Étape 165 : le bouclier personnel ne démarre qu'avec cette part de ses points. Gardé ici et non dans le bouclier :
        /// le type est appliqué une deuxième fois quand le personnage est activé sur la carte.
        /// </summary>
        public void WeakenShield(int percent)
        {
            shieldPercent = Mathf.Clamp(percent, 0, 100);
            Apply();
        }

        /// <summary>Applique les caractéristiques du type aux composants du personnage.</summary>
        public void Apply()
        {
            if (data == null)
            {
                return;
            }
            if (TryGetComponent(out Health health))
            {
                health.SetMaxHealth(CampaignOptionRules.ScaleHealth(MissionConditions.Options, Mathf.Max(1, data.MaxHealth + healthBonus)));
            }
            if (TryGetComponent(out Combatant combatant))
            {
                combatant.Configure(data.Weapon, Mathf.Clamp(data.Aim + aimBonus, 0, 100));
            }
            if (TryGetComponent(out UnitArmor armor))
            {
                armor.Configure(data.Armor);
            }
            if (TryGetComponent(out UnitGrenades grenades))
            {
                grenades.SetLoadout(data.CarriesGrenade ? grenades.Data : null);
            }
            if (TryGetComponent(out UnitMovement movement))
            {
                movement.SetMovementRange(data.MovementRange);
                movement.IsFixed = data.IsStationary; // étape 94
            }
            if (TryGetComponent(out UnitEnergyShield shield))
            {
                shield.Configure((data.EnergyShield * shieldPercent + 99) / 100);
            }
            if (data.IsCloaked && !TryGetComponent(out UnitCloak _))
            {
                gameObject.AddComponent<UnitCloak>(); // étape 89
            }
            ApplyAppearance();
        }

        /// <summary>
        /// Taille du modèle 3D, et teinte provisoire quand le type utilise le modèle du garde
        /// (un type qui a son propre modèle garde ses couleurs). Les barres de vie et d'armure ne sont pas touchées.
        /// </summary>
        private void ApplyAppearance()
        {
            if (!Application.isPlaying)
            {
                return; // pas de MaterialPropertyBlock ni de changement d'échelle enregistré dans la scène
            }
            if (data.IsStationary)
            {
                CannonView.Attach(gameObject, data);
                return;
            }
            if (data.HasBlockBody)
            {
                ReplicatorView.Attach(gameObject, data);
                return;
            }
            Animator animator = GetComponentInChildren<Animator>(true);
            if (animator != null && animator.transform != transform && !Mathf.Approximately(data.ModelScale, 1f))
            {
                animator.transform.localScale *= data.ModelScale;
            }
            if (data.Tint == Color.white || data.HasOwnModel)
            {
                return;
            }
            propertyBlock ??= new MaterialPropertyBlock();
            foreach (SkinnedMeshRenderer skinned in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                skinned.GetPropertyBlock(propertyBlock);
                propertyBlock.SetColor(BaseColorId, data.Tint);
                skinned.SetPropertyBlock(propertyBlock);
            }
        }

        private void Awake()
        {
            Apply();
        }

        private void OnEnable()
        {
            ActiveTypes.Add(this);
        }

        private void OnDisable()
        {
            ActiveTypes.Remove(this);
        }

        /// <summary>Type d'un personnage (null pour un soldat ou un ennemi sans type).</summary>
        public static EnemyTypeData GetData(Component target)
        {
            return target != null && target.TryGetComponent(out UnitEnemyType type) ? type.data : null;
        }

        /// <summary>Vrai pour un super-soldat (étape 47 : le perturbateur lui fait plus de dégâts).</summary>
        public static bool IsSuperSoldier(Component target)
        {
            EnemyTypeData type = GetData(target);
            return type != null && type.Key == EnemyTypeData.SuperSoldierKey;
        }

        /// <summary>Étape 85 : cette arme ne fait rien à cette cible (arme à énergie contre un Réplicateur).</summary>
        public static bool AbsorbsWeapon(Component target, WeaponData weapon)
        {
            EnemyTypeData type = weapon != null && weapon.IsEnergyWeapon ? GetData(target) : null;
            return type != null && type.ImmuneToEnergy;
        }

        /// <summary>Étape 85 : ennemi d'un essaim ; le détruire d'un tir rend le point d'action.</summary>
        public static bool IsSwarm(Component target)
        {
            EnemyTypeData type = GetData(target);
            return type != null && type.IsSwarm;
        }

        /// <summary>Étape 100 : un tir surchargé peut éliminer un ennemi ordinaire, jamais un chef, un super-soldat, un Ashrak ou une machine.</summary>
        public static bool CanBeExecuted(Component target)
        {
            EnemyTypeData type = GetData(target);
            return type != null && !type.IsStationary && System.Array.IndexOf(ToughKeys, type.Key) < 0;
        }

        private static readonly string[] ToughKeys = { EnemyTypeData.SuperSoldierKey, "montu", "goauld", "ashrak", "mere" };

        /// <summary>Ne souffre pas de ses blessures (étape 113) : véhicule, canon, Réplicateur.</summary>
        public static bool IsMachine(Unit target)
        {
            EnemyTypeData type = GetData(target);
            return target != null && (target.IsVehicle || (type != null && (type.IsStationary || type.HasBlockBody)));
        }

        /// <summary>Étape 94 : canon de défense, fixé au sol.</summary>
        public static bool IsStationary(Component target)
        {
            EnemyTypeData type = GetData(target);
            return type != null && type.IsStationary;
        }

        /// <summary>
        /// Aura de l'officier : le meilleur bonus de précision donné au tireur par un autre ennemi en jeu à
        /// AuraRadius cases ou moins (diagonales comprises). Les bonus de plusieurs officiers ne s'additionnent pas.
        /// Retourne 0 pour un soldat. label reçoit le nom du type qui donne le bonus.
        /// </summary>
        public static int GetAuraAimBonus(Unit shooter, out string label)
        {
            label = null;
            if (shooter == null || shooter.Team != UnitTeam.Enemy || !shooter.IsPlacedOnGrid)
            {
                return 0;
            }
            int best = 0;
            for (int i = 0; i < ActiveTypes.Count; i++)
            {
                UnitEnemyType source = ActiveTypes[i];
                if (source == null || source.data == null || source.data.AuraAimBonus <= best || source.Unit == shooter
                    || !TargetFinder.IsInPlay(source.Unit) || source.Unit.Team != shooter.Team)
                {
                    continue;
                }
                if (IsWithinRadius(source.Unit.GridPosition, shooter.GridPosition, source.data.AuraRadius))
                {
                    best = source.data.AuraAimBonus;
                    label = source.data.DisplayName;
                }
            }
            return best;
        }

        /// <summary>Distance en cases, diagonales comprises (public pour les tests).</summary>
        public static bool IsWithinRadius(Grid.GridPosition center, Grid.GridPosition target, int radius)
        {
            return Mathf.Abs(center.X - target.X) <= radius && Mathf.Abs(center.Z - target.Z) <= radius;
        }

        /// <summary>Capacités du type, une par ligne, pour la fenêtre de détail (F1) ; vide s'il n'en a aucune.</summary>
        public static string FormatTraits(EnemyTypeData type)
        {
            if (type == null)
            {
                return string.Empty;
            }
            var text = new StringBuilder();
            if (type.HasMelee)
            {
                text.Append("Corps à corps : ").Append(type.MeleeName).Append(", ").Append(type.MeleeMinDamage);
                if (type.MeleeMaxDamage != type.MeleeMinDamage)
                {
                    text.Append(" à ").Append(type.MeleeMaxDamage);
                }
                text.Append(" dégâts").Append(type.IsMeleeOnly ? " (pas d'arme à distance)" : string.Empty).Append('\n');
            }
            if (type.IsCloaked)
            {
                text.Append("Camouflage : invisible à plus de ").Append(UnitCloak.RevealRadius)
                    .Append(" cases, sauf quand il vient de frapper. Touché, il ne disparaît pas au tour suivant\n");
            }
            if (type.AuraAimBonus > 0)
            {
                text.Append("Commandement : +").Append(type.AuraAimBonus).Append(" en visée aux autres ennemis à ")
                    .Append(type.AuraRadius).Append(" cases ou moins ; sa chute peut secouer les siens\n");
            }
            if (type.EnergyShield > 0)
            {
                text.Append("Bouclier personnel : arrête ").Append(type.EnergyShield)
                    .Append(" dégâts de tirs et d'explosions (pas les coups au contact)\n");
            }
            if (type.Regeneration > 0)
            {
                text.Append("Symbiote : récupère ").Append(type.Regeneration).Append(" points de vie au début de chaque tour ennemi\n");
            }
            if (type.ImmuneToEnergy)
            {
                text.Append("Absorbe les armes à énergie : lances et zat'nik'tels ne lui font rien. Balles, grenades et coups au contact\n");
            }
            else if (type.ImmuneToStun)
            {
                text.Append("Insensible au zat'nik'tel et à la peur\n");
            }
            if (type.CanSurrender)
            {
                text.Append("Peut se rendre s'il est blessé, isolé, secoué ou sans chef").Append(type.Loyalty > 0 ? " (rarement)" : string.Empty).Append('\n');
            }
            if (type.IsSwarm)
            {
                text.Append("Fragile : le détruire d'un tir rend le point d'action\n");
            }
            if (type.IsStationary)
            {
                text.Append("Fixé au sol : un tir par tour, puis il surveille devant lui\n")
                    .Append("Un Scientifique peut le pirater : ").Append(HackRules.RemoteChance).Append(" % jusqu'à ").Append(HackRules.Range)
                    .Append(" cases, à coup sûr au contact. Un autre soldat peut le saboter au contact\n");
            }
            else if (!type.SeeksCover)
            {
                text.Append("Avance à découvert\n");
            }
            for (int i = 0; i < type.Skills.Count; i++)
            {
                if (type.Skills[i] != null)
                {
                    text.Append(type.Skills[i].DisplayName).Append(" : ").Append(type.Skills[i].Description).Append('\n');
                }
            }
            return text.ToString().TrimEnd('\n');
        }
    }
}
