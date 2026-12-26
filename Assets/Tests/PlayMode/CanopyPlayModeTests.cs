using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Campaign;
using DoorToHeaven.Grid;
using DoorToHeaven.Maps;
using DoorToHeaven.Units;
using DoorToHeaven.Vision;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace DoorToHeaven.Tests
{
    /// <summary>Feuillages (étape 73), en mode Play : effacés devant un soldat ou un ennemi repéré, jamais devant un ennemi caché.</summary>
    public sealed class CanopyPlayModeTests : MissionPlayModeTestBase
    {
        private Camera eye;

        [TearDown]
        public void RemoveEye()
        {
            if (eye != null)
            {
                Object.Destroy(eye.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator Canopy_InFrontOfAUnit_FadesOnlyIfThePlayerSeesIt([Values(EnvironmentChoice.Forest, EnvironmentChoice.Snow)] string environment)
        {
            yield return StartMission(MissionType.Elimination, 7310, 1, plan => plan.environmentId = environment);
            CanopyVisibilityController canopies = Object.FindAnyObjectByType<CanopyVisibilityController>();
            Assert.IsNotNull(canopies);
            Transform trees = GameObject.Find("Obstacles").transform;
            int treeCount = 0;
            foreach (Transform child in trees)
            {
                treeCount += child.name.StartsWith("Tree_") ? 1 : 0;
            }
            Assert.Greater(treeCount, 5);
            Assert.AreEqual(treeCount, canopies.Count, "tous les arbres, aucun rocher");

            // Une caméra d'essai, que rien d'autre ne déplace ; le contrôleur est mis à jour à la main.
            eye = new GameObject("TestEye").AddComponent<Camera>();
            eye.enabled = false;
            canopies.enabled = false;
            // Sans point d'action, pas de zone accessible : seuls les personnages comptent ici (la zone est vérifiée à part).
            foreach (Unit unit in SquadUnits())
            {
                unit.GetComponent<UnitActionPoints>().SpendAll();
            }
            yield return null;
            yield return null;
            Unit soldier = SquadUnits()[0], enemy = Enemies()[0];
            canopies.Configure(eye, 0, selection, enemy.transform.parent, trees);

            Transform tree = trees.Find("Tree_001");
            Vector3 top = LeavesOf(tree)[0].bounds.center;
            LookThrough(top, soldier);
            canopies.Refresh();
            Assert.Greater(canopies.HiddenCount, 0);
            foreach (Renderer leaves in LeavesOf(tree))
            {
                Assert.AreEqual(ShadowCastingMode.ShadowsOnly, leaves.shadowCastingMode, "le feuillage s'efface, son ombre reste");
            }
            Assert.AreEqual(ShadowCastingMode.On, tree.Find("Trunk").GetComponent<Renderer>().shadowCastingMode, "le tronc reste affiché");

            // Caméra au-dessus de l'arbre, tournée vers le vide : tout revient.
            eye.transform.position = new Vector3(-500f, 5f, -500f);
            foreach (Unit unit in SquadUnits())
            {
                unit.gameObject.SetActive(false);
            }
            canopies.Refresh();
            Assert.AreEqual(0, CountHiddenFor(tree), "plus rien à montrer derrière cet arbre");

            // Un ennemi que l'escouade ne voit pas n'efface rien ; repéré, il efface.
            UnitVisibility visibility = enemy.GetComponent<UnitVisibility>();
            LookThrough(top, enemy);
            foreach (Unit other in Enemies())
            {
                other.GetComponent<UnitVisibility>().SetVisible(false);
            }
            canopies.Refresh();
            Assert.AreEqual(0, canopies.HiddenCount, "un feuillage effacé trahirait un ennemi caché");
            visibility.SetVisible(true);
            canopies.Refresh();
            Assert.AreEqual(LeavesOf(tree).Count, CountHiddenFor(tree));

            // Un arbre détruit entre-temps ne gêne pas le contrôleur.
            Object.DestroyImmediate(tree.gameObject);
            visibility.SetVisible(false);
            Assert.DoesNotThrow(canopies.Refresh);
        }

        /// <summary>Étape 78 : les cases où le soldat sélectionné peut aller, et le milieu de l'écran, ne sont pas cachés non plus.</summary>
        [UnityTest]
        public IEnumerator Canopy_InFrontOfAReachableCell_OrAtTheCenterOfTheScreen_Fades()
        {
            yield return StartMission(MissionType.Elimination, 7310, 1, plan => plan.environmentId = EnvironmentChoice.Forest);
            CanopyVisibilityController canopies = Object.FindAnyObjectByType<CanopyVisibilityController>();
            canopies.enabled = false;
            RemoveEnemies(1);
            ReachableArea area = Object.FindAnyObjectByType<UnitMoveController>().CurrentArea;
            Assert.IsNotNull(area);
            Camera view = Camera.main;
            canopies.Refresh();
            Transform trees = GameObject.Find("Obstacles").transform;
            int hidden = 0;
            foreach (Transform tree in trees)
            {
                if (!tree.name.StartsWith("Tree_"))
                {
                    continue;
                }
                Bounds bounds = LeavesOf(tree)[0].bounds;
                bool inTheWay = false;
                foreach (GridPosition cell in area.ReachableCells)
                {
                    inTheWay |= CanopyRules.Blocks(view.transform.position, area.Grid.GridToWorld(cell) + Vector3.up * 0.2f, bounds.center, bounds.extents, 0.9f);
                }
                if (inTheWay)
                {
                    hidden++;
                    Assert.Greater(CountHiddenFor(tree), 0, tree.name + " cache une case accessible");
                }
            }
            Assert.Greater(hidden, 0, "cet essai doit avoir au moins un arbre devant la zone");

            // Zone fermée, caméra emmenée ailleurs : l'arbre du milieu de l'écran s'efface.
            foreach (Unit unit in SquadUnits())
            {
                unit.GetComponent<UnitActionPoints>().SpendAll();
            }
            Object.FindAnyObjectByType<DoorToHeaven.CameraSystem.CameraController>().enabled = false;
            yield return null;
            yield return null;
            Transform far = null;
            foreach (Transform tree in trees)
            {
                if (tree.name.StartsWith("Tree_") && (far == null || (tree.position - SquadUnits()[0].transform.position).sqrMagnitude
                    > (far.position - SquadUnits()[0].transform.position).sqrMagnitude))
                {
                    far = tree;
                }
            }
            canopies.Refresh();
            Assert.AreEqual(0, CountHiddenFor(far));
            view.transform.parent.position = new Vector3(far.position.x, 0f, far.position.z);
            canopies.Refresh();
            Assert.Greater(CountHiddenFor(far), 0);
        }

        /// <summary>Place la caméra d'essai sur la droite qui part du personnage et traverse ce point.</summary>
        private void LookThrough(Vector3 point, Unit unit)
        {
            Vector3 chest = unit.transform.position + Vector3.up * 0.9f;
            eye.transform.position = point + (point - chest).normalized * 8f;
        }

        private static List<Renderer> LeavesOf(Transform tree)
        {
            var leaves = new List<Renderer>();
            foreach (Renderer part in tree.GetComponentsInChildren<Renderer>())
            {
                if (part.GetComponent<Collider>() == null)
                {
                    leaves.Add(part);
                }
            }
            return leaves;
        }

        private static int CountHiddenFor(Transform tree)
        {
            int count = 0;
            foreach (Renderer leaves in LeavesOf(tree))
            {
                count += leaves.shadowCastingMode == ShadowCastingMode.ShadowsOnly ? 1 : 0;
            }
            return count;
        }
    }
}
