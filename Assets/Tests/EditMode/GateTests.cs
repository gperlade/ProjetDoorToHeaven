using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>
    /// Tests de la porte des étoiles (étape 32) : les 39 symboles et le point d'origine, adresses, désignations « G3X-219 »,
    /// dessins des symboles, destinations des réglages et scène de mission, destination gardée dans le bilan de mission.
    /// </summary>
    public sealed class GateTests
    {
        private readonly List<Object> created = new List<Object>();

        [TearDown]
        public void Cleanup()
        {
            foreach (Object asset in created)
            {
                Object.DestroyImmediate(asset);
            }
            created.Clear();
            CampaignSession.End();
        }

        private GateDestination Destination(string designation, int[] address, string scene = "")
        {
            var destination = ScriptableObject.CreateInstance<GateDestination>();
            destination.Configure(designation, "Description", address, scene);
            created.Add(destination);
            return destination;
        }

        [Test]
        public void Glyphs_ThirtyNineNamesWithEarthAsPointOfOrigin()
        {
            Assert.AreEqual(39, GateGlyphs.Count);
            Assert.AreEqual(1, GateGlyphs.PointOfOrigin);
            Assert.AreEqual("Terre", GateGlyphs.GetName(GateGlyphs.PointOfOrigin));
            Assert.AreEqual("Coupe", GateGlyphs.GetName(2));
            Assert.AreEqual("Orion", GateGlyphs.GetName(30));
            Assert.AreEqual("Lion", GateGlyphs.GetName(39));
            Assert.AreEqual("?", GateGlyphs.GetName(0));
            Assert.AreEqual("?", GateGlyphs.GetName(40));

            var names = new HashSet<string>();
            for (int glyph = 1; glyph <= GateGlyphs.Count; glyph++)
            {
                Assert.IsTrue(names.Add(GateGlyphs.GetName(glyph)), $"Nom en double : {GateGlyphs.GetName(glyph)}.");
            }
        }

        [Test]
        public void Address_SixDifferentGlyphsWithoutThePointOfOrigin()
        {
            Assert.AreEqual(GateAddressCheck.Ok, GateGlyphs.CheckAddress(new[] { 30, 12, 25, 4, 33, 17 }));
            Assert.AreEqual(GateAddressCheck.WrongLength, GateGlyphs.CheckAddress(new[] { 30, 12, 25, 4, 33 }));
            Assert.AreEqual(GateAddressCheck.WrongLength, GateGlyphs.CheckAddress(null));
            Assert.AreEqual(GateAddressCheck.InvalidGlyph, GateGlyphs.CheckAddress(new[] { 30, 12, 25, 4, 33, 40 }));
            Assert.AreEqual(GateAddressCheck.OriginInAddress, GateGlyphs.CheckAddress(new[] { 30, 12, 25, 4, 33, 1 }));
            Assert.AreEqual(GateAddressCheck.DuplicateGlyph, GateGlyphs.CheckAddress(new[] { 30, 12, 25, 4, 30, 17 }));
            StringAssert.Contains("6 symboles", GateGlyphs.FormatCheck(GateAddressCheck.WrongLength));
        }

        [Test]
        public void DialSequence_AddsThePointOfOriginInSeventhPosition()
        {
            var sequence = new List<int>();
            GateGlyphs.GetDialSequence(new[] { 30, 12, 25, 4, 33, 17 }, sequence);

            CollectionAssert.AreEqual(new[] { 30, 12, 25, 4, 33, 17, 1 }, sequence);
            Assert.AreEqual("Orion · Sagittaire · Persée · Bouvier · Gémeaux · Petit Cheval · Terre",
                GateGlyphs.FormatDialSequence(new[] { 30, 12, 25, 4, 33, 17 }));
        }

        [Test]
        public void Designation_FollowsTheSeriesFormatWithAG()
        {
            Assert.IsTrue(GateGlyphs.IsValidDesignation("G3X-219"));
            Assert.IsTrue(GateGlyphs.IsValidDesignation("G5C-118"));
            Assert.IsFalse(GateGlyphs.IsValidDesignation("P3X-219"), "Le P de la série est remplacé par un G.");
            Assert.IsFalse(GateGlyphs.IsValidDesignation("G3x-219"));
            Assert.IsFalse(GateGlyphs.IsValidDesignation("G3X-21"));
            Assert.IsFalse(GateGlyphs.IsValidDesignation(string.Empty));
        }

        [Test]
        public void Shapes_EveryGlyphHasAValidDrawing()
        {
            Assert.AreEqual(GateGlyphs.Count, GateGlyphShapes.Count);
            for (int glyph = 1; glyph <= GateGlyphs.Count; glyph++)
            {
                GateGlyphShapes.Shape shape = GateGlyphShapes.Get(glyph);
                string name = GateGlyphs.GetName(glyph);
                Assert.GreaterOrEqual(shape.Stars.Length, 3, $"{name} : au moins 3 étoiles.");
                Assert.Greater(shape.Lines.Length, 0, $"{name} : au moins un trait.");
                Assert.AreEqual(0, shape.Lines.Length % 2, $"{name} : les traits vont par paires.");
                foreach (int index in shape.Lines)
                {
                    Assert.That(index, Is.InRange(0, shape.Stars.Length - 1), $"{name} : étoile {index} inconnue.");
                }
                foreach (Vector2 star in shape.Stars)
                {
                    Assert.That(star.x, Is.InRange(0f, 1f), name);
                    Assert.That(star.y, Is.InRange(0f, 1f), name);
                }
            }
            Assert.AreEqual(0, GateGlyphShapes.Get(0).Stars.Length);
        }

        [Test]
        public void Settings_FindDestinationAndItsMissionScene()
        {
            var settings = ScriptableObject.CreateInstance<CampaignSettings>();
            created.Add(settings);
            GateDestination forest = Destination("G3X-219", new[] { 30, 12, 25, 4, 33, 17 });
            GateDestination other = Destination("G2R-604", new[] { 19, 6, 28, 36, 11, 22 }, "OtherMap");
            settings.SetDestinations(new[] { forest, other });

            Assert.AreSame(other, settings.FindDestination("G2R-604"));
            Assert.IsNull(settings.FindDestination("G9Z-999"));
            Assert.IsNull(settings.FindDestination(string.Empty));
            Assert.AreEqual(settings.MissionScene, settings.GetMissionScene(forest), "Sans scène précisée : celle des réglages.");
            Assert.AreEqual("OtherMap", settings.GetMissionScene(other));
            Assert.AreEqual(settings.MissionScene, settings.GetMissionScene(null));
        }

        [Test]
        public void Mission_DestinationIsKeptInTheReport()
        {
            var soldiers = new List<(string, string)> { ("Alpha", "Class_Soldat"), ("Bravo", "Class_Soldat") };
            CampaignState state = CampaignRules.CreateNew(1000000, 2027, 1, 1, soldiers);
            CampaignSession.Begin(state, 0);
            CampaignSession.BeginMission(new[] { state.soldiers[0].id }, "G3X-219");
            Assert.AreEqual("G3X-219", CampaignSession.PendingDestination);

            var report = new MissionReport { victory = true, turns = 4, destination = CampaignSession.PendingDestination };
            report.sentSoldierIds.Add(state.soldiers[0].id);
            Assert.IsTrue(CampaignSession.CompleteMission(report, 1));

            Assert.AreEqual(string.Empty, CampaignSession.PendingDestination);
            Assert.AreEqual("G3X-219 : VICTOIRE en 4 tours. Aucune perte.", CampaignRules.FormatMissionReport(state, state.lastMission));
            report.destination = string.Empty;
            Assert.AreEqual("VICTOIRE en 4 tours. Aucune perte.", CampaignRules.FormatMissionReport(state, report), "Mission plus ancienne.");
        }

        [Test]
        public void Data_TheThreeDestinationsAreValid()
        {
            var settings = AssetDatabase.LoadAssetAtPath<CampaignSettings>("Assets/Data/Campaign/CampaignSettings.asset");
            Assert.IsNotNull(settings, "Réglages de la campagne introuvables.");
            Assert.AreEqual(3, settings.Destinations.Length, "Pour l'instant, toujours les 3 mêmes destinations.");
            var designations = new HashSet<string>();
            foreach (GateDestination destination in settings.Destinations)
            {
                Assert.IsNotNull(destination);
                Assert.IsTrue(GateGlyphs.IsValidDesignation(destination.Designation), destination.Designation);
                Assert.IsTrue(designations.Add(destination.Designation), "Désignation en double.");
                Assert.AreEqual(GateAddressCheck.Ok, GateGlyphs.CheckAddress(destination.Address), destination.Designation);
                Assert.IsNotEmpty(destination.Description);
            }
        }
    }
}
