using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.UI;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Composition de la porte (étape 53) : déroulé de l'animation, sans affichage.</summary>
    public sealed class GateDialingTests
    {
        private static readonly int[] Address = { 14, 32, 7, 21, 39, 11 };

        private static GateDialingTimeline CreateTimeline()
        {
            var sequence = new List<int>();
            GateGlyphs.GetDialSequence(Address, sequence);
            return new GateDialingTimeline(sequence);
        }

        [Test]
        public void EachStop_PutsTheSymbolUnderTheTopChevron()
        {
            GateDialingTimeline timeline = CreateTimeline();
            Assert.AreEqual(7, timeline.Count);
            const float step = GateDialingTimeline.TurnTime + GateDialingTimeline.LockTime;
            for (int i = 0; i < timeline.Count; i++)
            {
                GateDialingFrame frame = timeline.Evaluate(i * step + GateDialingTimeline.TurnTime + 0.5f * GateDialingTimeline.LockTime);
                Assert.AreEqual(i, frame.CurrentIndex);
                Assert.AreEqual(i, frame.LockedCount);
                Assert.AreEqual(0.5f, frame.Locking, 0.01f);
                // Rotation de l'anneau = place du symbole : il est arrivé en haut.
                Assert.AreEqual(0f, Mathf.DeltaAngle(frame.RingAngle, GateDialingTimeline.GetGlyphAngle(timeline.GetGlyph(i))), 0.05f);
            }
            Assert.AreEqual(GateGlyphs.PointOfOrigin, timeline.GetGlyph(6));
        }

        [Test]
        public void Ring_TurnsOneWay_ThenTheOther()
        {
            GateDialingTimeline timeline = CreateTimeline();
            const float step = GateDialingTimeline.TurnTime + GateDialingTimeline.LockTime;
            for (int i = 0; i < timeline.Count; i++)
            {
                float start = timeline.Evaluate(i * step).RingAngle;
                float middle = timeline.Evaluate(i * step + GateDialingTimeline.TurnTime * 0.5f).RingAngle;
                float end = timeline.Evaluate(i * step + GateDialingTimeline.TurnTime).RingAngle;
                float direction = i % 2 == 0 ? 1f : -1f;
                Assert.Greater((middle - start) * direction, 1f);
                Assert.Greater((end - middle) * direction, 1f);
                Assert.LessOrEqual(Mathf.Abs(end - start), 360f);
            }
        }

        [Test]
        public void Passage_OpensOnlyAfterTheSeventhChevron()
        {
            GateDialingTimeline timeline = CreateTimeline();
            GateDialingFrame before = timeline.Evaluate(timeline.DialingDuration - 0.01f);
            Assert.AreEqual(6, before.LockedCount);
            Assert.AreEqual(0f, before.Burst);
            Assert.AreEqual(0f, before.Horizon);
            Assert.AreEqual("Chevron 7 verrouillé !", GateDialingHud.FormatStatus(before, "G3X-219"));

            GateDialingFrame burst = timeline.Evaluate(timeline.DialingDuration + GateDialingTimeline.BurstTime * 0.5f);
            Assert.AreEqual(7, burst.LockedCount);
            Assert.AreEqual(-1, burst.CurrentIndex);
            Assert.AreEqual(0.5f, burst.Burst, 0.01f);
            Assert.IsFalse(burst.Finished);
            StringAssert.Contains("G3X-219", GateDialingHud.FormatStatus(burst, "G3X-219"));

            GateDialingFrame end = timeline.Evaluate(timeline.Duration);
            Assert.AreEqual(1f, end.Horizon);
            Assert.IsTrue(end.Finished);
            Assert.Less(timeline.Duration, 10f); // jamais plus de dix secondes
        }
    }
}
