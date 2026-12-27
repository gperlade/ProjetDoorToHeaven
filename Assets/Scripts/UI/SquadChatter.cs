using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Objectives;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Répliques des soldats (étape 135) : écoute le combat, choisit qui parle et la phrase (SquadLines), et l'affiche à côté de sa vignette.
    /// Ne dit que ce que le joueur voit déjà, et ne touche à aucune règle : ses tirages au sort ne sont pas ceux du combat.
    /// Créé par SquadListHud ; réglage « Répliques des soldats » dans les options, onglet JEU.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SquadChatter : MonoBehaviour
    {
        private const float ArrivalDelay = 2.5f;
        /// <summary>Distance, en cases, d'où l'on reconnaît le lieu de la mission.</summary>
        private const int SiteDistance = 9;
        private const float SiteCheckDelay = 0.5f;
        private const int SureShot = 75;
        private const int LuckyShot = 35;
        private const int KillChance = 60;
        private const int HurtChance = 70;
        private const float BadlyHurtPart = 0.34f;
        private const string EnvironmentPrefix = "Environment_";

        private const float BubbleGap = 14f;
        private const float MaxTextWidth = 330f;
        private const float LineHeight = 25f;
        private static readonly Vector2 BubbleMargin = new Vector2(14f, 8f);
        private static readonly Color BubbleColor = new Color(0.05f, 0.07f, 0.10f, 0.88f);
        private static readonly Color SpeakerColor = new Color(0.45f, 0.95f, 1f);

        private readonly SquadSpeechQueue queue = new SquadSpeechQueue();
        private readonly List<Unit> soldiers = new List<Unit>();
        private readonly HashSet<Unit> fallen = new HashSet<Unit>();
        private readonly HashSet<Unit> captives = new HashSet<Unit>();
        private readonly HashSet<string> metEnemies = new HashSet<string>();
        private readonly Dictionary<string[], int> lastLines = new Dictionary<string[], int>();
        private System.Random random = new System.Random();

        private SquadListHud list;
        private TurnManager turns;
        private MissionController mission;
        private MissionMapBuilder map;
        private MissionObjective objective;
        private SquadVision vision;
        private SquadConcealment concealment;
        private ShotController shots;
        private TargetingController targeting;
        private ReinforcementController reinforcements;
        private GliderController glider;
        private ActionCameraHud actionCamera;
        private Unit aimingSoldier;
        private int aimedChance;
        private bool wasLeaving;
        private float arrivalTime = -1f;
        private bool siteSeen;
        private float nextSiteCheck;

        private RectTransform bubble;
        private Text bubbleText;

        /// <summary>Dernière réplique demandée : sa clé et son texte (tests).</summary>
        internal string LastKey { get; private set; }
        internal string LastText { get; private set; }
        internal SquadSpeechQueue Queue => queue;
        internal RectTransform Bubble => bubble;

        public static SquadChatter Create(SquadListHud owner, IReadOnlyList<Unit> squad)
        {
            var chatter = owner.gameObject.AddComponent<SquadChatter>();
            chatter.list = owner;
            chatter.soldiers.AddRange(squad);
            return chatter;
        }

        private void Start()
        {
            turns = FindAnyObjectByType<TurnManager>();
            mission = FindAnyObjectByType<MissionController>();
            map = FindAnyObjectByType<MissionMapBuilder>();
            vision = FindAnyObjectByType<SquadVision>();
            shots = FindAnyObjectByType<ShotController>();
            targeting = FindAnyObjectByType<TargetingController>();
            reinforcements = FindAnyObjectByType<ReinforcementController>();
            glider = FindAnyObjectByType<GliderController>();
            actionCamera = FindAnyObjectByType<ActionCameraHud>();
            concealment = SquadConcealment.Active;
            objective = map != null ? map.Objective : null;
            wasLeaving = objective == null || objective.ShouldLeave;

            if (vision != null) { vision.VisionChanged += LookForEnemies; }
            if (shots != null) { shots.ShotResolved += OnShotResolved; }
            if (targeting != null) { targeting.ShotConfirmed += OnShotConfirmed; }
            if (reinforcements != null) { reinforcements.Announced += OnReinforcementsAnnounced; }
            if (glider != null) { glider.Announced += OnGliderAnnounced; }
            if (concealment != null) { concealment.Broken += OnConcealmentBroken; }
            if (objective != null) { objective.Changed += OnObjectiveChanged; }
            UnitMorale.Shaken += OnShaken;
            UnitNishta.Switched += OnNishtaSwitched;
            UnitPreparedShot.Changed += OnPreparedShotChanged;
            SurrenderInteraction.Answered += OnSurrenderAnswered;
            GateVortex.Swept += OnVortexSwept;
            InhabitantController.Found += OnInhabitantFound;
            foreach (Unit soldier in soldiers)
            {
                Watch(soldier, true);
                if (soldier.IsDowned) { fallen.Add(soldier); }
                if (soldier.IsCaptive) { captives.Add(soldier); }
            }
        }

        private void OnDestroy()
        {
            if (vision != null) { vision.VisionChanged -= LookForEnemies; }
            if (shots != null) { shots.ShotResolved -= OnShotResolved; }
            if (targeting != null) { targeting.ShotConfirmed -= OnShotConfirmed; }
            if (reinforcements != null) { reinforcements.Announced -= OnReinforcementsAnnounced; }
            if (glider != null) { glider.Announced -= OnGliderAnnounced; }
            if (concealment != null) { concealment.Broken -= OnConcealmentBroken; }
            if (objective != null) { objective.Changed -= OnObjectiveChanged; }
            UnitMorale.Shaken -= OnShaken;
            UnitNishta.Switched -= OnNishtaSwitched;
            UnitPreparedShot.Changed -= OnPreparedShotChanged;
            SurrenderInteraction.Answered -= OnSurrenderAnswered;
            GateVortex.Swept -= OnVortexSwept;
            InhabitantController.Found -= OnInhabitantFound;
            foreach (Unit soldier in soldiers)
            {
                if (soldier != null)
                {
                    Watch(soldier, false);
                }
            }
        }

        private void Watch(Unit soldier, bool on)
        {
            if (on)
            {
                soldier.Eliminated += OnEliminated;
                soldier.CaptivityChanged += OnCaptivityChanged;
            }
            else
            {
                soldier.Eliminated -= OnEliminated;
                soldier.CaptivityChanged -= OnCaptivityChanged;
            }
            if (soldier.TryGetComponent(out Health health))
            {
                if (on) { health.Damaged += OnDamaged; } else { health.Damaged -= OnDamaged; }
            }
            if (soldier.TryGetComponent(out UnitDowned downed))
            {
                if (on) { downed.Changed += OnDownedChanged; } else { downed.Changed -= OnDownedChanged; }
            }
            if (soldier.TryGetComponent(out UnitAmmo ammo))
            {
                if (on) { ammo.Changed += OnAmmoChanged; } else { ammo.Changed -= OnAmmoChanged; }
            }
        }

        /// <summary>Tirages au sort connus d'avance (tests).</summary>
        internal void SetSeed(int seed) => random = new System.Random(seed);

        // ───────────── Ce qui se passe ─────────────

        private void Arrive()
        {
            string place = map != null && map.Environment != null ? map.Environment.name.Replace(EnvironmentPrefix, string.Empty) : string.Empty;
            Say("arrival." + place, Pick(soldiers), null, SpeechPriority.Ambience);
        }

        /// <summary>Étape 143 : le premier soldat qui approche du lieu de la mission en parle, une fois. Il ne le découvre pas avant d'en être assez près.</summary>
        private void LookForSite()
        {
            if (siteSeen || arrivalTime != 0f || Time.unscaledTime < nextSiteCheck)
            {
                return;
            }
            nextSiteCheck = Time.unscaledTime + SiteCheckDelay;
            Unit scout = FindSoldierNearSite();
            siteSeen = scout != null && Say("site." + (map.Plan != null && map.Plan.trust ? "Trust" : map.Layout.Site.ToString()), scout, null, SpeechPriority.Ambience); // un autre parlait : plus tard
        }

        private Unit FindSoldierNearSite()
        {
            if (map != null && map.Layout != null && map.Layout.Site != SiteKind.None)
            {
                foreach (Unit soldier in soldiers)
                {
                    if (soldier != null && CanSpeak(soldier) && GetDistance(soldier.GridPosition, map.Layout.SiteArea) <= SiteDistance)
                    {
                        return soldier;
                    }
                }
            }
            return null;
        }

        /// <summary>Cases entre un soldat et le bord du site (0 : il est dedans).</summary>
        internal static int GetDistance(GridPosition cell, RectInt area)
        {
            int dx = Mathf.Max(area.xMin - cell.X, cell.X - (area.xMax - 1), 0), dz = Mathf.Max(area.yMin - cell.Z, cell.Z - (area.yMax - 1), 0);
            return Mathf.Max(dx, dz);
        }

        /// <summary>Un type d'ennemi jamais vu dans cette mission : le soldat le plus proche le signale. Le plus rare passe d'abord.</summary>
        private void LookForEnemies()
        {
            string key = null;
            Unit seen = null;
            foreach (UnitVisibility visibility in vision.Enemies)
            {
                if (visibility == null || !visibility.IsVisible || !TargetFinder.IsInPlay(visibility.Unit))
                {
                    continue;
                }
                string own = visibility.TryGetComponent(out UnitEnemyType type) && type.Data != null ? "contact." + type.Data.Key : null;
                bool isSpecial = SquadLines.Has(own);
                if (metEnemies.Add(isSpecial ? own : "contact") && (key == null || isSpecial))
                {
                    key = isSpecial ? own : concealment != null && concealment.IsConcealed ? "contact.hidden" : "contact";
                    seen = visibility.Unit;
                }
            }
            if (key != null)
            {
                Say(key, FindNearest(seen, null), null, SpeechPriority.Info);
            }
        }

        private void OnShotConfirmed(ShotPrediction prediction)
        {
            aimingSoldier = prediction.Shooter;
            aimedChance = prediction.HitChance;
        }

        private void OnShotResolved(Unit shooter, Unit target, ShotResult result)
        {
            bool wasAimed = shooter == aimingSoldier;
            aimingSoldier = null;
            if (shooter == null || target == null || shooter.Team != UnitTeam.Player || target.Team != UnitTeam.Enemy)
            {
                return;
            }
            if (wasAimed && !result.IsHit && aimedChance >= SureShot)
            {
                Say("miss", shooter, null, SpeechPriority.Ambience);
            }
            else if (wasAimed && result.IsHit && aimedChance <= LuckyShot)
            {
                Say("lucky", shooter, null, SpeechPriority.Ambience);
            }
            else if (target.IsEliminated && Roll(KillChance))
            {
                Say(UnitEnemyType.GetData(target)?.IsHuman == true ? "kill.human" : "kill", shooter, null, SpeechPriority.Ambience);
            }
        }

        private void OnAmmoChanged(UnitAmmo ammo)
        {
            if (ammo.IsEmpty && ammo.IsReloadable)
            {
                Say("empty", ammo.GetComponent<Unit>(), null, SpeechPriority.Ambience);
            }
        }

        private void OnDamaged(Health health, int amount)
        {
            if (health.IsDead || amount <= 0)
            {
                return; // il tombe : OnDownedChanged ou OnEliminated
            }
            bool isBad = health.Current <= Mathf.Max(1, Mathf.FloorToInt(health.Max * BadlyHurtPart));
            if (isBad || Roll(HurtChance))
            {
                Say(isBad ? "hurt.badly" : "hurt", health.GetComponent<Unit>(), null, SpeechPriority.Info);
            }
        }

        private void OnDownedChanged(UnitDowned downed)
        {
            var unit = downed.GetComponent<Unit>();
            if (unit.IsEliminated)
            {
                return;
            }
            if (!unit.IsDowned)
            {
                if (fallen.Remove(unit))
                {
                    Say("rescued", unit, null, SpeechPriority.Info);
                }
            }
            else if (fallen.Add(unit))
            {
                Say("down", FindNearest(unit, unit), unit, SpeechPriority.Urgent);
            }
        }

        private void OnEliminated(Unit unit)
        {
            Say(unit.IsVehicle ? "dead.vehicle" : "dead", FindNearest(unit, unit), unit, SpeechPriority.Urgent);
        }

        private void OnCaptivityChanged(Unit unit)
        {
            if (unit.IsCaptive)
            {
                captives.Add(unit);
            }
            else if (!unit.IsControlled && captives.Remove(unit))
            {
                Say("freed", unit, null, SpeechPriority.Info);
            }
        }

        private void OnShaken(Unit unit) => Say("shaken", unit, null, SpeechPriority.Info);

        private void OnNishtaSwitched(UnitNishta nishta, bool isTaken)
        {
            if (isTaken)
            {
                var unit = nishta.GetComponent<Unit>();
                Say("nishta", FindNearest(unit, unit), unit, SpeechPriority.Urgent);
            }
        }

        private void OnPreparedShotChanged(UnitPreparedShot shot)
        {
            if (shot.IsActive)
            {
                Say("aimed", shot.Target, null, SpeechPriority.Urgent);
            }
        }

        private void OnSurrenderAnswered(Unit speaker, Unit enemy, bool accepts) => Say(accepts ? "surrender" : "refused", speaker, null, SpeechPriority.Info);

        /// <summary>Étape 149 : le premier qui voit un habitant caché prévient les autres.</summary>
        private void OnInhabitantFound(Villager person)
        {
            Unit witness = null;
            foreach (Unit soldier in soldiers)
            {
                if (soldier != null && CanSpeak(soldier) && (witness == null || (soldier.transform.position - person.transform.position).sqrMagnitude
                    < (witness.transform.position - person.transform.position).sqrMagnitude))
                {
                    witness = soldier;
                }
            }
            Say(InhabitantController.Active != null && InhabitantController.Active.AreMiners ? "miner" : "inhabitant", witness, null, SpeechPriority.Info);
        }

        /// <summary>Seulement si c'est l'un des nôtres qui a ouvert la porte (étape 142).</summary>
        private void OnVortexSwept(IReadOnlyList<Unit> victims)
        {
            Unit dialer = victims[0].TryGetComponent(out Health health) ? health.LastAttacker : null;
            if (dialer != null && dialer.Team == UnitTeam.Player)
            {
                Say("vortex", dialer, null, SpeechPriority.Info);
            }
        }

        private void OnConcealmentBroken(bool isAmbush) => Say(isAmbush ? "ambush" : "spotted", Pick(soldiers), null, SpeechPriority.Info);

        private void OnReinforcementsAnnounced(bool isWarning)
        {
            if (isWarning && !reinforcements.UsesSpawner)
            {
                Say(reinforcements.UsesGate ? "gate" : "rings", Pick(soldiers), null, SpeechPriority.Info);
            }
        }

        private void OnGliderAnnounced(bool isWarning)
        {
            if (isWarning)
            {
                Say("glider", Pick(soldiers), null, SpeechPriority.Info);
            }
        }

        private void OnObjectiveChanged()
        {
            bool isLeaving = objective.ShouldLeave;
            if (isLeaving && !wasLeaving)
            {
                Say(objective is EscortObjective escort && escort.IsSafe ? "leave.rings" : "leave", Pick(soldiers), null, SpeechPriority.Info);
            }
            wasLeaving = isLeaving;
        }

        // ───────────── Qui parle, et quoi ─────────────

        internal static SquadVoice GetVoice(Unit soldier)
        {
            bool isJaffa = soldier.TryGetComponent(out UnitRank rank) && rank.IsJaffa
                || soldier.TryGetComponent(out UnitClass unitClass) && unitClass.Data != null && unitClass.Data.Origin == SoldierOrigin.Jaffa;
            return isJaffa ? SquadVoice.Jaffa : UnitClass.CanHack(soldier) || UnitClass.CanDecipher(soldier) ? SquadVoice.Scholar : SquadVoice.Military;
        }

        private static bool CanSpeak(Unit soldier)
        {
            return TargetFinder.IsInPlay(soldier) && !soldier.IsVehicle && !soldier.IsDowned && !UnitStun.IsStunned(soldier);
        }

        private bool Roll(int percent) => random.Next(100) < percent;

        private Unit Pick(List<Unit> candidates)
        {
            int count = 0;
            Unit chosen = null;
            foreach (Unit soldier in candidates)
            {
                if (CanSpeak(soldier) && random.Next(++count) == 0)
                {
                    chosen = soldier;
                }
            }
            return chosen;
        }

        private Unit FindNearest(Unit about, Unit excluded)
        {
            Unit best = null;
            float bestDistance = float.MaxValue;
            foreach (Unit soldier in soldiers)
            {
                if (soldier == excluded || !CanSpeak(soldier))
                {
                    continue;
                }
                float distance = (soldier.transform.position - about.transform.position).sqrMagnitude;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = soldier;
                }
            }
            return best;
        }

        /// <summary>Vrai si la phrase sera dite (faux : personne pour la dire, ou un autre parle déjà).</summary>
        private bool Say(string key, Unit speaker, Unit about, SpeechPriority priority)
        {
            if (speaker == null || !CanSpeak(speaker) || !GameOptionsStore.Current.squadLines || turns == null || turns.IsRestoring || turns.IsDeployment
                || (mission != null && mission.Outcome != MissionOutcome.InProgress))
            {
                return false;
            }
            string[] lines = SquadLines.Get(key, GetVoice(speaker));
            if (lines == null)
            {
                return false;
            }
            // Jamais deux fois de suite la même phrase.
            int index = random.Next(lines.Length);
            if (lines.Length > 1 && lastLines.TryGetValue(lines, out int last) && last == index)
            {
                index = (index + 1) % lines.Length;
            }
            string text = about != null ? string.Format(lines[index], SquadTileStatus.FormatName(about.DisplayName)) : lines[index];
            if (queue.Request(speaker, text, priority, Time.unscaledTime))
            {
                lastLines[lines] = index;
                LastKey = key;
                LastText = text;
                return true;
            }
            return false;
        }

        // ───────────── Affichage ─────────────

        private void Update()
        {
            if (turns == null || turns.IsDeployment || turns.IsRestoring)
            {
                return;
            }
            float now = Time.unscaledTime;
            if (arrivalTime < 0f)
            {
                arrivalTime = now + ArrivalDelay;
                LookForEnemies(); // déjà en vue en arrivant
            }
            else if (arrivalTime > 0f && now >= arrivalTime)
            {
                arrivalTime = 0f;
                if (turns.TurnNumber == 1 && turns.IsPlayerTurn)
                {
                    Arrive();
                }
                else
                {
                    siteSeen = FindSoldierNearSite() != null; // partie reprise : cela a déjà été dit
                }
            }
            if (mission != null && mission.Outcome != MissionOutcome.InProgress)
            {
                queue.Clear();
                Show(null);
                return;
            }
            LookForSite();
            if (queue.Tick(now, actionCamera != null && actionCamera.IsPlaying))
            {
                Show(queue.Current);
            }
        }

        private void Show(SquadSpeechQueue.Line line)
        {
            RectTransform tile = line != null ? list.FindTile(line.Speaker) : null;
            if (tile == null)
            {
                if (bubble != null && bubble.gameObject.activeSelf)
                {
                    bubble.gameObject.SetActive(false);
                }
                return;
            }
            if (bubble == null)
            {
                BuildBubble(tile);
            }
            bubbleText.text = line.Text;
            float width = Mathf.Min(MaxTextWidth, Mathf.Ceil(bubbleText.preferredWidth));
            int rows = bubbleText.preferredWidth > MaxTextWidth ? 2 : 1;
            bubble.sizeDelta = new Vector2(width + 2f * BubbleMargin.x + 4f, rows * LineHeight + 2f * BubbleMargin.y);
            bubble.gameObject.SetActive(true);
            var corners = new Vector3[4];
            tile.GetWorldCorners(corners); // 2 : haut droit, 3 : bas droit
            bubble.position = (corners[2] + corners[3]) * 0.5f;
            bubble.anchoredPosition += new Vector2(BubbleGap, 0f);
        }

        private void BuildBubble(RectTransform tile)
        {
            Transform column = tile.parent;
            bubble = RuntimeUi.CreatePanel("SquadSpeech", column.parent, new Vector2(0f, 1f), Vector2.zero, Vector2.zero, BubbleColor);
            bubble.pivot = new Vector2(0f, 0.5f);
            bubble.SetSiblingIndex(column.GetSiblingIndex() + 1); // sous les fenêtres
            bubble.GetComponent<Image>().raycastTarget = false;
            RectTransform edge = RuntimeUi.CreatePanel("Speaker", bubble, Vector2.zero, Vector2.zero, Vector2.zero, SpeakerColor);
            edge.anchorMax = new Vector2(0f, 1f);
            edge.sizeDelta = new Vector2(4f, 0f);
            edge.GetComponent<Image>().raycastTarget = false;
            Font font = tile.GetComponentInChildren<Text>(true).font;
            bubbleText = RuntimeUi.CreateText("SquadSpeechText", bubble, font, 19, FontStyle.Italic, TextAnchor.MiddleLeft,
                new Vector2(BubbleMargin.x + 4f, BubbleMargin.y), new Vector2(-BubbleMargin.x + 4f, -BubbleMargin.y));
        }
    }
}
