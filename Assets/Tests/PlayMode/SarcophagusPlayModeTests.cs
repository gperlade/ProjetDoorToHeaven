using System.Collections;
using DoorToHeaven.Campaign;
using DoorToHeaven.UI;
using DoorToHeaven.Units;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DoorToHeaven.Tests
{
    /// <summary>Sarcophage en mode Play (étape 115) : bouton de la fiche d'un blessé.</summary>
    public sealed class SarcophagusPlayModeTests : MissionPlayModeTestBase
    {
        [UnityTest]
        public IEnumerator TheSheet_HealsAWoundedSoldierAtOnce()
        {
            yield return LoadBase();
            CampaignState state = CampaignSession.Current;
            CampaignSettings settings = Resources.FindObjectsOfTypeAll<CampaignSettings>()[0];
            SoldierRecord soldier = state.soldiers[0];
            soldier.trauma = SoldierTrauma.OldWound;
            CampaignMedical.ApplyWound(soldier, 4, settings.MedicalRules);
            Object.FindAnyObjectByType<PersonnelHud>().Open();
            var sheet = Object.FindAnyObjectByType<SoldierSheetHud>();
            sheet.Open(soldier.id);
            Assert.IsFalse(sheet.SarcophagusButton.gameObject.activeSelf, "pas encore de sarcophage");
            CampaignSarcophagus.Give(state);
            sheet.Open(soldier.id);
            Assert.IsTrue(sheet.SarcophagusButton.gameObject.activeInHierarchy);
            Assert.IsTrue(sheet.SarcophagusButton.interactable);
            StringAssert.Contains("guéri tout de suite", sheet.SarcophagusButton.GetComponentInChildren<Text>().text);
            var heal = (RectTransform)sheet.SarcophagusButton.transform;
            var treat = (RectTransform)sheet.TreatButton.transform;
            Assert.GreaterOrEqual(heal.anchoredPosition.y, treat.anchoredPosition.y + treat.sizeDelta.y, "les deux boutons ne se touchent pas");
            sheet.SarcophagusButton.onClick.Invoke();
            Assert.AreEqual(SoldierStatus.Active, soldier.status);
            Assert.IsFalse(sheet.SarcophagusButton.gameObject.activeSelf);
            Assert.AreEqual(240, state.sarcophagus.rechargeHours);
        }
    }
}
