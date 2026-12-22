using System.Collections.Generic;
using DoorToHeaven.AI;
using DoorToHeaven.Grid;
using NUnit.Framework;
using UnityEngine;

namespace DoorToHeaven.Tests
{
    /// <summary>Groupes de gardes : mémoire des dernières positions connues des soldats (GameDesign, « Intelligence artificielle ennemie »).</summary>
    public sealed class EnemyGroupTests
    {
        [Test]
        public void Memory_RemembersLastSeenCell()
        {
            var memory = new EnemyGroupMemory();
            var alpha = new object();
            var bravo = new object();
            var known = new List<GridPosition>();

            memory.CopyKnownCells(known);
            Assert.AreEqual(0, known.Count, "Personne n'a encore été vu : le groupe reste à son poste.");

            memory.Remember(alpha, new GridPosition(2, 3));
            memory.Remember(bravo, new GridPosition(5, 5));
            memory.Remember(alpha, new GridPosition(4, 3)); // revu ailleurs : la case est remplacée
            Assert.AreEqual(2, memory.Count);
            Assert.IsTrue(memory.TryGetLastKnownCell(alpha, out GridPosition alphaCell));
            Assert.AreEqual(new GridPosition(4, 3), alphaCell);

            memory.Forget(bravo); // case revue sans lui
            memory.CopyKnownCells(known);
            Assert.AreEqual(1, known.Count);
            Assert.AreEqual(new GridPosition(4, 3), known[0]);
            Assert.IsFalse(memory.TryGetLastKnownCell(bravo, out _));
        }

        [Test]
        public void Memory_IgnoresMissingSoldier()
        {
            var memory = new EnemyGroupMemory();
            memory.Remember(null, new GridPosition(1, 1));
            memory.Forget(null);
            Assert.AreEqual(0, memory.Count);
            Assert.IsFalse(memory.TryGetLastKnownCell(null, out _));
        }

        [Test]
        public void GroupMember_KeepsItsGroup()
        {
            var guard = new GameObject("Guard");
            try
            {
                EnemyGroupMember member = guard.AddComponent<EnemyGroupMember>();
                member.Configure(2);
                Assert.AreEqual(2, member.GroupId);
            }
            finally
            {
                Object.DestroyImmediate(guard);
            }
        }
    }
}
