using System.Collections.Generic;
using DoorToHeaven.Combat;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Aspect des objets posés (étape 90), provisoire et entièrement créé par le code : un nuage de boules grises qui ondulent pour la fumée,
    /// la silhouette bleutée du lanceur pour le leurre, une petite balise et un anneau qui bat pour le détecteur.
    /// Ajouté au lancement par GrenadeEffectView.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FieldDeviceView : MonoBehaviour
    {
        private const int PuffsPerCell = 1;
        private const float PuffSize = 1.7f;
        private const int FlamesPerCell = 3;
        private const float RingWidth = 0.12f;
        private const int RingPoints = 48;
        private const float PulseDuration = 1.8f;

        private static readonly Color SmokeColor = new Color(0.78f, 0.8f, 0.82f, 0.09f);
        private static readonly Color HologramColor = new Color(0.35f, 0.75f, 1f, 0.42f);
        private static readonly Color FlameColor = new Color(1f, 0.45f, 0.08f, 0.5f);
        private static readonly Color FlameCoreColor = new Color(1f, 0.85f, 0.3f, 0.6f);
        private static readonly Color FireLightColor = new Color(1f, 0.55f, 0.2f);
        private static readonly Color ScannerColor = new Color(0.45f, 1f, 0.6f, 0.85f);

        /// <summary>Ce qui est affiché pour un objet posé.</summary>
        private sealed class Shown
        {
            public FieldDevice Device;
            public GameObject Root;
            public LineRenderer Ring;
            public Light FireLight;
            public readonly List<Transform> Flames = new List<Transform>();
            public readonly List<Vector3> FlameSizes = new List<Vector3>();
            public readonly List<Transform> Puffs = new List<Transform>();
            public readonly List<Vector3> PuffCenters = new List<Vector3>();
            public readonly List<Mesh> Meshes = new List<Mesh>();
        }

        private readonly List<Shown> shown = new List<Shown>();
        private FieldDevices devices;
        private Material smokeMaterial;
        private Material hologramMaterial;
        private Material scannerMaterial;
        private Material flameMaterial;
        private Material flameCoreMaterial;
        private Mesh sphere;

        /// <summary>Nombre d'objets affichés (utile pour les tests).</summary>
        public int ShownCount => shown.Count;

        public static FieldDeviceView Create(Transform parent)
        {
            var root = new GameObject("FieldDevices");
            root.transform.SetParent(parent, false);
            return root.AddComponent<FieldDeviceView>();
        }

        private void Start()
        {
            devices = FieldDevices.Active;
            if (devices == null)
            {
                enabled = false;
                return;
            }
            devices.Deployed += OnDeployed;
            devices.Ended += OnEnded;
            foreach (FieldDevice device in devices.Devices)
            {
                OnDeployed(device); // mission reprise : déjà en place
            }
        }

        private void OnDestroy()
        {
            if (devices != null)
            {
                devices.Deployed -= OnDeployed;
                devices.Ended -= OnEnded;
            }
            foreach (Shown entry in shown)
            {
                Clear(entry);
            }
            Destroy(smokeMaterial);
            Destroy(hologramMaterial);
            Destroy(scannerMaterial);
            Destroy(flameMaterial);
            Destroy(flameCoreMaterial);
        }

        private void OnDeployed(FieldDevice device)
        {
            if (shown.Exists(entry => entry.Device == device))
            {
                return;
            }
            var added = new Shown { Device = device, Root = new GameObject(device.Kind + "_" + device.Cell) };
            added.Root.transform.SetParent(transform, false);
            added.Root.transform.position = devices.GetWorldPosition(device);
            switch (device.Kind)
            {
                case FieldDeviceKind.Smoke: BuildSmoke(added); break;
                case FieldDeviceKind.Decoy: BuildHologram(added); break;
                case FieldDeviceKind.Scanner: BuildScanner(added); break;
                case FieldDeviceKind.Fire: BuildFire(added); break;
            }
            shown.Add(added);
        }

        private void OnEnded(FieldDevice device)
        {
            int index = shown.FindIndex(entry => entry.Device == device);
            if (index >= 0)
            {
                Clear(shown[index]);
                shown.RemoveAt(index);
            }
        }

        private static void Clear(Shown entry)
        {
            foreach (Mesh mesh in entry.Meshes)
            {
                Destroy(mesh);
            }
            Destroy(entry.Root);
        }

        private void BuildSmoke(Shown entry)
        {
            smokeMaterial = GetMaterial(smokeMaterial, SmokeColor);
            int radius = entry.Device.Radius;
            // Toujours le même nuage pour la même case : rien ne saute à la reprise d'une mission.
            var random = new System.Random(entry.Device.Cell.GetHashCode());
            for (int z = -radius; z <= radius; z++)
            {
                for (int x = -radius; x <= radius; x++)
                {
                    for (int i = 0; i < PuffsPerCell; i++)
                    {
                        var center = new Vector3(x + Jitter(random), 0.55f + 0.7f * (float)random.NextDouble(), z + Jitter(random));
                        Transform puff = AddMesh(entry, GetSphere(), smokeMaterial, center, Quaternion.identity, Vector3.one * PuffSize);
                        entry.Puffs.Add(puff);
                        entry.PuffCenters.Add(center);
                    }
                }
            }
        }

        /// <summary>Feu (étape 124, image provisoire) : trois flammes par case, qui vacillent, et une lueur.</summary>
        private void BuildFire(Shown entry)
        {
            flameMaterial = GetMaterial(flameMaterial, FlameColor);
            flameCoreMaterial = GetMaterial(flameCoreMaterial, FlameCoreColor);
            int radius = entry.Device.Radius;
            var random = new System.Random(entry.Device.Cell.GetHashCode());
            for (int z = -radius; z <= radius; z++)
            {
                for (int x = -radius; x <= radius; x++)
                {
                    for (int i = 0; i < FlamesPerCell; i++)
                    {
                        float height = 0.45f + 0.55f * (float)random.NextDouble();
                        var size = new Vector3(0.3f, height, 0.3f);
                        var center = new Vector3(x + Jitter(random) * 1.2f, height * 0.4f, z + Jitter(random) * 1.2f);
                        entry.Flames.Add(AddMesh(entry, GetSphere(), i == 0 ? flameCoreMaterial : flameMaterial, center, Quaternion.identity, size));
                        entry.FlameSizes.Add(size);
                    }
                }
            }
            var glow = new GameObject("Glow");
            glow.transform.SetParent(entry.Root.transform, false);
            glow.transform.localPosition = Vector3.up * 1.2f;
            entry.FireLight = glow.AddComponent<Light>();
            entry.FireLight.type = LightType.Point;
            entry.FireLight.color = FireLightColor;
            entry.FireLight.range = radius * 2f + 4f;
            entry.FireLight.shadows = LightShadows.None;
        }

        private static float Jitter(System.Random random) => ((float)random.NextDouble() - 0.5f) * 0.6f;

        /// <summary>Copie figée du modèle du lanceur, arme comprise ; une simple colonne de lumière s'il a disparu.</summary>
        private void BuildHologram(Shown entry)
        {
            hologramMaterial = GetMaterial(hologramMaterial, HologramColor);
            Unit owner = FindOwner(entry.Device.Owner);
            int parts = 0;
            if (owner != null)
            {
                Matrix4x4 toOwner = owner.transform.worldToLocalMatrix;
                foreach (Renderer source in owner.GetComponentsInChildren<Renderer>())
                {
                    if (!source.enabled || !TryGetMesh(source, entry, out Mesh mesh, out Vector3 scale))
                    {
                        continue;
                    }
                    Transform part = AddMesh(entry, mesh, hologramMaterial, toOwner.MultiplyPoint3x4(source.transform.position),
                        Quaternion.Inverse(owner.transform.rotation) * source.transform.rotation, scale);
                    var renderer = part.GetComponent<MeshRenderer>();
                    var materials = new Material[mesh.subMeshCount];
                    System.Array.Fill(materials, hologramMaterial);
                    renderer.sharedMaterials = materials;
                    parts++;
                }
                entry.Root.transform.rotation = owner.transform.rotation;
            }
            if (parts == 0)
            {
                AddMesh(entry, GetSphere(), hologramMaterial, Vector3.up * 0.9f, Quaternion.identity, new Vector3(0.6f, 1.8f, 0.6f));
            }
        }

        private static bool TryGetMesh(Renderer source, Shown entry, out Mesh mesh, out Vector3 scale)
        {
            mesh = null;
            scale = source.transform.lossyScale;
            if (source is SkinnedMeshRenderer skinned && skinned.sharedMesh != null)
            {
                mesh = new Mesh { name = "Hologram" };
                skinned.BakeMesh(mesh, true); // la pose du moment ; l'échelle de l'objet est gardée à part
                entry.Meshes.Add(mesh);
            }
            else if (source is MeshRenderer && source.TryGetComponent(out MeshFilter filter))
            {
                mesh = filter.sharedMesh;
            }
            return mesh != null;
        }

        private static Unit FindOwner(string ownerName)
        {
            foreach (Unit unit in FindObjectsByType<Unit>())
            {
                if (ownerName.Length > 0 && unit.name == ownerName)
                {
                    return unit;
                }
            }
            return null;
        }

        private void BuildScanner(Shown entry)
        {
            scannerMaterial = GetMaterial(scannerMaterial, ScannerColor);
            AddMesh(entry, GetSphere(), scannerMaterial, Vector3.up * 0.18f, Quaternion.identity, Vector3.one * 0.26f);
            var ring = new GameObject("Ring");
            ring.transform.SetParent(entry.Root.transform, false);
            entry.Ring = ring.AddComponent<LineRenderer>();
            entry.Ring.sharedMaterial = scannerMaterial;
            entry.Ring.useWorldSpace = false;
            entry.Ring.loop = true;
            entry.Ring.positionCount = RingPoints;
            entry.Ring.widthMultiplier = RingWidth;
            entry.Ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (int i = 0; i < RingPoints; i++)
            {
                float angle = i * Mathf.PI * 2f / RingPoints;
                entry.Ring.SetPosition(i, new Vector3(Mathf.Cos(angle), 0.15f, Mathf.Sin(angle)));
            }
        }

        private void Update()
        {
            for (int s = 0; s < shown.Count; s++)
            {
                Shown entry = shown[s];
                for (int i = 0; i < entry.Puffs.Count; i++)
                {
                    float phase = Time.time * 0.6f + i * 1.7f;
                    entry.Puffs[i].localPosition = entry.PuffCenters[i]
                        + new Vector3(Mathf.Sin(phase) * 0.12f, Mathf.Sin(phase * 0.7f) * 0.08f, Mathf.Cos(phase * 0.9f) * 0.12f);
                }
                for (int i = 0; i < entry.Flames.Count; i++)
                {
                    float flicker = 0.75f + 0.35f * Mathf.PerlinNoise(Time.time * 3f, i * 0.37f);
                    Vector3 size = entry.FlameSizes[i];
                    entry.Flames[i].localScale = new Vector3(size.x, size.y * flicker, size.z);
                }
                if (entry.FireLight != null)
                {
                    entry.FireLight.intensity = 2f + 1.5f * Mathf.PerlinNoise(Time.time * 4f, 0.5f);
                }
                if (entry.Ring != null)
                {
                    float pulse = Time.time % PulseDuration / PulseDuration;
                    float size = Mathf.Max(0.05f, pulse * (entry.Device.Radius + 0.5f));
                    entry.Ring.transform.localScale = new Vector3(size, 1f, size);
                    var color = new Color(1f, 1f, 1f, 1f - pulse);
                    entry.Ring.startColor = color;
                    entry.Ring.endColor = color;
                }
            }
        }

        private static Transform AddMesh(Shown entry, Mesh mesh, Material material, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            var part = new GameObject("Part", typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(entry.Root.transform, false);
            part.transform.localPosition = position;
            part.transform.localRotation = rotation;
            part.transform.localScale = scale;
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return part.transform;
        }

        /// <summary>Matériau transparent sans éclairage, toujours présent dans un jeu compilé (le même que le rayon des Asgard).</summary>
        private static Material GetMaterial(Material existing, Color color)
        {
            return existing != null ? existing : new Material(Shader.Find("Sprites/Default")) { name = "FieldDevice", color = color };
        }

        private Mesh GetSphere()
        {
            if (sphere == null)
            {
                sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            }
            return sphere;
        }
    }
}
