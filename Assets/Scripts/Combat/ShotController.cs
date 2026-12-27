using System;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Exécute les tirs, placé sur "Squad" à côté de TargetingController.
    /// Tirs du joueur : confirmés en mode visée (TargetingController.ShotConfirmed).
    /// Tirs des ennemis : demandés par l'intelligence artificielle avec Fire().
    /// Pour chaque tir : le tireur dépense 1 point d'action et 1 munition, le tir est résolu (touché ou raté, dégâts),
    /// les dégâts sont appliqués à la cible, puis ShotResolved prévient les affichages (trait, texte flottant).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TargetingController))]
    public sealed class ShotController : MonoBehaviour
    {
        private const string LogPrefix = "[ShotController] ";

        /// <summary>
        /// Coût d'un tir en points d'action : 1 sur 2, soit jusqu'à 2 tirs par tour (GameDesign) ; 2 pour un fusil de précision (étape 132).
        /// </summary>
        public static int GetShotCost(Unit shooter)
        {
            return shooter != null && shooter.TryGetComponent(out Combatant combatant) ? combatant.ShotCost : 1;
        }

        private TargetingController targeting;
        private IRandomSource random;
        private GrenadeThrower explosives;

        /// <summary>Prévient qu'un tir vient d'être résolu (tireur, cible, résultat).</summary>
        public event Action<Unit, Unit, ShotResult> ShotResolved;

        /// <summary>Prévient qu'un tir vient d'éliminer sa cible, avant ShotResolved, avec sa prévision (faits d'armes, étape 114).</summary>
        public event Action<ShotPrediction> TargetEliminated;

        /// <summary>Étape 85 : un petit Réplicateur détruit d'un tir a rendu son point d'action au tireur.</summary>
        public event Action<Unit> ShotChained;

        /// <summary>Tir sur autre chose qu'un personnage (tireur, point visé) : fût ou conteneur (étape 87), leurre (étape 90).</summary>
        public event Action<Unit, Vector3> CoverShot;

        /// <summary>État des dés, enregistré avec la mission (étape 55).</summary>
        internal uint RandomState
        {
            get => CombatRandomSource.GetState(random ??= new CombatRandomSource());
            set => CombatRandomSource.SetState(random ??= new CombatRandomSource(), value);
        }

        /// <summary>Remplace la source de hasard (utile pour des tests). Par défaut : vrai hasard.</summary>
        public void SetRandomSource(IRandomSource source)
        {
            random = source ?? new CombatRandomSource();
        }

        /// <summary>Tirage de 0 à 99 (piratage, étape 94), pris dans la même suite que les tirs : une mission reprise donne le même résultat.</summary>
        internal int RollPercent()
        {
            random ??= new CombatRandomSource();
            return random.Range(0, 100);
        }

        /// <summary>
        /// Exécute un tir préparé (prévision calculée juste avant : tireur, cible, chance, dégâts).
        /// Retourne false, sans rien faire, si le tir est impossible (prévision incomplète, chargeur vide, plus de point d'action).
        /// </summary>
        /// <param name="spendActionPoint">
        /// Faux pour un tir de réaction (vigilance) : les points ont déjà été dépensés à l'activation.
        /// </param>
        public bool Fire(ShotPrediction prediction, bool spendActionPoint = true)
        {
            Unit shooter = prediction != null ? prediction.Shooter : null;
            Unit target = prediction != null ? prediction.Target : null;
            if (shooter == null || target == null)
            {
                return false;
            }

            if (!TryPay(shooter, spendActionPoint, out UnitActionPoints points))
            {
                return false;
            }

            random ??= new CombatRandomSource();
            ShotResult result = ShotResolver.Resolve(prediction.HitChance, prediction.MinDamage, prediction.MaxDamage,
                prediction.CriticalChance, prediction.CriticalBonusDamage, random);
            Debug.Log(LogPrefix + $"{shooter.DisplayName} tire sur {target.DisplayName} : tirage {result.Roll} pour {prediction.HitChance} % → "
                + (result.IsHit ? $"touché{(result.IsCritical ? " (CRITIQUE)" : string.Empty)}, {result.Damage} dégâts." : "raté."), this);

            bool missed = !result.IsHit;
            int graze = missed && !prediction.IsAbsorbed ? UnitWeaponModule.Get(shooter, ModuleEffect.GrazeDamage) : 0; // étape 100
            if (graze > 0)
            {
                result = result.AsGraze(graze);
                DamageRules.ApplyDamage(target, graze, false, true, shooter);
            }
            else if (result.IsHit && IsExecution(shooter, target, prediction))
            {
                result = result.AsExecution(Mathf.Max(1, target.GetComponent<Health>().Current));
                DamageRules.ApplyDamage(target, result.Damage, false, true, shooter, true);
                Debug.Log(LogPrefix + $"{shooter.DisplayName} élimine {target.DisplayName} d'un tir surchargé.", this);
            }
            else if (result.IsHit)
            {
                WeaponData weapon = shooter.TryGetComponent(out Combatant shooterCombat) ? shooterCombat.Weapon : null;
                // Zat'nik'tel (étape 38) : un premier tir assomme, un second neutralise ; un bouclier actif arrête tout.
                StunOutcome stun = StunRules.Resolve(weapon != null && weapon.StunsTarget, true, UnitEnergyShield.IsUp(target),
                    UnitStun.IsStunned(target), UnitStun.IsImmune(target));
                ArmorHit armorHit;
                if (prediction.IsAbsorbed)
                {
                    // Étape 85 : un Réplicateur absorbe les armes à énergie (« Absorbé »).
                    armorHit = new ArmorHit(0, result.Damage, UnitArmor.GetCurrent(target), 0);
                }
                else if (stun == StunOutcome.Neutralized && target.TryGetComponent(out Health targetHealth))
                {
                    // Neutralisé : tous ses points de vie, sans armure (soldat à terre, ennemi éliminé).
                    int lethal = Mathf.Max(1, targetHealth.Current);
                    result = result.WithStun(lethal, stun);
                    armorHit = DamageRules.ApplyDamage(target, lethal, false, true, shooter, true);
                }
                else
                {
                    result = result.WithStun(result.Damage, stun);
                    // L'armure encaisse d'abord (destructrice selon l'arme) ; un coup critique l'ignore.
                    armorHit = DamageRules.ApplyDamage(target, result.Damage, DestroysArmor(shooter, weapon), result.IsCritical, shooter);
                }
                result = result.WithAbsorbed(armorHit);
                if (armorHit.Absorbed > 0)
                {
                    Debug.Log(LogPrefix + $"Armure de {target.DisplayName} : {armorHit.Absorbed} dégât(s) arrêté(s), {armorHit.ArmorAfter} point(s) restant(s).", this);
                }
                if (armorHit.ShieldAbsorbed > 0)
                {
                    Debug.Log(LogPrefix + $"Bouclier de {target.DisplayName} : {armorHit.ShieldAbsorbed} dégât(s) arrêté(s).", this);
                }
                if (stun == StunOutcome.Stunned && target.TryGetComponent(out UnitStun targetStun))
                {
                    targetStun.TryStun();
                }
            }

            if (target.IsEliminated)
            {
                TargetEliminated?.Invoke(prediction);
            }
            if (spendActionPoint && target.IsEliminated && UnitEnemyType.IsSwarm(target) && points != null && points.Restore(GetShotCost(shooter)) > 0)
            {
                Debug.Log(LogPrefix + $"{shooter.DisplayName} enchaîne : son point d'action lui est rendu.", this);
                ShotChained?.Invoke(shooter);
            }
            else if (spendActionPoint && points != null && IsLucky(UnitWeaponModule.Get(shooter, ModuleEffect.FreeShot)) && points.Restore(GetShotCost(shooter)) > 0)
            {
                Debug.Log(LogPrefix + $"{shooter.DisplayName} : détente sensible, le tir ne coûte rien.", this);
                ShotChained?.Invoke(shooter);
            }
            ShotResolved?.Invoke(shooter, target, result);
            if (missed)
            {
                HitExplosive(shooter, prediction.TargetExplosive);
            }
            return true;
        }

        /// <summary>Tirage d'un effet de pièce d'arme : aucun tirage si la chance est nulle, pour ne rien changer aux tirs ordinaires.</summary>
        private bool IsLucky(int chance) => chance > 0 && random.Range(0, 100) < chance;

        /// <summary>Arme destructrice, ou munitions perforantes dans une arme à balles (étape 120).</summary>
        internal static bool DestroysArmor(Unit shooter, WeaponData weapon)
        {
            return weapon != null && (weapon.DestroysArmor || (!weapon.IsEnergyWeapon && UnitPerks.Get(shooter, PerkType.ArmorShred) > 0));
        }

        /// <summary>Surcharge (étape 100) : ce tir réussi élimine-t-il la cible ? Jamais un chef, un super-soldat ni une machine.</summary>
        private bool IsExecution(Unit shooter, Unit target, ShotPrediction prediction)
        {
            return !prediction.IsAbsorbed && UnitEnemyType.CanBeExecuted(target) && !UnitEnergyShield.IsUp(target)
                && IsLucky(UnitWeaponModule.Get(shooter, ModuleEffect.Execute));
        }

        /// <summary>
        /// Tir volontaire sur une couverture explosive (étape 87) : même prix qu'un tir, et il touche toujours. Faux si le tir est impossible.
        /// </summary>
        public bool FireAtCover(Unit shooter, ExplosiveCover cover)
        {
            if (explosives == null)
            {
                explosives = FindAnyObjectByType<GrenadeThrower>();
            }
            if (shooter == null || cover == null || explosives == null || !TryPay(shooter, true, out _))
            {
                return false;
            }
            Debug.Log(LogPrefix + $"{shooter.DisplayName} tire sur : {cover.DisplayName}.", this);
            CoverShot?.Invoke(shooter, cover.transform.position + Vector3.up * ExplosiveTargeting.AimHeight);
            explosives.Trigger(shooter, cover);
            return true;
        }

        /// <summary>Tir d'un ennemi sur un leurre holographique (étape 90) : même prix qu'un tir. Faux si le tir est impossible.</summary>
        public bool FireAtDecoy(Unit shooter, FieldDevice decoy)
        {
            FieldDevices field = FieldDevices.Active;
            if (shooter == null || decoy == null || field == null || !TryPay(shooter, true, out _))
            {
                return false;
            }
            Debug.Log(LogPrefix + $"{shooter.DisplayName} tire sur un leurre en {decoy.Cell}.", this);
            CoverShot?.Invoke(shooter, field.GetWorldPosition(decoy) + Vector3.up * DecoyAimHeight);
            field.HitDecoy(decoy);
            return true;
        }

        /// <summary>
        /// Tir de réaction sur une cible volante (planeur, étape 99) : 1 munition, le point d'action est déjà payé par la vigilance. Retourne les
        /// dégâts (0 : raté), ou −1 si le tir est impossible.
        /// </summary>
        public int FireAtFlyer(Unit shooter, Vector3 point, int hitChance)
        {
            if (shooter == null || !shooter.TryGetComponent(out Combatant combatant) || combatant.Weapon == null || !TryPay(shooter, false, out _))
            {
                return -1;
            }
            random ??= new CombatRandomSource();
            WeaponData weapon = combatant.Weapon;
            ShotResult result = ShotResolver.Resolve(hitChance, weapon.MinDamage, weapon.MaxDamage, weapon.CriticalChance, weapon.CriticalBonusDamage, random);
            Debug.Log(LogPrefix + $"{shooter.DisplayName} tire sur le planeur ({hitChance} %) : {(result.IsHit ? result.Damage + " dégâts" : "raté")}.", this);
            CoverShot?.Invoke(shooter, result.IsHit ? point : point + Vector3.up * FlyerMissOffset);
            return result.IsHit ? result.Damage : 0;
        }

        private const float FlyerMissOffset = 3f;
        private const float DecoyAimHeight = 1.1f;

        /// <summary>Paie un tir : 1 munition, et ses points d'action sauf si le tir est déjà payé. Faux, sans rien dépenser, si c'est impossible.</summary>
        private bool TryPay(Unit shooter, bool spendActionPoint, out UnitActionPoints points)
        {
            points = null;
            // Chargeur vide (GameDesign, « Arsenal ») : le tir est refusé (le mode visée et l'IA le vérifient déjà).
            if (!UnitAmmo.HasAmmo(shooter))
            {
                Debug.LogWarning(LogPrefix + $"{shooter.DisplayName} a un chargeur vide : tir annulé.", this);
                return false;
            }

            // Le tir coûte 1 point d'action (2 au fusil de précision). Sans point, le tir est refusé par sécurité
            // (le mode visée et l'intelligence artificielle vérifient déjà qu'il en reste un).
            shooter.TryGetComponent(out points);
            if (spendActionPoint && points != null && !points.TrySpend(GetShotCost(shooter)))
            {
                Debug.LogWarning(LogPrefix + $"{shooter.DisplayName} n'a plus de point d'action : tir annulé.", this);
                return false;
            }

            if (shooter.TryGetComponent(out UnitAmmo ammo))
            {
                ammo.TrySpend();
            }

            return true;
        }

        /// <summary>Étape 69 : le tir raté finit dans la couverture de la cible ; un fût ou un conteneur peut exploser.</summary>
        private void HitExplosive(Unit shooter, ExplosiveCover cover)
        {
            if (cover == null || random.Range(0, 100) >= cover.MissChance)
            {
                return;
            }
            if (explosives == null)
            {
                explosives = FindAnyObjectByType<GrenadeThrower>();
            }
            if (explosives != null)
            {
                explosives.Trigger(shooter, cover);
            }
        }

        private void Awake()
        {
            targeting = GetComponent<TargetingController>();
            random ??= new CombatRandomSource();
        }

        private void OnEnable()
        {
            targeting.ShotConfirmed += OnShotConfirmed;
            targeting.ExplosiveConfirmed += OnExplosiveConfirmed;
        }

        private void OnDisable()
        {
            targeting.ShotConfirmed -= OnShotConfirmed;
            targeting.ExplosiveConfirmed -= OnExplosiveConfirmed;
        }

        private void OnExplosiveConfirmed(Unit shooter, ExplosiveCover cover) => FireAtCover(shooter, cover);

        private void OnShotConfirmed(ShotPrediction prediction)
        {
            // Le tir de l'Assaut éclair et le Tir ajusté sont payés par la compétence (GameDesign, « Classes et compétences »).
            Fire(prediction, targeting.Purpose != AimPurpose.AssaultShot && targeting.Purpose != AimPurpose.AimedShot);
        }
    }
}
