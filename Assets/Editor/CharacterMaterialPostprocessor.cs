using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Aspect des matériaux des personnages construits dans Blender (étape 39, Tools/Blender) :
    /// le nom du matériau se termine par « _M&lt;métal&gt;_S&lt;lissé&gt; » (en %), par exemple « Gold_M100_S70 ».
    /// Le format FBX ne transporte que la couleur : le métal et le lissé sont relus ici, à chaque import,
    /// pour les modèles du dossier Assets/Art/Characters. Les autres matériaux ne sont pas touchés.
    /// </summary>
    internal sealed class CharacterMaterialPostprocessor : AssetPostprocessor
    {
        private const string CharactersFolder = "Assets/Art/Characters/";
        private static readonly Regex AspectPattern = new Regex(@"_M(\d{1,3})_S(\d{1,3})$");

        /// <summary>Après le réglage des matériaux par URP (ordre plus élevé que le sien).</summary>
        public override int GetPostprocessOrder()
        {
            return 1000;
        }

        // Appelé pour chaque matériau d'un modèle importé, après sa création à partir du FBX.
        private void OnPreprocessMaterialDescription(MaterialDescription description, Material material, AnimationClip[] clips)
        {
            string materialName = !string.IsNullOrEmpty(description.materialName) ? description.materialName : material.name;
            if (!assetPath.StartsWith(CharactersFolder) || !TryParseAspect(materialName, out float metallic, out float smoothness))
            {
                return;
            }
            if (material.HasProperty("_Metallic"))
            {
                material.SetFloat("_Metallic", metallic);
            }
            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", smoothness);
            }

        }

        /// <summary>Lit « _M80_S45 » à la fin d'un nom : métal 0,8 et lissé 0,45.</summary>
        internal static bool TryParseAspect(string materialName, out float metallic, out float smoothness)
        {
            metallic = 0f;
            smoothness = 0f;
            Match match = AspectPattern.Match(materialName ?? string.Empty);
            if (!match.Success)
            {
                return false;
            }
            metallic = Mathf.Clamp01(int.Parse(match.Groups[1].Value) / 100f);
            smoothness = Mathf.Clamp01(int.Parse(match.Groups[2].Value) / 100f);
            return true;
        }
    }
}
