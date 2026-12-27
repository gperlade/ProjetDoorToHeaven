using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using DoorToHeaven.Combat;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Skills;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Gène des Anciens en mode Play (étape 91) : les trois pouvoirs en mission, l'éveil depuis la fiche du soldat.</summary>
    public sealed class AncientPlayModeTests : MissionPlayModeTestBase
    {
        /// <summary>Mission de campagne où « Essai Un » a éveillé ce pouvoir, placé au début d'une ligne dégagée.</summary>
        private IEnumerator StartWithPower(string power, int missions, List<GridPosition> lane)
        {
            CampaignState state = BeginCampaign(MissionType.Recovery, 4244);
            state.soldiers[0].gene = AncientGeneStatus.Carrier;
            state.soldiers[0].ancientPower = power;
            state.soldiers[0].ancientMissions = missions;
            yield return StartMission(MissionType.Recovery, 4244, 2, plan => plan.timeOfDay = TimeOfDay.Day);
            lane.AddRange(FindOpenLane(9));
            Unit carrier = Carrier;
            Assert.IsTrue(carrier.PlaceAt(lane[0]));
            carrier.GetComponent<UnitActionPoints>().Refill();
            selection.Select(carrier);
            yield return null;
        }

        private Unit Carrier => SquadUnits().Find(unit => unit.DisplayName.Contains("Essai Un"));

        [UnityTest]
        public IEnumerator ForceWave_NeverMisses_StunsAndRaisesTheAlarm()
        {
            var lane = new List<GridPosition>();
            yield return StartWithPower("Skill_AncientWave", 3, lane);
            RemoveEnemies(1);
            Unit enemy = LastEnemy();
            SetType(enemy, "jaffa");
            Assert.IsTrue(enemy.PlaceAt(lane[6]));
            enemy.GetComponent<Health>().SetMaxHealth(20);
            Object.FindAnyObjectByType<SquadVision>().Refresh(); // posé sans marcher
            yield return null;
            var skills = Object.FindAnyObjectByType<SkillController>();
            Unit carrier = Carrier;
            UnitSkills own = carrier.GetComponent<UnitSkills>();
            Assert.AreEqual(3, own.GetPower(UnitSkills.AncientSlot), "niveau 2 après trois missions");
            Assert.AreEqual(3, own.GetCooldown(UnitSkills.AncientSlot));
            var button = GameObject.Find("AncientSkillButton");
            Assert.IsNotNull(button, "le bouton n'existe que pour un pouvoir éveillé");
            StringAssert.Contains("ONDE DE FORCE", button.GetComponentInChildren<Text>().text);
            StringAssert.Contains("(F)", button.GetComponentInChildren<Text>().text);
            int ammo = carrier.GetComponent<UnitAmmo>().Current;

            // Même avec une spécialisation en plus, la barre reste entre le panneau du soldat et FIN DE TOUR.
            own.SetSpecialSkill(own.AncientSkill);
            yield return null;
            yield return null;
            yield return null;
            var bar = (RectTransform)button.transform.parent;
            var corners = new Vector3[4];
            ((RectTransform)GameObject.Find("AncientSkillButton").transform).GetWorldCorners(corners);
            float end = corners[2].x;
            ((RectTransform)GameObject.Find("EndTurnButton").transform).GetWorldCorners(corners);
            Assert.LessOrEqual(end, corners[0].x, "FIN DE TOUR n'est pas recouvert");
            Assert.Less(bar.localScale.x, 1f);
            own.SetSpecialSkill(null);
            yield return null;

            Assert.IsTrue(skills.TryStartSkill(UnitSkills.AncientSlot));
            var targeting = Object.FindAnyObjectByType<TargetingController>();
            Assert.AreEqual(10f, targeting.WeaponRange, "portée du pouvoir, pas celle de l'arme");
            Assert.IsTrue(targeting.SelectTarget(enemy));
            targeting.ConfirmForTests();
            Assert.AreEqual(17, enemy.GetComponent<Health>().Current);
            Assert.IsTrue(UnitStun.IsStunned(enemy));
            Assert.AreEqual(ammo, carrier.GetComponent<UnitAmmo>().Current, "aucune munition");
            Assert.AreEqual(1, carrier.GetComponent<UnitActionPoints>().Current);
            Assert.IsTrue(Object.FindAnyObjectByType<EnemyAwareness>().IsAlerted, "une attaque alerte le groupe");
            yield return WaitUntil(() => turns.CanEndTurn, "réaction à l'alerte sans fin");
            Assert.IsFalse(skills.CanUseSkillAt(UnitSkills.AncientSlot), "au repos");

            // Un bouclier l'arrête : ni étourdi, ni blessé.
            Unit other = Carrier;
            own.SetAncientSkill(own.AncientSkill);
            other.GetComponent<UnitActionPoints>().Refill();
            UnitEnergyShield.GetOrAdd(enemy).Charge(5);
            yield return EndTurn();
            own.SetAncientSkill(own.AncientSkill);
            Assert.IsTrue(enemy.PlaceAt(lane[6]));
            Assert.IsTrue(carrier.PlaceAt(lane[0]));
            carrier.GetComponent<UnitActionPoints>().Refill();
            Object.FindAnyObjectByType<SquadVision>().Refresh();
            selection.Select(carrier);
            yield return null;
            int health = enemy.GetComponent<Health>().Current;
            Assert.IsTrue(skills.TryStartSkill(UnitSkills.AncientSlot));
            Assert.IsTrue(targeting.SelectTarget(enemy));
            targeting.ConfirmForTests();
            Assert.AreEqual(health, enemy.GetComponent<Health>().Current);
            Assert.AreEqual(2, enemy.GetComponent<UnitEnergyShield>().Current);
            Assert.IsFalse(UnitStun.IsStunned(enemy));
            CampaignSession.End();
        }

        [UnityTest]
        public IEnumerator AncientShield_ProtectsAnAlly_AndSurvivesASave()
        {
            var lane = new List<GridPosition>();
            yield return StartWithPower("Skill_AncientShield", 0, lane);
            Unit ally = SquadUnits().Find(unit => unit != Carrier);
            Assert.IsTrue(ally.PlaceAt(lane[4]));
            yield return null;
            var skills = Object.FindAnyObjectByType<SkillController>();
            int markers = CountShieldMarkers();
            Assert.IsTrue(skills.TryStartSkill(UnitSkills.AncientSlot));
            CollectionAssert.AreEquivalent(new[] { Carrier, ally }, skills.Candidates);
            Assert.IsFalse(skills.ApplyToAlly(LastEnemy()));
            Assert.IsTrue(skills.ApplyToAlly(ally));
            Assert.AreEqual(4, ally.GetComponent<UnitEnergyShield>().Current);
            Assert.AreEqual(markers + 1, CountShieldMarkers(), "losange doré au-dessus du soldat");
            Assert.AreEqual(1, Carrier.GetComponent<UnitSkills>().GetUsesLeft(UnitSkills.AncientSlot));

            int health = ally.GetComponent<Health>().Current;
            DamageRules.ApplyDamage(ally, 3, false, false);
            Assert.AreEqual(health, ally.GetComponent<Health>().Current);
            UnitSnapshot saved = UnitSnapshots.Capture(ally);
            Assert.AreEqual(4, saved.shieldMax);
            Object.DestroyImmediate(ally.GetComponent<UnitEnergyShield>()); // la mission rechargée crée des soldats sans bouclier
            ally.LeaveStartingCell();
            Assert.IsTrue(UnitSnapshots.RestoreBody(ally, saved, _ => null));
            Assert.AreEqual(1, ally.GetComponent<UnitEnergyShield>().Current);
            DamageRules.ApplyDamage(ally, 2, false, true);
            Assert.AreEqual(health - 1, ally.GetComponent<Health>().Current, "le reste passe");
            CampaignSession.End();
        }

        private static int CountShieldMarkers()
        {
            int count = 0;
            foreach (Transform child in Object.FindAnyObjectByType<ShieldMarkersView>().transform)
            {
                count += child.gameObject.activeSelf ? 1 : 0;
            }
            return count;
        }

        [UnityTest]
        public IEnumerator AncientHealing_RaisesASoldierFromAfar()
        {
            var lane = new List<GridPosition>();
            yield return StartWithPower("Skill_AncientHealing", 0, lane);
            Unit ally = SquadUnits().Find(unit => unit != Carrier);
            Assert.IsTrue(ally.PlaceAt(lane[5]));
            var skills = Object.FindAnyObjectByType<SkillController>();
            Assert.IsFalse(skills.CanUseSkillAt(UnitSkills.AncientSlot), "personne n'est blessé");
            ally.GetComponent<Health>().TakeDamage(50, LastEnemy());
            Assert.IsTrue(ally.IsDowned);
            yield return null;
            Assert.IsTrue(skills.TryStartSkill(UnitSkills.AncientSlot));
            CollectionAssert.AreEqual(new[] { ally }, skills.Candidates);
            Assert.IsTrue(skills.ApplyToAlly(ally));
            Assert.IsFalse(ally.IsDowned);
            Assert.AreEqual(3, ally.GetComponent<Health>().Current);
            CampaignSession.End();
        }

        [UnityTest]
        public IEnumerator Sheet_ShowsThePowers_AndAwakensOne()
        {
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            SoldierRecord soldier = state.soldiers[0];
            Object.FindAnyObjectByType<PersonnelHud>().Open(); // la fiche est dans cette fenêtre
            var sheet = Object.FindAnyObjectByType<SoldierSheetHud>();
            sheet.Open(soldier.id);
            Assert.IsFalse(sheet.AncientToggle.gameObject.activeSelf, "pas porteur : rien ne change");
            sheet.Close();

            soldier.gene = AncientGeneStatus.Carrier;
            state.budget = 100000;
            sheet.Open(soldier.id);
            Assert.IsTrue(sheet.AncientToggle.gameObject.activeSelf);
            Assert.IsNull(GameObject.Find("Power_Skill_AncientWave"));
            sheet.AncientToggle.onClick.Invoke();
            yield return null;
            GameObject.Find("Power_Skill_AncientHealing").GetComponent<Button>().onClick.Invoke();
            StringAssert.Contains("30 000 $", sheet.AwakenButton.GetComponentInChildren<Text>().text);
            sheet.AwakenButton.onClick.Invoke();
            Assert.AreEqual("Skill_AncientHealing", soldier.ancientPower);
            Assert.AreEqual(SoldierStatus.Wounded, soldier.status);
            Assert.AreEqual(70000, state.budget);
            Assert.IsFalse(sheet.AwakenButton.gameObject.activeSelf);
            yield return null;
            sheet.AncientToggle.onClick.Invoke();
            yield return null;
            Assert.IsNull(GameObject.Find("Power_Skill_AncientWave"), "retour à l'arbre de la classe");
            CampaignSession.End();
        }

        /// <summary>Étape 174 : RÉENTRAÎNER restait affiché par-dessus ÉVEILLER.</summary>
        [UnityTest]
        public IEnumerator ASoldierWhoCanRetrain_CanStillAwakenAPower()
        {
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            CampaignSettings settings = Resources.FindObjectsOfTypeAll<CampaignSettings>()[0];
            state.budget = 100000;
            SoldierRecord soldier = state.soldiers[0];
            soldier.gene = AncientGeneStatus.Carrier;
            soldier.rank = 2;
            while (CampaignProgression.TryChooseSkill(soldier, true, settings.ProgressionRules))
            {
            }
            state.facility.rooms.RemoveAll(room => room.type == RoomType.Laboratory); // de quoi alimenter le centre d'entraînement
            state.facility.rooms.Add(new BaseRoomRecord(RoomType.TrainingCenter, 2, 3, 1));
            Object.FindAnyObjectByType<PersonnelHud>().Open();
            var sheet = Object.FindAnyObjectByType<SoldierSheetHud>();
            sheet.Open(soldier.id);
            Assert.IsTrue(sheet.RetrainButton.isActiveAndEnabled, "l'arbre de la classe propose de réentraîner");
            sheet.RetrainButton.onClick.Invoke(); // la confirmation est demandée, puis le joueur change d'avis
            sheet.AncientToggle.onClick.Invoke();
            yield return null;
            GameObject.Find("Power_Skill_AncientHealing").GetComponent<Button>().onClick.Invoke();
            yield return null;
            Assert.IsTrue(sheet.AwakenButton.isActiveAndEnabled && sheet.AwakenButton.interactable);
            Assert.IsFalse(sheet.RetrainButton.gameObject.activeSelf, "rien par-dessus ÉVEILLER");
            Assert.AreSame(sheet.AwakenButton, FindClicked(sheet.AwakenButton), "le clic de la souris arrive au bon bouton");
            var defects = new List<string>();
            TextFitChecker.Collect("FICHE ANCIENS", defects);
            Assert.IsEmpty(defects);

            sheet.AncientToggle.onClick.Invoke();
            yield return null;
            Assert.IsTrue(sheet.RetrainButton.isActiveAndEnabled, "de retour dans l'arbre");
            StringAssert.DoesNotContain("CONFIRMER", sheet.RetrainButton.GetComponentInChildren<Text>().text);
            sheet.AncientToggle.onClick.Invoke();
            yield return null;
            GameObject.Find("Power_Skill_AncientHealing").GetComponent<Button>().onClick.Invoke();
            sheet.AwakenButton.onClick.Invoke();
            Assert.AreEqual("Skill_AncientHealing", soldier.ancientPower);
            CampaignSession.End();
        }

        /// <summary>Le bouton que la souris toucherait au centre de celui-ci.</summary>
        private static Button FindClicked(Button button)
        {
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            var pointer = new PointerEventData(EventSystem.current) { position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)) };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            return hits.Count > 0 ? hits[0].gameObject.GetComponentInParent<Button>() : null;
        }
    }
}
