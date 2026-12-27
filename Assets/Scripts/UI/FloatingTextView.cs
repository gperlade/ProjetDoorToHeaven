using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Objectives;
using DoorToHeaven.Skills;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Textes flottants des tirs (« −4 », « CRITIQUE −6 » en orange, « Raté ») et des grenades (« −3 » sur chaque personnage touché), placé sur le Canvas de l'interface.
    /// Chaque texte apparaît au-dessus de la cible, monte puis s'efface. Les textes sont des copies
    /// d'un modèle désactivé, réutilisées d'un tir à l'autre.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FloatingTextView : MonoBehaviour
    {
        private sealed class Entry
        {
            public Text Label;
            public Vector3 WorldPosition;
            public float Age;
            public Color Color;
        }

        [Tooltip("Contrôleur des tirs à écouter. Si vide, celui de la scène est recherché.")]
        [SerializeField] private ShotController shots;
        [Tooltip("Lanceur de grenades à écouter (facultatif). Si vide, il est recherché.")]
        [SerializeField] private GrenadeThrower grenades;
        [Tooltip("Compétences actives à écouter (facultatif). Si vide, elles sont recherchées.")]
        [SerializeField] private SkillController skills;
        [Tooltip("Passifs qui agissent d'eux-mêmes (facultatif). Si vide, ils sont recherchés.")]
        [SerializeField] private PassiveEffectsController passives;
        [Tooltip("Corps à corps à écouter (facultatif, étape 38). Si vide, il est recherché.")]
        [SerializeField] private MeleeController melee;
        [Tooltip("Modèle de texte (objet désactivé, enfant du Canvas).")]
        [SerializeField] private Text template;
        [Tooltip("Hauteur de départ au-dessus des pieds de la cible, en mètres.")]
        [SerializeField, Min(0f)] private float startHeight = 2.6f;
        [Tooltip("Vitesse de montée, en mètres par seconde.")]
        [SerializeField, Min(0f)] private float riseSpeed = 0.6f;
        [Tooltip("Durée d'affichage, en secondes.")]
        [SerializeField, Min(0.1f)] private float duration = 1.4f;
        [SerializeField] private Color damageColor = new Color(1f, 0.35f, 0.25f);
        [SerializeField] private Color missColor = new Color(0.85f, 0.85f, 0.85f);
        [Tooltip("Couleur de « Absorbé » : l'armure a arrêté tous les dégâts.")]
        [SerializeField] private Color absorbedColor = new Color(0.45f, 0.75f, 1f);
        [Tooltip("Couleur d'un coup critique.")]
        [SerializeField] private Color criticalColor = new Color(1f, 0.62f, 0.12f);
        [SerializeField] private Color skillColor = new Color(0.45f, 1f, 0.55f);
        [Tooltip("« SECOUÉ » (étape 66).")]
        [SerializeField] private Color shakenColor = new Color(0.80f, 0.60f, 1f);

        private readonly List<Entry> active = new List<Entry>();
        private readonly Stack<Text> pool = new Stack<Text>();
        private Camera mainCamera;
        private EnemySkillController enemySkills;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(ShotController shotController, Text textTemplate, GrenadeThrower grenadeThrower = null, SkillController skillController = null,
            PassiveEffectsController passiveEffects = null)
        {
            skills = skillController;
            passives = passiveEffects;
            shots = shotController;
            grenades = grenadeThrower;
            template = textTemplate;
        }

        /// <summary>Vrai si cet objet est un des textes affichés (la caméra d'action les laisse visibles, étape 110).</summary>
        internal bool Owns(Transform label) => active.Exists(entry => entry.Label.transform == label);

        private void Awake()
        {
            if (shots == null)
            {
                shots = FindAnyObjectByType<ShotController>();
            }
            if (grenades == null)
            {
                grenades = FindAnyObjectByType<GrenadeThrower>();
            }
            if (skills == null)
            {
                skills = FindAnyObjectByType<SkillController>();
            }
            if (passives == null)
            {
                passives = FindAnyObjectByType<PassiveEffectsController>();
            }
            if (melee == null)
            {
                melee = FindAnyObjectByType<MeleeController>();
            }
            enemySkills = FindAnyObjectByType<EnemySkillController>(); // étape 42 (facultatif)
            if (template != null)
            {
                template.gameObject.SetActive(false);
            }
        }

        private void OnEnable()
        {
            UnitBond.PartnerFell += OnPartnerFell;
            UnitMorale.Shaken += OnShaken;
            CacheController.Taken += OnCacheTaken;
            LootController.Taken += OnLootTaken;
            CaptureInteraction.Captured += OnEnemyCaptured;
            EvacuationObjective.VillagerLeft += OnVillagerLeft;
            InhabitantController.Helped += OnInhabitantHelped;
            InhabitantController.Killed += OnInhabitantKilled;
            StudyObjective.Studied += OnSlabStudied;
            EvacuationObjective.InfiltratorSensed += OnInfiltratorSensed;
            EnemyTurnController.Regenerated += OnRegenerated;
            CannonInteraction.HackAttempted += OnHackAttempted;
            SurrenderInteraction.Answered += OnSurrenderAnswered;
            TacticalFeats.Earned += OnFeatEarned;
            UnitVeil.Switched += OnVeilSwitched;
            UnitNishta.Switched += OnNishtaSwitched;
            FieldDevices.Burned += OnBurned;
            if (shots != null)
            {
                shots.ShotResolved += OnShotResolved;
                if (targeting == null)
                {
                    targeting = FindAnyObjectByType<TargetingController>();
                }
                if (targeting != null)
                {
                    targeting.ShotConfirmed += OnShotConfirmed;
                }
                shots.ShotChained += OnShotChained;
            }
            if (grenades != null)
            {
                grenades.Exploded += OnGrenadeExploded;
                grenades.Treated += OnTreated;
            }
            if (skills != null)
            {
                skills.SkillUsed += OnSkillUsed;
            }
            if (passives != null)
            {
                passives.PassiveTriggered += OnPassiveTriggered;
            }
            if (melee != null)
            {
                melee.Struck += OnShotResolved;
            }
            if (enemySkills != null)
            {
                enemySkills.SkillUsed += OnEnemySkillUsed;
            }
        }

        private void OnDisable()
        {
            UnitBond.PartnerFell -= OnPartnerFell;
            UnitMorale.Shaken -= OnShaken;
            CacheController.Taken -= OnCacheTaken;
            LootController.Taken -= OnLootTaken;
            CaptureInteraction.Captured -= OnEnemyCaptured;
            EvacuationObjective.VillagerLeft -= OnVillagerLeft;
            InhabitantController.Helped -= OnInhabitantHelped;
            InhabitantController.Killed -= OnInhabitantKilled;
            StudyObjective.Studied -= OnSlabStudied;
            EvacuationObjective.InfiltratorSensed -= OnInfiltratorSensed;
            EnemyTurnController.Regenerated -= OnRegenerated;
            CannonInteraction.HackAttempted -= OnHackAttempted;
            SurrenderInteraction.Answered -= OnSurrenderAnswered;
            TacticalFeats.Earned -= OnFeatEarned;
            UnitVeil.Switched -= OnVeilSwitched;
            UnitNishta.Switched -= OnNishtaSwitched;
            FieldDevices.Burned -= OnBurned;
            if (shots != null)
            {
                shots.ShotResolved -= OnShotResolved;
                if (targeting != null)
                {
                    targeting.ShotConfirmed -= OnShotConfirmed;
                }
                shots.ShotChained -= OnShotChained;
            }
            if (grenades != null)
            {
                grenades.Exploded -= OnGrenadeExploded;
                grenades.Treated -= OnTreated;
            }
            if (skills != null)
            {
                skills.SkillUsed -= OnSkillUsed;
            }
            if (passives != null)
            {
                passives.PassiveTriggered -= OnPassiveTriggered;
            }
            if (melee != null)
            {
                melee.Struck -= OnShotResolved;
            }
            if (enemySkills != null)
            {
                enemySkills.SkillUsed -= OnEnemySkillUsed;
            }
        }

        /// <summary>
        /// Texte d'un tir ou d'un coup (public pour les tests) : « Raté », « −3 », « CRITIQUE −6 », « Absorbé »,
        /// et depuis l'étape 38 : « Bouclier » (tout arrêté par le bouclier personnel), « ASSOMMÉ −1 », « NEUTRALISÉ ».
        /// </summary>
        public static string FormatShotText(ShotResult result)
        {
            if (!result.IsHit)
            {
                return "Raté";
            }
            if (result.IsGraze)
            {
                return "Éraflure " + FormatDamageText(result.HealthDamage, result.Damage); // crosse de tir (étape 100)
            }
            if (result.Stun == StunOutcome.Neutralized)
            {
                return StunRules.FormatOutcome(result.Stun);
            }
            string damage = result.HealthDamage <= 0 && result.ShieldAbsorbed > 0 && result.ArmorAbsorbed == 0
                ? "Bouclier"
                : FormatDamageText(result.HealthDamage, result.Damage);
            if (result.Stun == StunOutcome.Stunned || result.Stun == StunOutcome.Immune)
            {
                damage = StunRules.FormatOutcome(result.Stun) + " " + damage;
            }
            return result.IsCritical ? "CRITIQUE " + damage : damage;
        }

        /// <summary>Dégâts reçus par les points de vie : « −3 », ou « Absorbé » si l'armure a tout arrêté (public pour les tests).</summary>
        public static string FormatDamageText(int healthDamage, int totalDamage)
        {
            return healthDamage <= 0 && totalDamage > 0 ? "Absorbé" : "\u2212" + healthDamage;
        }

        /// <summary>Tir du joueur (étape 128) : sa chance de toucher va dans le journal. Celle des ennemis est déjà annoncée.</summary>
        private void OnShotConfirmed(ShotPrediction prediction)
        {
            confirmedShooter = prediction.Shooter;
            confirmedChance = prediction.HitChance;
        }

        private Unit confirmedShooter;
        private int confirmedChance;
        private TargetingController targeting;

        private void OnShotResolved(Unit shooter, Unit target, ShotResult result)
        {
            CombatLog.AddShot(shooter, target, FormatShotText(result), shooter == confirmedShooter ? confirmedChance : -1); // étape 128
            confirmedShooter = null;
            Show(FormatShotText(result), target.transform.position,
                result.IsCritical ? criticalColor : result.IsFullyAbsorbed ? absorbedColor : result.IsHit ? damageColor : missColor);
        }

        /// <summary>Petit Réplicateur détruit d'un tir (étape 85) : le tireur récupère son point d'action.</summary>
        private void OnShotChained(Unit shooter) => Show(ChainText, shooter, skillColor);

        public const string ChainText = "ENCHAÎNE +1 PA";

        private void OnGrenadeExploded(GrenadeExplosion explosion)
        {
            var log = new List<string>(); // étape 128 : une seule ligne pour toute l'explosion
            for (int i = 0; i < explosion.Victims.Count; i++)
            {
                Unit victim = explosion.Victims[i];
                if (victim != null && UnitVisibility.IsVisibleToPlayer(victim)) // brouillard de guerre : rien au-dessus d'un garde caché
                {
                    if (explosion.IsStun)
                    {
                        string stunText = StunRules.FormatOutcome(explosion.Stuns[i]);
                        Show(stunText.Length > 0 ? stunText : "Bouclier", victim.transform.position, skillColor);
                        if (explosion.Damage <= 0)
                        {
                            log.Add($"{CombatLog.Name(victim)} {(stunText.Length > 0 ? stunText : "Bouclier")}");
                            continue;
                        }
                    }
                    int healthDamage = explosion.GetHealthDamage(i);
                    Show(FormatDamageText(healthDamage, explosion.Damage), victim.transform.position, healthDamage > 0 ? damageColor : absorbedColor);
                    log.Add($"{CombatLog.Name(victim)} {FormatDamageText(healthDamage, explosion.Damage)}{CombatLog.FormatFall(victim)}");
                }
            }
            if (log.Count > 0)
            {
                CombatLog.Add($"Explosion{(explosion.Thrower != null ? $" ({CombatLog.Name(explosion.Thrower)})" : string.Empty)} : {string.Join(", ", log)}");
            }
        }

        /// <summary>Dalle des Anciens (étape 125), au-dessus de celui qui la lit.</summary>
        private void OnSlabStudied(Unit unit, int slab, bool read) => Show(read ? "DALLE DÉCHIFFRÉE" : "À MOITIÉ LUE", unit, skillColor);

        /// <summary>Étape 124 : « FEU −2 » au-dessus de celui qui est resté dans les flammes.</summary>
        private void OnBurned(Unit unit, int lost)
        {
            if (UnitVisibility.IsVisibleToPlayer(unit))
            {
                Show("FEU \u2212" + lost, unit, damageColor);
            }
        }

        private void OnCacheTaken(MissionCache cache, Unit unit)
        {
            Show(CacheRules.FormatTaken(cache.Naquadah, cache.Trinium), unit, skillColor); // étape 71
        }

        private void OnLootTaken(LootDrop drop, Unit unit) => Show(LootRules.FormatTaken(drop.Loot), unit, skillColor); // étape 167

        private void OnEnemyCaptured(Unit captor, Unit prisoner)
        {
            Show("CAPTURÉ", prisoner, skillColor); // étape 80
        }

        /// <summary>Canon de défense (étape 94).</summary>
        private void OnHackAttempted(Unit hacker, Unit cannon, bool success)
        {
            Show(success ? "PIRATÉ" : "PIRATAGE RATÉ", cannon, success ? skillColor : missColor);
        }

        /// <summary>Sommation (étape 139). S'il accepte, « CAPTURÉ » suit tout de suite : un seul texte suffit.</summary>
        private void OnSurrenderAnswered(Unit speaker, Unit enemy, bool accepts)
        {
            if (!accepts)
            {
                Show("REFUSE DE SE RENDRE", enemy, missColor);
            }
        }

        /// <summary>Effet d'une compétence au-dessus de la cible : « +3 PV », « +1 PA », « SUPPRESSION ».</summary>
        private void OnSkillUsed(Unit user, Unit target, SkillData skill, int effect)
        {
            string text = FormatSkillEffect(skill, effect);
            // Effets de zone (Soins d'urgence, Cri de guerre) : le texte s'affiche au-dessus du soldat qui a utilisé la compétence.
            Unit anchor = target != null ? target : user;
            if (anchor != null && !string.IsNullOrEmpty(text))
            {
                if (target != null && target != user && user != null)
                {
                    CombatLog.Add($"{CombatLog.Name(user)} → {CombatLog.Name(target)} : {skill.DisplayName}, {text}");
                    Show(text, target.transform.position, skillColor);
                    return;
                }
                Show(text, anchor, skillColor);
            }
        }

        /// <summary>Compétence d'un ennemi au-dessus du soldat visé (étape 42).</summary>
        private void OnEnemySkillUsed(Unit user, Unit target, SkillData skill, int effect)
        {
            string text = FormatEnemySkillEffect(skill, effect);
            if (target != null && text.Length > 0)
            {
                Show(text, target, skill.Kind == SkillKind.Nishta ? skillColor : damageColor);
            }
        }

        /// <summary>Texte flottant d'une compétence ennemie (public pour les tests) : « DÉSIGNÉ », « SUPPRESSION », « SONNÉ −2 ».</summary>
        public static string FormatEnemySkillEffect(SkillData skill, int effect)
        {
            if (skill == null)
            {
                return string.Empty;
            }
            switch (skill.Kind)
            {
                case SkillKind.Mark: return "DÉSIGNÉ";
                case SkillKind.Suppression: return "SUPPRESSION";
                case SkillKind.Shockwave: return "SONNÉ " + FormatDamageText(effect, skill.Power);
                case SkillKind.Nishta: return effect > 0 ? string.Empty : "IL RÉSISTE"; // réussi : OnNishtaSwitched
                default: return string.Empty;
            }
        }

        /// <summary>Symbiote : « +1 PV » au-dessus du Jaffa au début du tour.</summary>
        private void OnPassiveTriggered(Unit unit, PassiveData passive, int effect)
        {
            if (unit != null && effect > 0)
            {
                Show("+" + effect + " PV", unit, skillColor);
            }
        }

        /// <summary>Texte flottant d'une compétence (public pour les tests) ; vide si rien à afficher.</summary>
        public static string FormatSkillEffect(SkillData skill, int effect)
        {
            if (skill == null)
            {
                return string.Empty;
            }
            switch (skill.Kind)
            {
                case SkillKind.Heal:
                case SkillKind.AncientHealing: return "+" + effect + " PV";
                case SkillKind.AncientShield: return "BOUCLIER " + effect;
                case SkillKind.AncientWave: return effect > 0 ? "ONDE −" + effect : "BOUCLIER";
                case SkillKind.Coordination: return "+" + effect + " PA";
                case SkillKind.Suppression: return "SUPPRESSION";
                case SkillKind.Meditation: return "+" + effect + " PV";
                case SkillKind.SecondWind: return "+" + effect + " PA";
                case SkillKind.Shield: return "+" + effect + " DÉFENSE";
                case SkillKind.Mark: return "ANALYSÉ";
                case SkillKind.FieldTriage:
                case SkillKind.Rally:
                    return string.IsNullOrEmpty(skill.DisplayName) ? string.Empty : skill.DisplayName.ToUpperInvariant();
                default: return string.Empty;
            }
        }

        /// <summary>« Pour Boussole ! » : son binôme vient de tomber (étape 64).</summary>
        private void OnPartnerFell(Unit unit, string text)
        {
            Show(text, unit, skillColor);
        }

        /// <summary>Villageois sauvé ou perdu (étape 105).</summary>
        private void OnVillagerLeft(bool saved, Vector3 position)
        {
            CombatLog.Add(saved ? "Un villageois est sauvé" : "Un villageois est perdu");
            Show(saved ? "SAUVÉ" : "PERDU", position, saved ? skillColor : damageColor);
        }

        /// <summary>Un habitant vient d'aider l'équipe (étape 149) : « IL SOIGNE : +3 PV ».</summary>
        private void OnInhabitantHelped(Unit speaker, string text)
        {
            CombatLog.AddEffect(speaker, text.Replace("\n", ", ")); // deux aides pour un Archéologue
            Show(text, speaker.transform.position, skillColor);
        }

        private void OnInhabitantKilled(Vector3 position)
        {
            CombatLog.Add("Un habitant est tué par l'explosion");
            Show("HABITANT TUÉ", position, damageColor);
        }

        /// <summary>Un Jaffa ou une balise repère un Goa'uld parmi les villageois (étape 112).</summary>
        private void OnInfiltratorSensed(Vector3 position) => Show("SYMBIOTE", position, damageColor);

        /// <summary>Fait d'armes (étape 114) : « EMBUSCADE, PRISE DE FLANC +2 ».</summary>
        private void OnFeatEarned(Unit soldier, TacticalFeat feats)
        {
            Show($"{FeatRules.FormatList(feats).ToUpperInvariant()} +{FeatRules.Count(feats)}", soldier, FeatColor);
        }

        /// <summary>Voile d'un Ashrak (étape 118) : allumé, ou éteint.</summary>
        private void OnVeilSwitched(UnitVeil veil, bool on) => Show(on ? "VOILÉ" : "VOILE ÉTEINT", veil.GetComponent<Unit>(), on ? absorbedColor : missColor);

        /// <summary>Trousse de secours (étape 120).</summary>
        private void OnTreated(Unit user, Unit patient, int healed) => Show("+" + healed + " PV", patient, skillColor);

        /// <summary>Nish'ta (étape 119) : le soldat change de camp, ou revient à lui.</summary>
        private void OnNishtaSwitched(UnitNishta state, bool on)
        {
            Show(on ? "SOUS CONTRÔLE" : "LIBÉRÉ", state.GetComponent<Unit>(), on ? NishtaView.LabelColor : skillColor);
        }

        private static readonly Color FeatColor = new Color(1f, 0.8f, 0.35f);

        private void OnRegenerated(Unit enemy, int healed)
        {
            if (UnitVisibility.IsVisibleToPlayer(enemy))
            {
                Show("+" + healed + " PV", enemy, damageColor);
            }
        }

        /// <summary>« SECOUÉ » : il vient de voir tomber un camarade (étape 66).</summary>
        private void OnShaken(Unit unit)
        {
            if (UnitVisibility.IsVisibleToPlayer(unit)) // brouillard de guerre
            {
                Show(UnitMorale.Label.ToUpperInvariant(), unit, shakenColor);
            }
        }

        /// <summary>Texte au-dessus d'un personnage, écrit aussi dans le journal du combat (étape 128).</summary>
        private void Show(string text, Unit unit, Color color)
        {
            CombatLog.AddEffect(unit, text);
            Show(text, unit.transform.position, color);
        }

        private void Show(string text, Vector3 worldPosition, Color color)
        {
            if (template == null)
            {
                return;
            }

            Text label = pool.Count > 0 ? pool.Pop() : Instantiate(template, template.transform.parent);
            label.horizontalOverflow = HorizontalWrapMode.Overflow; // « CRITIQUE −6 » est plus large que le modèle
            label.text = text;
            var entry = new Entry
            {
                Label = label,
                WorldPosition = worldPosition,
                Age = 0f,
                Color = color
            };
            label.color = entry.Color;
            label.gameObject.SetActive(true);
            active.Add(entry);
        }

        private void LateUpdate()
        {
            if (active.Count == 0)
            {
                return;
            }
            if (mainCamera == null)
            {
                mainCamera = Camera.main;
                if (mainCamera == null)
                {
                    return;
                }
            }

            for (int i = active.Count - 1; i >= 0; i--)
            {
                Entry entry = active[i];
                entry.Age += Time.deltaTime;
                if (entry.Age >= duration)
                {
                    entry.Label.gameObject.SetActive(false);
                    pool.Push(entry.Label);
                    active.RemoveAt(i);
                    continue;
                }

                // Position à l'écran du point qui monte au-dessus de la cible.
                Vector3 world = entry.WorldPosition + Vector3.up * (startHeight + riseSpeed * entry.Age);
                Vector3 screen = mainCamera.WorldToScreenPoint(world);
                bool inFront = screen.z > 0f;
                entry.Label.enabled = inFront;
                if (inFront)
                {
                    entry.Label.rectTransform.position = new Vector3(screen.x, screen.y, 0f);
                }

                float progress = entry.Age / duration;
                Color color = entry.Color;
                color.a = 1f - progress * progress; // reste net, puis s'efface vers la fin
                entry.Label.color = color;
            }
        }
    }
}
