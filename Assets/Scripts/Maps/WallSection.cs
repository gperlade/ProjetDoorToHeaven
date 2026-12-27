using System.Collections.Generic;
using DoorToHeaven.Grid;
using UnityEngine;
using UnityEngine.Rendering;

namespace DoorToHeaven.Maps
{
    /// <summary>
    /// Morceau de mur qui peut s'abaisser quand il gêne la vue (étape 78) : il ne reste que son pied et son ombre.
    /// Affichage seulement : ses colliders ne bougent pas, donc la couverture, les lignes de vue et les passages non plus.
    /// Posé par StructureBuilder ; WallVisibilityController décide.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WallSection : MonoBehaviour, IFloorPart
    {
        private static readonly List<WallSection> activeWalls = new List<WallSection>();

        private Renderer[] renderers;
        private GameObject stub;
        private Transform stubParent;
        private Material stubMaterial;
        private Vector3 stubSize;
        private Vector3 stubCenter;

        /// <summary>Murs présents dans la scène.</summary>
        public static IReadOnlyList<WallSection> ActiveWalls => activeWalls;

        /// <summary>Numéro du bâtiment dans le plan (−1 : mur isolé).</summary>
        public int Building { get; private set; } = -1;

        /// <summary>Vrai pour une cloison : une pièce du même bâtiment de chaque côté.</summary>
        public bool IsInner { get; private set; }

        /// <summary>Vers l'extérieur du bâtiment (horizontal), ou d'un côté quelconque pour une cloison.</summary>
        public Vector3 Outward { get; private set; }

        /// <summary>Hauteur du mur, en mètres.</summary>
        public float Height { get; private set; }

        /// <summary>Poteau d'angle : les murs qui s'y rencontrent. Il s'abaisse quand ils sont tous abaissés. Null pour un mur.</summary>
        public IReadOnlyList<WallSection> Neighbours { get; private set; }

        public bool IsCut { get; private set; }

        /// <summary>Mur de l'étage d'un bâtiment (étape 146).</summary>
        public bool IsUpper { get; private set; }

        /// <summary>Tout l'étage est effacé, ce mur avec : il ne reste même pas son pied.</summary>
        public bool IsFloorHidden { get; private set; }

        /// <summary>Réglages d'un mur, posés par StructureBuilder.</summary>
        public void Configure(int building, bool isInner, Vector3 outward, float height, bool isUpper = false)
        {
            IsUpper = isUpper;
            Building = building;
            IsInner = isInner;
            Outward = outward;
            Height = height;
        }

        /// <summary>Réglages d'un poteau d'angle.</summary>
        public void ConfigurePost(int building, float height, IReadOnlyList<WallSection> walls, bool isUpper = false)
        {
            IsUpper = isUpper;
            Building = building;
            Height = height;
            Neighbours = walls;
        }

        /// <summary>Ce qui reste du mur quand il est abaissé : une boîte basse, créée la première fois. Sans appel, il ne reste rien.</summary>
        public void ConfigureStub(Transform parent, Vector3 size, Vector3 localCenter, Material material)
        {
            stubParent = parent;
            stubSize = size;
            stubCenter = localCenter;
            stubMaterial = material;
        }

        /// <summary>Abaisse le mur ou le remet debout. Retourne vrai s'il a changé.</summary>
        public bool SetCut(bool cut)
        {
            if (cut == IsCut)
            {
                return false;
            }
            IsCut = cut;
            Apply();
            return true;
        }

        /// <summary>Étape 146 : l'étage entier s'efface ou revient (RoofSection) ; ce mur retrouve alors l'état choisi par SetCut.</summary>
        public void SetFloorHidden(bool hidden)
        {
            if (hidden != IsFloorHidden)
            {
                IsFloorHidden = hidden;
                Apply();
            }
        }

        private void Apply()
        {
            if (renderers == null)
            {
                renderers = GetComponentsInChildren<Renderer>(true);
            }
            foreach (Renderer part in renderers)
            {
                if (part != null)
                {
                    part.shadowCastingMode = IsCut || IsFloorHidden ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
                }
            }
            bool showsStub = IsCut && !IsFloorHidden;
            if (showsStub && stub == null && stubParent != null)
            {
                CreateStub();
            }
            if (stub != null)
            {
                stub.SetActive(showsStub);
            }
        }

        private void CreateStub()
        {
            stub = new GameObject("Stub") { layer = gameObject.layer };
            stub.transform.SetParent(stubParent, false);
            stub.transform.localPosition = stubCenter;
            stub.AddComponent<MeshFilter>().sharedMesh = StructureMeshes.Box(stubSize, Vector3.zero, stub.transform.localToWorldMatrix);
            var stubRenderer = stub.AddComponent<MeshRenderer>();
            stubRenderer.sharedMaterial = stubMaterial;
            stubRenderer.shadowCastingMode = ShadowCastingMode.Off; // l'ombre est celle du mur entier
        }

        private void OnEnable()
        {
            activeWalls.Add(this);
        }

        private void OnDisable()
        {
            activeWalls.Remove(this);
        }
    }
}
