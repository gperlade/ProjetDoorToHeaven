using System.Collections.Generic;
using DoorToHeaven.Units;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Outil d'éditeur : modèles 3D des personnages (fichiers Mixamo déposés dans Assets/Art/Characters).
    /// - Réglages d'import : squelette humanoïde (les animations sont partagées entre soldats et gardes),
    ///   boucle sur les animations continues, position et rotation de la racine "figées dans la pose"
    ///   (c'est UnitMovement qui déplace le personnage, pas l'animation).
    /// - Animator Controller commun, créé s'il n'existe pas (un fichier existant, peut-être retouché, est gardé).
    /// - Pose du modèle dans un prefab : la capsule n'est plus affichée, mais son collider reste pour le clic.
    /// </summary>
    internal static class CharacterModelSetup
    {
        private const string LogPrefix = "[CharacterModelSetup] ";
        private const string CharactersFolder = "Assets/Art/Characters";
        private const string AnimationsFolder = CharactersFolder + "/Animations";
        private const string ControllerPath = CharactersFolder + "/Character.controller";
        private const string ModelChildName = "Model";
        private const string BodyChildName = "Body";
        private const float CharacterHeight = 1.8f;

        /// <summary>Marque posée sur les fichiers déjà réglés : ils ne sont pas réimportés à chaque construction.</summary>
        private const string ImportMarker = "DoorToHeaven.Character.v1";

        public const string SoldierModelPath = CharactersFolder + "/Soldier/Soldier.fbx";
        public const string GuardModelPath = CharactersFolder + "/Guard/Guard.fbx";

        private static readonly string[] LoopingClips = { "Idle", "CoverIdle", "Walk", "Run" };
        private static readonly string[] OneShotClips = { "Shoot", "Hit", UnitAnimator.DeathClipName };

        /// <summary>Règle l'import des modèles et des animations (une seule fois par fichier).</summary>
        public static void ConfigureImports()
        {
            ConfigureModel(SoldierModelPath);
            ConfigureModel(GuardModelPath);
            foreach (string clip in LoopingClips)
            {
                ConfigureAnimation(clip, true);
            }
            foreach (string clip in OneShotClips)
            {
                ConfigureAnimation(clip, false);
            }
        }

        /// <summary>Animator Controller commun aux soldats et aux gardes (null si une animation manque).</summary>
        public static RuntimeAnimatorController GetOrCreateController()
        {
            var existing = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
            if (existing != null)
            {
                return existing;
            }

            var clips = new Dictionary<string, AnimationClip>();
            foreach (string name in LoopingClips)
            {
                clips[name] = LoadClip(name);
            }
            foreach (string name in OneShotClips)
            {
                clips[name] = LoadClip(name);
            }
            foreach (KeyValuePair<string, AnimationClip> pair in clips)
            {
                if (pair.Value == null)
                {
                    Debug.LogWarning(LogPrefix + $"Animation \"{pair.Key}\" introuvable dans {AnimationsFolder} : personnages laissés en capsule.");
                    return null;
                }
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter(UnitAnimator.MoveStateParameter, AnimatorControllerParameterType.Int);
            controller.AddParameter(UnitAnimator.ShootTrigger, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(UnitAnimator.HitTrigger, AnimatorControllerParameterType.Trigger);
            controller.AddParameter(UnitAnimator.DieTrigger, AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine machine = controller.layers[0].stateMachine;

            // Postures de déplacement : on passe de l'une à l'autre selon MoveState (voir UnitMoveState).
            var locomotion = new Dictionary<UnitMoveState, AnimatorState>
            {
                [UnitMoveState.Idle] = machine.AddState("Idle", new Vector3(300f, 0f)),
                [UnitMoveState.CoverIdle] = machine.AddState("CoverIdle", new Vector3(300f, 120f)),
                [UnitMoveState.Walk] = machine.AddState("Walk", new Vector3(560f, 0f)),
                [UnitMoveState.Run] = machine.AddState("Run", new Vector3(560f, 120f))
            };
            foreach (KeyValuePair<UnitMoveState, AnimatorState> pair in locomotion)
            {
                pair.Value.motion = clips[pair.Value.name];
            }
            machine.defaultState = locomotion[UnitMoveState.Idle];

            foreach (KeyValuePair<UnitMoveState, AnimatorState> from in locomotion)
            {
                foreach (KeyValuePair<UnitMoveState, AnimatorState> to in locomotion)
                {
                    if (from.Key == to.Key)
                    {
                        continue;
                    }
                    AnimatorStateTransition transition = from.Value.AddTransition(to.Value);
                    transition.hasExitTime = false;
                    transition.duration = 0.2f;
                    transition.AddCondition(AnimatorConditionMode.Equals, (int)to.Key, UnitAnimator.MoveStateParameter);
                }
            }

            // Mort : prioritaire, depuis n'importe quel état, et sans retour.
            AnimatorState death = machine.AddState(UnitAnimator.DeathClipName, new Vector3(40f, 300f));
            death.motion = clips[UnitAnimator.DeathClipName];
            AnimatorStateTransition toDeath = machine.AddAnyStateTransition(death);
            toDeath.AddCondition(AnimatorConditionMode.If, 0f, UnitAnimator.DieTrigger);
            toDeath.canTransitionToSelf = false;
            toDeath.duration = 0.1f;

            // Tir et blessure : jouées une fois, puis retour à la posture debout (qui repasse accroupie si besoin).
            AddOneShot(machine, "Shoot", clips["Shoot"], UnitAnimator.ShootTrigger, locomotion[UnitMoveState.Idle], new Vector3(300f, 300f));
            AddOneShot(machine, "Hit", clips["Hit"], UnitAnimator.HitTrigger, locomotion[UnitMoveState.Idle], new Vector3(560f, 300f));

            AssetDatabase.SaveAssets();
            Debug.Log(LogPrefix + "Animator Controller créé : " + ControllerPath);
            return controller;
        }

        /// <summary>
        /// Vrai si le prefab n'a plus rien à recevoir : il a déjà son modèle, ou il n'y a pas de modèle à poser
        /// (fichier ou animations manquants : la capsule reste).
        /// </summary>
        public static bool HasModelOrNone(GameObject prefab, string modelPath, RuntimeAnimatorController controller)
        {
            return controller == null || AssetDatabase.LoadAssetAtPath<GameObject>(modelPath) == null
                || (prefab.transform.Find(ModelChildName) != null && prefab.GetComponent<UnitAnimator>() != null);
        }

        /// <summary>
        /// Pose le modèle dans un personnage (prefab en cours de modification) : modèle de 1,80 m animé,
        /// capsule invisible mais toujours cliquable, plus de teinte de couleur (tenue réaliste).
        /// </summary>
        public static void AttachModel(GameObject root, string modelPath, RuntimeAnimatorController controller)
        {
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (controller == null || modelAsset == null)
            {
                if (modelAsset == null)
                {
                    Debug.LogWarning(LogPrefix + $"Modèle {modelPath} introuvable : {root.name} garde sa capsule.");
                }
                return;
            }

            if (root.transform.Find(ModelChildName) == null)
            {
                var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, root.transform);
                model.name = ModelChildName;
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = Quaternion.identity;
                model.transform.localScale = Vector3.one;

                float height = MeasureHeight(model);
                if (height > 0.1f && height < 100f)
                {
                    model.transform.localScale = Vector3.one * (CharacterHeight / height);
                }
                Debug.Log(LogPrefix + $"{root.name} : modèle {modelPath} posé (hauteur d'origine {height:0.00} m, ramenée à {CharacterHeight} m).");

                Animator animator = model.GetComponent<Animator>();
                if (animator == null)
                {
                    animator = model.AddComponent<Animator>();
                }
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

                foreach (Transform child in model.GetComponentsInChildren<Transform>(true))
                {
                    child.gameObject.layer = root.layer;
                }
            }

            // La capsule devient invisible : seul son collider reste, pour cliquer sur le personnage.
            Transform body = root.transform.Find(BodyChildName);
            if (body != null)
            {
                if (body.TryGetComponent(out MeshRenderer bodyRenderer))
                {
                    Object.DestroyImmediate(bodyRenderer, true);
                }
                if (body.TryGetComponent(out MeshFilter bodyFilter))
                {
                    Object.DestroyImmediate(bodyFilter, true);
                }
            }

            if (root.TryGetComponent(out Unit unit))
            {
                unit.SetBodyTint(false);
            }
            if (!root.TryGetComponent(out UnitAnimator _))
            {
                root.AddComponent<UnitAnimator>();
            }
        }

        /// <summary>
        /// Règle l'import d'un modèle de personnage (squelette humanoïde, une seule fois par fichier) et vérifie que
        /// Unity le reconnaît bien comme humanoïde (sinon les animations ne peuvent pas lui être appliquées).
        /// Retourne vrai si le modèle est utilisable.
        /// </summary>
        public static bool ConfigureCharacterModel(string path)
        {
            ConfigureModel(path);
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is Avatar avatar)
                {
                    if (avatar.isValid && avatar.isHuman)
                    {
                        return true;
                    }
                    Debug.LogError(LogPrefix + $"{path} : squelette non reconnu comme humanoïde (avatar invalide). "
                        + "Vérifiez les noms des os (Hips, Spine, LeftArm…) et la pose en T.");
                    return false;
                }
            }
            Debug.LogError(LogPrefix + $"{path} : aucun avatar créé à l'import.");
            return false;
        }

        private static void ConfigureModel(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer))
            {
                Debug.LogWarning(LogPrefix + $"Modèle {path} introuvable.");
                return;
            }
            if (importer.userData != ImportMarker)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = false; // les animations viennent des fichiers du dossier Animations
                importer.userData = ImportMarker;
                importer.SaveAndReimport();
                Debug.Log(LogPrefix + "Import réglé (humanoïde) : " + path);
            }
            ExtractTextures(importer, path);
        }

        /// <summary>
        /// Les textures Mixamo sont intégrées au FBX, mais Unity ne les relie pas seules aux matériaux URP :
        /// elles sont extraites une fois dans un dossier Textures voisin, puis le modèle est réimporté
        /// (Unity retrouve alors les images par leur nom). Un dossier Textures existant est gardé tel quel.
        /// </summary>
        private static void ExtractTextures(ModelImporter importer, string modelPath)
        {
            string folder = System.IO.Path.GetDirectoryName(modelPath).Replace('\\', '/') + "/Textures";
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            AssetDatabase.CreateFolder(System.IO.Path.GetDirectoryName(folder).Replace('\\', '/'), "Textures");
            if (!importer.ExtractTextures(folder) || AssetDatabase.FindAssets("t:Texture2D", new[] { folder }).Length == 0)
            {
                // Modèle sans texture intégrée (personnages construits dans Blender, étape 39) : ses matériaux ont
                // leurs couleurs. Le dossier vide, créé juste avant, est retiré.
                AssetDatabase.DeleteAsset(folder);
                Debug.Log(LogPrefix + $"{modelPath} : pas de texture intégrée, couleurs des matériaux utilisées.");
                return;
            }
            AssetDatabase.Refresh();

            // Les cartes de relief (normal maps) doivent être déclarées comme telles, sinon l'éclairage est faux.
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { folder }))
            {
                string texturePath = AssetDatabase.GUIDToAssetPath(guid);
                if (texturePath.Contains("_Normal") && AssetImporter.GetAtPath(texturePath) is TextureImporter textureImporter
                    && textureImporter.textureType != TextureImporterType.NormalMap)
                {
                    textureImporter.textureType = TextureImporterType.NormalMap;
                    textureImporter.SaveAndReimport();
                }
            }

            importer.SaveAndReimport();
            Debug.Log(LogPrefix + $"Textures extraites dans {folder}.");
        }

        private static void ConfigureAnimation(string clipName, bool loop)
        {
            string path = AnimationsFolder + "/" + clipName + ".fbx";
            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer))
            {
                Debug.LogWarning(LogPrefix + $"Animation {path} introuvable.");
                return;
            }
            if (importer.userData == ImportMarker)
            {
                return;
            }

            // 1) Squelette humanoïde : réimport nécessaire avant de lire les prises (takes) du fichier.
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.SaveAndReimport();

            // 2) Une seule prise, renommée comme le fichier, racine figée dans la pose.
            ModelImporterClipAnimation[] defaults = importer.defaultClipAnimations;
            if (defaults == null || defaults.Length == 0)
            {
                Debug.LogWarning(LogPrefix + $"Aucune animation dans {path}.");
                return;
            }

            ModelImporterClipAnimation clip = defaults[0];
            clip.name = clipName;
            clip.loopTime = loop;
            clip.lockRootRotation = true;
            clip.keepOriginalOrientation = true;
            clip.lockRootHeightY = true;
            clip.keepOriginalPositionY = true;
            clip.lockRootPositionXZ = true;
            clip.keepOriginalPositionXZ = true;
            importer.clipAnimations = new[] { clip };
            importer.userData = ImportMarker;
            importer.SaveAndReimport();
            Debug.Log(LogPrefix + $"Animation réglée : {clipName} ({(loop ? "en boucle" : "une fois")}).");
        }

        private static AnimationClip LoadClip(string clipName)
        {
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(AnimationsFolder + "/" + clipName + ".fbx"))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    return clip;
                }
            }
            return null;
        }

        private static void AddOneShot(AnimatorStateMachine machine, string name, AnimationClip clip, string trigger,
            AnimatorState returnState, Vector3 position)
        {
            AnimatorState state = machine.AddState(name, position);
            state.motion = clip;

            AnimatorStateTransition enter = machine.AddAnyStateTransition(state);
            enter.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            enter.canTransitionToSelf = false;
            enter.duration = 0.1f;

            AnimatorStateTransition back = state.AddTransition(returnState);
            back.hasExitTime = true;
            back.exitTime = 0.9f;
            back.duration = 0.15f;
        }

        /// <summary>Hauteur du modèle tel qu'importé (boîte englobante de ses rendus).</summary>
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
    }
}
