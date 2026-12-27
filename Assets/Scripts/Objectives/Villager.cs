using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Objectives
{
    /// <summary>Ce qu'un villageois est devenu. Sauvegardé : ne pas renuméroter.</summary>
    public enum VillagerState
    {
        /// <summary>Encore sur la carte, à atteindre.</summary>
        Waiting = 0,
        /// <summary>Atteint par un soldat : il court vers la porte.</summary>
        Saved = 1,
        /// <summary>Emmené par l'ennemi, ou tué par une explosion.</summary>
        Lost = 2,
        /// <summary>C'était un Goa'uld (étape 112) : l'ennemi démasqué a pris sa place.</summary>
        Unmasked = 3
    }

    /// <summary>
    /// Habitant d'un village attaqué (étape 105) : il occupe sa case et ne bouge pas tant qu'un soldat ne vient pas le chercher. Ce n'est pas un
    /// personnage du combat (ni points de vie, ni tour de jeu). Sa silhouette est provisoire : le modèle du soldat, d'une autre couleur.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Villager : MonoBehaviour, IGridOccupant
    {
        private const float RunSpeed = 6.5f;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MetallicMapId = Shader.PropertyToID("_MetallicGlossMap");
        private static readonly int MoveStateId = Animator.StringToHash(UnitAnimator.MoveStateParameter);
        /// <summary>Vêtements de couleurs différentes : terre, sable, bleu délavé, vert olive.</summary>
        private static readonly Color[] ClothColors =
            { new Color(0.62f, 0.42f, 0.26f), new Color(0.82f, 0.70f, 0.48f), new Color(0.42f, 0.52f, 0.66f), new Color(0.52f, 0.56f, 0.34f) };

        private Animator animator;
        private GameObject body;

        public GridPosition Cell { get; private set; }
        public VillagerState State { get; private set; }
        public string OccupantName => "Villageois";

        /// <summary>Goa'uld caché dans ce corps (étape 112) : un ennemi en réserve ; null pour un vrai villageois.</summary>
        public Unit Infiltrator { get; internal set; }

        /// <summary>Un porteur de symbiote ou une balise l'a repéré : le joueur sait qu'il ment.</summary>
        public bool IsSuspected { get; internal set; }

        /// <summary>Faux tant qu'il reste caché (étape 149) : le joueur ne le voit pas.</summary>
        public bool IsShown { get; private set; } = true;

        /// <summary>Encore là, et personne ne sait qu'il ment (ou il ne ment pas).</summary>
        public bool LooksInnocent => State == VillagerState.Waiting && !IsSuspected;

        /// <summary>model : le modèle des soldats (null : silhouette simple).</summary>
        public static Villager Create(Transform parent, int index, Vector3 position, GridPosition cell, Animator model)
        {
            var root = new GameObject("Villager_" + (index + 1));
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 137f * index, 0f));
            var villager = root.AddComponent<Villager>();
            villager.Cell = cell;
            villager.CreateBody(model, ClothColors[index % ClothColors.Length]);
            return villager;
        }

        /// <summary>Le montre, ou le cache au joueur (étape 149).</summary>
        public void SetShown(bool shown)
        {
            IsShown = shown;
            if (body != null)
            {
                body.SetActive(shown);
            }
        }

        /// <summary>Il prend sa place sur la grille (une fois qu'elle est prête).</summary>
        public void Occupy(TacticalGrid grid)
        {
            if (State == VillagerState.Waiting)
            {
                grid?.SetOccupant(Cell, this);
            }
        }

        /// <summary>Il quitte la carte. path : la course vers la porte (null : il disparaît aussitôt).</summary>
        public void Leave(TacticalGrid grid, VillagerState state, IReadOnlyList<Vector3> path)
        {
            State = state;
            grid?.ClearOccupant(Cell, this);
            if (path != null && path.Count > 0 && isActiveAndEnabled)
            {
                StartCoroutine(RunAway(new List<Vector3>(path)));
                return;
            }
            gameObject.SetActive(false);
        }

        private IEnumerator RunAway(List<Vector3> path)
        {
            if (animator != null)
            {
                animator.SetInteger(MoveStateId, (int)UnitMoveState.Run);
            }
            foreach (Vector3 point in path)
            {
                Vector3 direction = point - transform.position;
                direction.y = 0f;
                if (direction.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.LookRotation(direction);
                }
                while ((transform.position - point).sqrMagnitude > 0.001f)
                {
                    transform.position = Vector3.MoveTowards(transform.position, point, RunSpeed * Time.deltaTime);
                    yield return null;
                }
            }
            gameObject.SetActive(false);
        }

        private void CreateBody(Animator model, Color cloth)
        {
            if (model != null)
            {
                animator = Instantiate(model, transform);
                body = animator.gameObject;
                animator.gameObject.SetActive(true);
                animator.applyRootMotion = false;
            }
            else
            {
                body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                DestroyImmediate(body.GetComponent<Collider>()); // sinon la grille y verrait un obstacle
                body.transform.SetParent(transform, false);
                body.transform.localPosition = Vector3.up * 0.85f;
                body.transform.localScale = new Vector3(0.5f, 0.85f, 0.5f);
            }
            var paint = new MaterialPropertyBlock();
            foreach (Renderer part in GetComponentsInChildren<Renderer>(true))
            {
                if (model != null && part is MeshRenderer)
                {
                    part.enabled = false; // l'arme du soldat
                    continue;
                }
                // Une couleur unie, sans le camouflage : on ne le confond pas avec un soldat.
                paint.SetColor(BaseColorId, cloth);
                paint.SetTexture(BaseMapId, Texture2D.whiteTexture);
                paint.SetTexture(MetallicMapId, Texture2D.blackTexture);
                part.SetPropertyBlock(paint);
            }
        }
    }
}
