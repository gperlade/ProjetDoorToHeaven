using System;
using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Grid;
using DoorToHeaven.UI;
using UnityEngine;

namespace DoorToHeaven.AI
{
    /// <summary>
    /// Image du planeur de la mort (étape 68) : carrés rouges qui pulsent sur la bande visée, puis un planeur qui traverse le ciel en
    /// tirant. Modèle provisoire fait de formes simples, à remplacer par un vrai modèle 3D.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class GliderView : MonoBehaviour
    {
        [Tooltip("Matériau du planeur.")]
        [SerializeField] private Material hullMaterial;
        [Tooltip("Matériau des tirs (URP Unlit).")]
        [SerializeField] private Material boltMaterial;
        [Tooltip("Altitude du passage, en mètres.")]
        [SerializeField, Min(3f)] private float altitude = 11f;
        [Tooltip("Durée du passage, en secondes.")]
        [SerializeField, Min(0.2f)] private float duration = 1.8f;
        [Tooltip("Distance parcourue avant et après la bande, en mètres.")]
        [SerializeField, Min(5f)] private float approach = 28f;

        private MeshRenderer zoneRenderer;
        private Mesh zoneMesh;
        private MaterialPropertyBlock block;
        private Color zoneColor;
        private Transform glider;
        private LineRenderer bolt;
        private float boltUntil;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(Material hull, Material bolts)
        {
            hullMaterial = hull;
            boltMaterial = bolts;
        }

        /// <summary>Marque les cases où il ne faut pas rester.</summary>
        public void ShowZone(TacticalGrid grid, IReadOnlyList<Vector2Int> cells)
        {
            EnsureZone();
            zoneRenderer.enabled = CellAreaMesh.Build(zoneMesh, grid, cells, 0.94f) > 0;
        }

        public void HideZone()
        {
            if (zoneRenderer != null)
            {
                zoneRenderer.enabled = false;
            }
        }

        /// <summary>Le planeur traverse le ciel dans le sens de la bande ; hit est appelé à chaque tir, dans l'ordre des impacts.</summary>
        public IEnumerator PlayPass(IReadOnlyList<Vector3> impacts, Action<int, Vector3> hit)
        {
            EnsureGlider();
            Vector3 first = impacts[0];
            Vector3 last = impacts[impacts.Count - 1];
            Vector3 direction = last - first;
            direction.y = 0f;
            direction = direction.sqrMagnitude > 0.01f ? direction.normalized : Vector3.forward;
            float height = Mathf.Max(first.y, last.y) + altitude;
            Vector3 start = first - direction * approach;
            Vector3 end = last + direction * approach;
            float length = Vector3.Distance(new Vector3(start.x, 0f, start.z), new Vector3(end.x, 0f, end.z));
            glider.rotation = Quaternion.LookRotation(direction);
            glider.gameObject.SetActive(true);
            int next = 0;
            for (float time = 0f; time < duration; time += Time.deltaTime)
            {
                float progress = time / duration;
                Vector3 position = Vector3.Lerp(start, end, progress);
                position.y = height;
                glider.position = position;
                // Il tire un peu en avant de lui : le tir part quand l'impact est à 45 degrés sous son nez.
                while (next < impacts.Count && progress * length + altitude >= Vector3.Dot(impacts[next] - start, direction))
                {
                    ShowBolt(position, impacts[next]);
                    hit(next, impacts[next]);
                    next++;
                }
                yield return null;
            }
            for (; next < impacts.Count; next++)
            {
                hit(next, impacts[next]);
            }
            glider.gameObject.SetActive(false);
        }

        private void ShowBolt(Vector3 from, Vector3 to)
        {
            bolt.enabled = true;
            bolt.SetPosition(0, from);
            bolt.SetPosition(1, to);
            boltUntil = Time.time + 0.12f;
        }

        private void Update()
        {
            if (bolt != null && bolt.enabled && Time.time > boltUntil)
            {
                bolt.enabled = false;
            }
            if (zoneRenderer != null && zoneRenderer.enabled)
            {
                Color color = zoneColor;
                color.a *= 0.85f + 0.15f * Mathf.Sin(Time.time * 5f);
                block.SetColor("_BaseColor", color);
                zoneRenderer.SetPropertyBlock(block);
            }
        }

        private void Awake() => EnsureZone();

        private void OnDestroy()
        {
            if (zoneMesh != null)
            {
                Destroy(zoneMesh);
            }
        }

        private void EnsureZone()
        {
            if (zoneMesh != null)
            {
                return;
            }
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            zoneRenderer = GetComponent<MeshRenderer>();
            zoneRenderer.enabled = false;
            zoneColor = zoneRenderer.sharedMaterial != null ? zoneRenderer.sharedMaterial.color : Color.red;
            block = new MaterialPropertyBlock();
            zoneMesh = new Mesh { name = "GliderZone" };
            GetComponent<MeshFilter>().sharedMesh = zoneMesh;
        }

        /// <summary>Un corps et deux ailes en croissant, tournées vers le bas.</summary>
        private void EnsureGlider()
        {
            if (glider != null)
            {
                return;
            }
            glider = new GameObject("DeathGlider").transform;
            glider.SetParent(transform, false);
            AddPart(PrimitiveType.Sphere, Vector3.zero, Vector3.zero, new Vector3(1.7f, 1.1f, 3f));
            for (int side = -1; side <= 1; side += 2)
            {
                AddPart(PrimitiveType.Cube, new Vector3(1.7f * side, 0.15f, -0.2f), new Vector3(0f, 0f, -8f * side), new Vector3(2.4f, 0.22f, 1.9f));
                AddPart(PrimitiveType.Cube, new Vector3(3.6f * side, -0.45f, 0.1f), new Vector3(0f, 0f, -30f * side), new Vector3(2f, 0.2f, 1.5f));
                AddPart(PrimitiveType.Cube, new Vector3(4.8f * side, -1.5f, 0.5f), new Vector3(0f, 0f, -58f * side), new Vector3(1.7f, 0.16f, 1f));
            }
            var boltObject = new GameObject("GliderBolt");
            boltObject.transform.SetParent(transform, false);
            bolt = boltObject.AddComponent<LineRenderer>();
            bolt.sharedMaterial = boltMaterial;
            bolt.useWorldSpace = true;
            bolt.widthMultiplier = 0.35f;
            bolt.positionCount = 2;
            bolt.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bolt.enabled = false;
        }

        private void AddPart(PrimitiveType shape, Vector3 position, Vector3 angles, Vector3 scale)
        {
            GameObject part = GameObject.CreatePrimitive(shape);
            Collider partCollider = part.GetComponent<Collider>();
            partCollider.enabled = false; // tout de suite : jamais sur la trajectoire d'un regard ou de la souris
            Destroy(partCollider);
            part.transform.SetParent(glider, false);
            part.transform.localPosition = position;
            part.transform.localEulerAngles = angles;
            part.transform.localScale = scale;
            part.GetComponent<MeshRenderer>().sharedMaterial = hullMaterial;
        }
    }
}
