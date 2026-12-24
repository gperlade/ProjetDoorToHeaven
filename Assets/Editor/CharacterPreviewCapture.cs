using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Contrôle d'un modèle de personnage dans Unity (étape 39), sans lancer le jeu :
    /// - vérifie le squelette humanoïde, l'orientation (face à +Z) et la taille ;
    /// - prend des photos du modèle dans les poses des animations du jeu (repos, marche, tir, à couvert, mort),
    ///   à côté d'un modèle de comparaison (le garde), dans une scène vide jamais enregistrée.
    /// Lancement sans fenêtre (Unity fermé) :
    ///   Unity.exe -batchmode -quit -projectPath . -executeMethod DoorToHeaven.EditorTools.CharacterPreviewCapture.CaptureFromCommandLine
    ///     -previewModel Assets/Art/Characters/JaffaWarrior/JaffaWarrior.fbx -previewOutput &lt;dossier hors du projet&gt;
    ///     [-previewCompare Assets/Art/Characters/Guard/Guard.fbx]
    /// </summary>
    public static class CharacterPreviewCapture
    {
        private const string LogPrefix = "[CharacterPreviewCapture] ";
        private const string ControllerPath = "Assets/Art/Characters/Character.controller";
        private const int Width = 900;
        private const int Height = 900;
        private static readonly string[] PoseClips = { "Idle", "Walk", "Run", "Shoot", "CoverIdle", "Hit", "Death" };

        public static void CaptureFromCommandLine()
        {
            string model = GetArgument("-previewModel");
            string output = GetArgument("-previewOutput");
            string compare = GetArgument("-previewCompare");
            if (string.IsNullOrEmpty(model) || string.IsNullOrEmpty(output))
            {
                throw new ArgumentException("Arguments attendus : -previewModel <chemin du FBX> -previewOutput <dossier>.");
            }
            Capture(model, output, compare);
        }

        public static void Capture(string modelPath, string outputFolder, string comparePath = null)
        {
            if (Path.GetFullPath(outputFolder).StartsWith(Path.GetFullPath("Assets")))
            {
                throw new ArgumentException("Le dossier des photos doit être hors du dossier Assets.");
            }
            Directory.CreateDirectory(outputFolder);
            if (!CharacterModelSetup.ConfigureCharacterModel(modelPath))
            {
                throw new InvalidOperationException($"{modelPath} n'est pas un personnage humanoïde utilisable.");
            }
            if (!string.IsNullOrEmpty(comparePath))
            {
                CharacterModelSetup.ConfigureCharacterModel(comparePath);
            }

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); // scène de travail, jamais enregistrée
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.47f, 0.5f);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.3f;
            sun.transform.rotation = Quaternion.Euler(45f, -30f, 0f);

            Animator subject = Spawn(modelPath, Vector3.zero);
            Animator reference = string.IsNullOrEmpty(comparePath) ? null : Spawn(comparePath, new Vector3(-1.1f, 0f, 0f));
            Check(subject, modelPath);

            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.33f, 0.35f, 0.39f);
            camera.fieldOfView = 30f;
            var target = new RenderTexture(Width, Height, 24);
            camera.targetTexture = target;

            string name = Path.GetFileNameWithoutExtension(modelPath);
            Shoot(camera, target, null, subject, reference, Path.Combine(outputFolder, $"{name}_TPose.png"), 20f);
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
            if (controller == null)
            {
                Debug.LogWarning(LogPrefix + $"Contrôleur d'animation {ControllerPath} introuvable : seule la pose en T est photographiée.");
            }
            else
            {
                foreach (string state in PoseClips)
                {
                    float angle = state == "Shoot" ? 60f : 20f;
                    Shoot(camera, target, state, subject, reference, Path.Combine(outputFolder, $"{name}_{state}.png"), angle, controller);
                }
            }
            target.Release();
            Debug.Log(LogPrefix + "Photos enregistrées dans " + Path.GetFullPath(outputFolder));
        }

        private static Animator Spawn(string path, Vector3 position)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var instance = (GameObject)Object.Instantiate(asset, position, Quaternion.identity);
            float height = MeasureHeight(instance);
            if (height > 0.1f)
            {
                instance.transform.localScale = Vector3.one * (1.8f / height); // comme dans le jeu : 1,80 m
            }
            if (!instance.TryGetComponent(out Animator animator))
            {
                animator = instance.AddComponent<Animator>();
            }
            animator.applyRootMotion = false;
            return animator;
        }

        /// <summary>Vérifications écrites dans le journal : squelette, orientation, taille.</summary>
        private static void Check(Animator animator, string path)
        {
            if (animator.avatar == null || !animator.avatar.isHuman)
            {
                Debug.LogError(LogPrefix + $"{path} : pas d'avatar humanoïde.");
                return;
            }
            var missing = new List<string>();
            foreach (HumanBodyBones bone in new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Neck,
                         HumanBodyBones.Head, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
                         HumanBodyBones.RightHand, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes })
            {
                if (animator.GetBoneTransform(bone) == null)
                {
                    missing.Add(bone.ToString());
                }
            }
            Transform foot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            Transform toes = animator.GetBoneTransform(HumanBodyBones.LeftToes);
            Transform leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            string facing = foot != null && toes != null ? (toes.position.z > foot.position.z ? "face à +Z (correct)" : "À L'ENVERS (face à -Z)") : "inconnue";
            string side = leftHand != null ? (leftHand.position.x < 0f ? "main gauche à gauche (correct)" : "GAUCHE ET DROITE INVERSÉES") : "inconnu";
            foreach (Renderer renderer in animator.GetComponentsInChildren<Renderer>())
            {
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material != null)
                    {
                        Color color = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.color;
                        Debug.Log(LogPrefix + $"Matériau {material.name} ({material.shader.name}) : couleur {color}, "
                            + $"métal {(material.HasProperty("_Metallic") ? material.GetFloat("_Metallic") : -1f):0.00}, "
                            + $"lissé {(material.HasProperty("_Smoothness") ? material.GetFloat("_Smoothness") : -1f):0.00}");
                    }
                }
            }
            Debug.Log(LogPrefix + $"{path} : humanoïde valide ; os manquants : {(missing.Count == 0 ? "aucun" : string.Join(", ", missing))} ; "
                + $"orientation {facing} ; côtés : {side} ; hauteur ramenée à {MeasureHeight(animator.gameObject):0.00} m.");
        }

        /// <summary>Photo d'une pose : state = état du contrôleur d'animation du jeu (null : pose en T du fichier).</summary>
        private static void Shoot(Camera camera, RenderTexture target, string state, Animator subject, Animator reference, string file, float angle,
            RuntimeAnimatorController controller = null)
        {
            AnimationClip clip = state != null && controller != null ? FindClip(controller, state) : null;
            if (state != null && clip == null)
            {
                Debug.LogWarning(LogPrefix + $"Animation {state} introuvable dans le contrôleur.");
                return;
            }
            // Pose de l'animation à 40 % (95 % pour la mort, couché), appliquée muscle par muscle au squelette.
            foreach (Animator animator in new[] { subject, reference })
            {
                if (animator == null)
                {
                    continue;
                }
                animator.Rebind();
                if (clip != null)
                {
                    ApplyHumanoidPose(animator, clip, clip.length * (state == "Death" ? 0.95f : 0.4f));
                }
            }

            Vector3 center = new Vector3(reference != null ? -0.55f : 0f, 0.95f, 0f);
            Quaternion orbit = Quaternion.Euler(-12f, angle, 0f); // devant le personnage (qui regarde vers +Z), un peu au-dessus
            camera.transform.position = center + orbit * new Vector3(0f, 0f, 6.2f);
            camera.transform.LookAt(center);

            // Hors du jeu, Unity ne recalcule pas la déformation des maillages animés avant la photo :
            // chaque maillage est figé dans sa pose (copie temporaire), le temps de la prise.
            var baked = new List<GameObject>();
            var hidden = new List<SkinnedMeshRenderer>();
            foreach (Animator animator in new[] { subject, reference })
            {
                if (animator == null)
                {
                    continue;
                }
                int first = baked.Count;
                foreach (SkinnedMeshRenderer skinned in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    var mesh = new Mesh();
                    skinned.BakeMesh(mesh, true);
                    var copy = new GameObject("Baked");
                    copy.transform.SetPositionAndRotation(skinned.transform.position, skinned.transform.rotation);
                    copy.AddComponent<MeshFilter>().sharedMesh = mesh;
                    copy.AddComponent<MeshRenderer>().sharedMaterials = skinned.sharedMaterials;
                    baked.Add(copy);
                    skinned.enabled = false;
                    hidden.Add(skinned);
                }
                // Personnage posé au sol (point le plus bas à y = 0) et centré sur sa place.
                if (baked.Count > first)
                {
                    Bounds bounds = baked[first].GetComponent<MeshRenderer>().bounds;
                    for (int i = first + 1; i < baked.Count; i++)
                    {
                        bounds.Encapsulate(baked[i].GetComponent<MeshRenderer>().bounds);
                    }
                    Vector3 home = animator.transform.position;
                    Vector3 shift = new Vector3(home.x - bounds.center.x, -bounds.min.y, home.z - bounds.center.z);
                    for (int i = first; i < baked.Count; i++)
                    {
                        baked[i].transform.position += shift;
                    }
                }
            }
            camera.Render();
            foreach (GameObject copy in baked)
            {
                Object.DestroyImmediate(copy.GetComponent<MeshFilter>().sharedMesh);
                Object.DestroyImmediate(copy);
            }
            foreach (SkinnedMeshRenderer skinned in hidden)
            {
                skinned.enabled = true;
            }

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            var image = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            image.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(file, image.EncodeToPNG());
            Object.DestroyImmediate(image);
            Debug.Log(LogPrefix + "Photo : " + file);
        }

        /// <summary>
        /// Lit les courbes humanoïdes d'une animation (muscles, position et rotation du corps) à un instant donné
        /// et les applique au squelette (HumanPoseHandler) : fonctionne sans lancer le jeu ni l'Animator.
        /// </summary>
        private static void ApplyHumanoidPose(Animator animator, AnimationClip clip, float time)
        {
            using var handler = new HumanPoseHandler(animator.avatar, animator.transform);
            var pose = new HumanPose();
            handler.GetHumanPose(ref pose);
            string[] muscleNames = HumanTrait.MuscleName;
            Vector3 bodyPosition = pose.bodyPosition;
            Quaternion bodyRotation = pose.bodyRotation;
            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
            {
                if (binding.type != typeof(Animator))
                {
                    continue;
                }
                float value = AnimationUtility.GetEditorCurve(clip, binding).Evaluate(time);
                int muscle = Array.IndexOf(muscleNames, binding.propertyName);
                if (muscle >= 0)
                {
                    pose.muscles[muscle] = value;
                    continue;
                }
                switch (binding.propertyName)
                {
                    case "RootT.y": bodyPosition.y = value; break;
                    case "RootQ.x": bodyRotation.x = value; break;
                    case "RootQ.y": bodyRotation.y = value; break;
                    case "RootQ.z": bodyRotation.z = value; break;
                    case "RootQ.w": bodyRotation.w = value; break;
                }
            }
            pose.bodyPosition = bodyPosition; // reste à sa place au sol : seule la hauteur du bassin suit l'animation
            pose.bodyRotation = bodyRotation.normalized;
            handler.SetHumanPose(ref pose);
        }

        private static AnimationClip FindClip(RuntimeAnimatorController controller, string clipName)
        {
            foreach (AnimationClip clip in controller.animationClips)
            {
                if (clip != null && clip.name == clipName)
                {
                    return clip;
                }
            }
            return null;
        }

        private static float MeasureHeight(GameObject model)
        {
            Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                return 0f;
            }
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }
            return bounds.size.y;
        }

        private static string GetArgument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == name)
                {
                    return args[i + 1];
                }
            }
            return null;
        }
    }
}
