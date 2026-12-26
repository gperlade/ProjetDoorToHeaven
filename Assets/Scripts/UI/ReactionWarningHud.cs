using System.Collections.Generic;
using System.Text;
using DoorToHeaven.Combat;
using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Trajet sous surveillance (étape 101), comme dans XCOM 2 : quand le trajet proposé passe devant un ennemi repéré en vigilance, un losange
    /// rouge marque la case où il tirerait, et un texte au-dessus de la souris donne sa chance de toucher. Créé par ObjectiveHud.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ReactionWarningHud : MonoBehaviour
    {
        private const int TextSize = 18;
        private const float PointerGap = 34f;
        private const float OuterSize = 0.42f;
        private const float InnerSize = 0.27f;
        private static readonly Color MarkerColor = new Color(1f, 0.25f, 0.1f, 1f);

        private readonly List<ReactionThreat> threats = new List<ReactionThreat>();
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<int> triangles = new List<int>();
        private ReactionFireController reactions;
        private UnitMoveController moves;
        private UnitSelectionController selection;
        private Text label;
        private Mesh mesh;
        private Material material;
        private MeshRenderer markers;

        /// <summary>Tirs de réaction que le trajet proposé déclencherait.</summary>
        public IReadOnlyList<ReactionThreat> Threats => threats;

        /// <summary>Crée le texte, copie d'un repère existant (même police, même contour), et les marques au sol.</summary>
        public static ReactionWarningHud Create(Text model, ReactionFireController reactionFire, UnitMoveController moveController,
            UnitSelectionController unitSelection)
        {
            Text text = Instantiate(model, model.transform.parent);
            text.name = "ReactionWarning";
            text.transform.SetSiblingIndex(model.transform.GetSiblingIndex()); // sous les panneaux
            text.fontSize = TextSize;
            text.color = Color.white;
            text.raycastTarget = false;
            text.gameObject.SetActive(true);
            text.enabled = false;
            var hud = text.gameObject.AddComponent<ReactionWarningHud>();
            hud.label = text;
            hud.reactions = reactionFire;
            hud.moves = moveController;
            hud.selection = unitSelection;
            hud.CreateMarkers();
            moveController.PreviewChanged += hud.Refresh;
            return hud;
        }

        /// <summary>Texte de l'avertissement : « TIR DE RÉACTION : Jaffa 2 (35 %) », ou « 3 TIRS DE RÉACTION (35, 20 et 10 %) ».</summary>
        public static string Format(IReadOnlyList<ReactionThreat> list)
        {
            if (list.Count == 0)
            {
                return string.Empty;
            }
            var text = new StringBuilder("<color=#FF6A55>");
            if (list.Count == 1)
            {
                text.Append("TIR DE RÉACTION : ").Append(list[0].Shooter.DisplayName).Append(" (").Append(list[0].HitChance);
            }
            else
            {
                text.Append(list.Count).Append(" TIRS DE RÉACTION (");
                for (int i = 0; i < list.Count; i++)
                {
                    text.Append(i == 0 ? string.Empty : i == list.Count - 1 ? " et " : ", ").Append(list[i].HitChance);
                }
            }
            return text.Append(" %)</color>").ToString();
        }

        private void CreateMarkers()
        {
            var cells = FindAnyObjectByType<MovementRangeView>();
            if (cells == null || !cells.TryGetComponent(out MeshRenderer model) || model.sharedMaterial == null)
            {
                return; // le texte suffit
            }
            mesh = new Mesh { name = "ReactionMarkers" };
            mesh.MarkDynamic();
            material = new Material(model.sharedMaterial) { name = "ReactionMarker", color = MarkerColor };
            material.renderQueue = model.sharedMaterial.renderQueue + 1; // par-dessus les cases bleues et jaunes
            var holder = new GameObject("ReactionMarkers");
            holder.AddComponent<MeshFilter>().sharedMesh = mesh;
            markers = holder.AddComponent<MeshRenderer>();
            markers.sharedMaterial = material;
            markers.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            markers.receiveShadows = false;
            markers.enabled = false;
        }

        private void OnDestroy()
        {
            if (moves != null)
            {
                moves.PreviewChanged -= Refresh;
            }
            Destroy(mesh);
            Destroy(material);
        }

        // Le trajet proposé ne change qu'avec la case sous la souris : rien n'est calculé entre-temps.
        private void Refresh()
        {
            threats.Clear();
            Unit soldier = selection != null ? selection.SelectedUnit : null;
            if (soldier != null && soldier.Team == UnitTeam.Player && moves.PreviewPath.Count > 1)
            {
                reactions.CollectThreats(soldier, moves.PreviewPath, threats);
            }
            label.text = Format(threats);
            label.enabled = threats.Count > 0;
            RebuildMarkers();
        }

        private void LateUpdate()
        {
            if (label.enabled && Mouse.current != null)
            {
                Vector2 pointer = Mouse.current.position.ReadValue();
                transform.position = new Vector3(pointer.x, pointer.y + PointerGap, 0f);
            }
        }

        private void RebuildMarkers()
        {
            if (markers == null)
            {
                return;
            }
            markers.enabled = threats.Count > 0;
            if (threats.Count == 0)
            {
                return;
            }
            vertices.Clear();
            triangles.Clear();
            for (int i = 0; i < threats.Count; i++)
            {
                AddDiamond(moves.Grid.GridToWorld(threats[i].Cell) + Vector3.up * (GroundOverlay.MarkerHeight + 0.01f));
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        /// <summary>Losange creux, à plat sur la case.</summary>
        private void AddDiamond(Vector3 center)
        {
            int first = vertices.Count;
            for (int i = 0; i < 4; i++)
            {
                Vector3 corner = Quaternion.Euler(0f, i * 90f, 0f) * Vector3.forward;
                vertices.Add(center + corner * InnerSize);
                vertices.Add(center + corner * OuterSize);
            }
            for (int i = 0; i < 4; i++)
            {
                int a = first + i * 2;
                int b = first + (i + 1) % 4 * 2;
                triangles.Add(a);
                triangles.Add(a + 1);
                triangles.Add(b + 1);
                triangles.Add(a);
                triangles.Add(b + 1);
                triangles.Add(b);
            }
        }
    }
}
