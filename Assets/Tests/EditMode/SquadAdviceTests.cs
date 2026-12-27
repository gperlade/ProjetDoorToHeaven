using System.Collections.Generic;
using System.Linq;
using DoorToHeaven.Campaign;
using DoorToHeaven.Maps;
using NUnit.Framework;
using UnityEditor;

namespace DoorToHeaven.Tests
{
    /// <summary>Conseils avant le départ (étape 169) : utiles pour cette mission-là, et toujours possibles à suivre.</summary>
    public sealed class SquadAdviceTests
    {
        private static CampaignSettings Settings => AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");

        /// <summary>Une équipe d'un Soldat et d'un Jaffa ; à la base, un Scientifique et un Archéologue libres.</summary>
        private static CampaignState CreateState()
        {
            var state = new CampaignState { startYear = 2027, startMonth = 1, startDay = 1 };
            foreach (string id in new[] { "Class_Soldat", "Class_Jaffa", "Class_Scientifique", "Class_Archeologue" })
            {
                CampaignRules.AddSoldier(state, id.Substring(6), id, "France", string.Empty);
            }
            CampaignArmory.EnsureSquad(state, 4);
            for (int i = 0; i < state.squadSlots.Count; i++)
            {
                state.squadSlots[i] = i < 2 ? state.soldiers[i].id : 0;
            }
            return state;
        }

        private static string Advice(CampaignState state, MissionType type, bool waiting = false, params string[] enemies)
        {
            return SquadAdvice.Format(SquadAdvice.Collect(state, type, Settings.ArmoryRules, waiting, enemies), 9);
        }

        [Test]
        public void TheIdsUsed_ExistInTheArmory()
        {
            ArmoryRules armory = Settings.ArmoryRules;
            foreach (string id in new[] { SquadAdvice.ZatId, SquadAdvice.StunGrenadeId, SquadAdvice.MedkitId, SquadAdvice.DisruptorId, SquadAdvice.AntidoteId })
            {
                Assert.IsNotNull(armory.Find(id), id);
            }
            foreach (string classId in new[] { SquadAdvice.HealerClassId, SquadAdvice.ReaderClassId })
            {
                Assert.IsNotNull(AssetDatabase.LoadMainAssetAtPath($"Assets/Data/Classes/{classId}.asset"), classId);
            }
        }

        [Test]
        public void NobodyToHeal_IsSaid_UntilSomeoneCan()
        {
            CampaignState state = CreateState();
            StringAssert.Contains("personne ne peut soigner", Advice(state, MissionType.Elimination));
            state.soldiers[0].itemId = SquadAdvice.MedkitId;
            Assert.IsEmpty(Advice(state, MissionType.Elimination), "la trousse suffit");
            state.soldiers[0].itemId = string.Empty;
            state.squadSlots[2] = state.soldiers[2].id;
            Assert.IsEmpty(Advice(state, MissionType.Elimination), "le Scientifique soigne");
        }

        [Test]
        public void TheMission_DecidesTheAdvice()
        {
            CampaignState state = CreateState();
            state.soldiers[0].itemId = SquadAdvice.MedkitId;
            CampaignArmory.AddStock(state, SquadAdvice.ZatId, 1);
            StringAssert.Contains("vivant", Advice(state, MissionType.Capture));
            Assert.IsEmpty(Advice(state, MissionType.Sabotage));
            state.soldiers[1].sidearmId = SquadAdvice.ZatId;
            Assert.IsEmpty(Advice(state, MissionType.Capture), "un zat est emporté");

            StringAssert.Contains("Archéologue", Advice(state, MissionType.Study));
            state.soldiers[3].status = SoldierStatus.Wounded;
            Assert.IsEmpty(Advice(state, MissionType.Study), "le seul Archéologue est blessé : le conseil ne servirait à rien");
        }

        [Test]
        public void TheProbe_AndTheEmptyPlace_AddTheirs()
        {
            CampaignState state = CreateState();
            state.soldiers[0].itemId = SquadAdvice.MedkitId;
            Assert.IsEmpty(Advice(state, MissionType.Elimination, false, "jaffa", "kull"), "pas de Perturbateur à la base");
            CampaignArmory.AddStock(state, SquadAdvice.DisruptorId, 1);
            StringAssert.Contains("Perturbateur", Advice(state, MissionType.Elimination, false, "jaffa", "kull"));
            Assert.IsEmpty(Advice(state, MissionType.Elimination, false, "jaffa", "jaffa"));
            StringAssert.Contains("il reste une place", Advice(state, MissionType.Elimination, true));
            for (int i = 0; i < state.squadSlots.Count; i++)
            {
                state.squadSlots[i] = 0;
            }
            Assert.IsEmpty(Advice(state, MissionType.Elimination, true), "équipe vide : rien à conseiller encore");
        }

        [Test]
        public void TheLine_KeepsOnlyTheFirstOnes()
        {
            var advice = new List<string> { "un", "deux", "trois" };
            Assert.AreEqual("Conseils : un ; deux.", SquadAdvice.Format(advice));
            Assert.AreEqual("Conseil : un.", SquadAdvice.Format(advice.Take(1).ToList()));
            Assert.IsEmpty(SquadAdvice.Format(null));
        }
    }
}
