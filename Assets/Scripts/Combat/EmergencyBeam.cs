using System;
using System.Collections;
using System.Collections.Generic;
using DoorToHeaven.Units;
using UnityEngine;

namespace DoorToHeaven.Combat
{
    /// <summary>
    /// Téléportation d'urgence des Asgard (étape 83), ajoutée à la mission par MissionMapBuilder quand l'alliance le permet. Une seule fois
    /// par mission, un soldat à terre qui allait mourir est ramené à l'infirmerie : il quitte la carte, vivant et gravement blessé.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EmergencyBeam : MonoBehaviour
    {
        private const string LogPrefix = "[EmergencyBeam] ";
        private const float BeamHeight = 40f;
        private const float BeamWidth = 1.5f;
        private const float BeamDuration = 1.4f;

        private readonly HashSet<Unit> excluded = new HashSet<Unit>();
        private LineRenderer beam;
        private Material beamMaterial;

        /// <summary>Un soldat vient d'être ramené.</summary>
        public static event Action<Unit> Used;

        /// <summary>Les gardes de la base sont déjà chez eux, et une machine se remplace : le rayon est gardé pour l'équipe.</summary>
        public void Exclude(IEnumerable<Unit> units) => excluded.UnionWith(units);

        /// <summary>Déjà utilisé pendant cette mission (relu sur les personnages : rien de plus à sauvegarder).</summary>
        public static bool IsSpent()
        {
            foreach (Unit unit in FindObjectsByType<Unit>(FindObjectsInactive.Include))
            {
                if (unit.IsBeamedHome)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Ramène ce soldat à terre. Retourne false si le rayon a déjà servi, ou s'il n'est pas pour lui.</summary>
        public bool TryUse(Unit unit)
        {
            if (unit == null || unit.IsVehicle || excluded.Contains(unit) || IsSpent())
            {
                return false;
            }
            Vector3 position = unit.transform.position;
            if (!unit.BeamHome())
            {
                return false;
            }
            Debug.Log(LogPrefix + $"{unit.DisplayName} est ramené à l'infirmerie par les Asgard.", this);
            StartCoroutine(PlayBeam(position));
            Used?.Invoke(unit);
            return true;
        }

        /// <summary>Colonne de lumière blanche qui s'efface.</summary>
        private IEnumerator PlayBeam(Vector3 position)
        {
            var root = new GameObject("AsgardBeam");
            root.transform.SetParent(transform, false);
            beam = root.AddComponent<LineRenderer>();
            beamMaterial = new Material(Shader.Find("Sprites/Default")) { name = "AsgardBeam" };
            beam.sharedMaterial = beamMaterial;
            beam.positionCount = 2;
            beam.SetPosition(0, position);
            beam.SetPosition(1, position + Vector3.up * BeamHeight);
            beam.widthMultiplier = BeamWidth;
            beam.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            for (float time = 0f; time < BeamDuration; time += Time.deltaTime)
            {
                var color = new Color(0.85f, 0.95f, 1f, 1f - time / BeamDuration);
                beam.startColor = color;
                beam.endColor = color;
                yield return null;
            }
            Destroy(root);
            Destroy(beamMaterial);
        }

        private void OnDestroy()
        {
            if (beamMaterial != null)
            {
                Destroy(beamMaterial);
            }
        }
    }
}
