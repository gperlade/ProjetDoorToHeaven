using DoorToHeaven.Core;
using DoorToHeaven.Grid;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DoorToHeaven.CameraSystem
{
    /// <summary>
    /// Caméra tactique libre, placée sur le pivot "CameraRig".
    ///
    /// Le pivot est le point visé au sol : c'est lui qui se déplace (ZQSD, clic molette)
    /// et qui tourne (A / E, par paliers de 90°). La caméra, en enfant, se place en recul
    /// à une distance réglée par la molette, avec une inclinaison qui dépend du zoom.
    ///
    /// Si un GridManager est présent, le pivot reste dans les limites de la grille
    /// et suit en douceur la hauteur du relief.
    ///
    /// Vitesses, rotation inversée et défilement au bord de l'écran : menu des options (GameOptions, étape 44).
    ///
    /// Touches : carte d'actions "Camera" du fichier Assets/InputSystem_Actions.inputactions.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CameraController : MonoBehaviour
    {
        private const string LogPrefix = "[CameraController] ";
        private const string ActionMapName = "Camera";
        private const float FocusArrivalDistance = 0.01f;
        private const float ScrollDeadZone = 0.01f;
        /// <summary>Largeur du bord de l'écran qui fait avancer la caméra (option), en pixels.</summary>
        private const float EdgePixels = 6f;

        [Header("Références")]
        [Tooltip("Caméra placée en enfant de ce pivot. Si vide, la première caméra enfant est utilisée.")]
        [SerializeField] private Camera targetCamera;
        [Tooltip("Grille utilisée pour les limites de la carte et le suivi du relief. Optionnel.")]
        [SerializeField] private GridManager gridManager;
        [Tooltip("Sans grille tactique (base) : zone où la caméra peut se déplacer, et hauteur du sol.")]
        [SerializeField] private bool useFixedArea;
        [SerializeField] private Rect fixedArea = new Rect(0f, 0f, 30f, 30f);
        [SerializeField] private float fixedAreaHeight;

        [Header("Déplacement")]
        [Tooltip("Vitesse au clavier, en mètres par seconde, à la distance de zoom de départ. Plus rapide de loin, plus lente de près.")]
        [SerializeField, Min(0.1f)] private float moveSpeed = 10f;
        [Tooltip("Sensibilité du glissement au clic molette.")]
        [SerializeField, Min(0f)] private float panSensitivity = 0.0011f;
        [Tooltip("Durée approximative d'un recentrage (FocusOn), en secondes.")]
        [SerializeField, Min(0.01f)] private float focusSmoothTime = 0.3f;

        [Header("Zoom")]
        [SerializeField, Min(1f)] private float minDistance = 6f;
        [SerializeField, Min(1f)] private float maxDistance = 28f;
        [SerializeField, Min(1f)] private float startDistance = 16f;
        [Tooltip("Distance gagnée ou perdue par cran de molette, en mètres.")]
        [SerializeField, Min(0.1f)] private float zoomStep = 2.5f;
        [SerializeField, Min(0.01f)] private float zoomSmoothTime = 0.15f;

        [Header("Inclinaison")]
        [Tooltip("Inclinaison vers le bas quand la caméra est au plus près.")]
        [SerializeField, Range(10f, 89f)] private float pitchNear = 45f;
        [Tooltip("Inclinaison vers le bas quand la caméra est au plus loin.")]
        [SerializeField, Range(10f, 89f)] private float pitchFar = 60f;

        [Header("Rotation")]
        [SerializeField, Range(1f, 180f)] private float rotationStep = 90f;
        [SerializeField, Min(0.01f)] private float rotationSmoothTime = 0.25f;
        [Tooltip("Inverse le sens de rotation des touches A et E.")]
        [SerializeField] private bool invertRotation;

        [Header("Relief")]
        [Tooltip("Durée approximative du suivi de la hauteur du relief, en secondes.")]
        [SerializeField, Min(0.01f)] private float heightSmoothTime = 0.3f;

        // Actions de la carte "Camera"
        private InputAction moveAction;
        private InputAction rotateLeftAction;
        private InputAction rotateRightAction;
        private InputAction zoomAction;
        private InputAction panAction;
        private InputAction panDeltaAction;

        // État courant (valeurs lissées) et cibles
        private Vector3 focusPoint;      // position horizontale du pivot (y ignoré)
        private float currentHeight;
        private float heightVelocity;
        private float currentYaw;        // non borné : 450° est valide, le sens de rotation reste ainsi toujours correct
        private float targetYaw;
        private float yawVelocity;
        private float currentDistance;
        private float targetDistance;
        private float distanceVelocity;
        private bool isFocusing;
        private bool isPanning;          // glissement au clic molette, commencé hors de l'interface
        private Vector3 focusTarget;
        private Vector3 focusVelocity;

        // Plan de la caméra d'action (étape 110)
        /// <summary>Durée du retour à la vue tactique, en secondes.</summary>
        private const float ShotReturnTime = 0.35f;
        private bool isShotPlaying;
        private float shotWeight;        // 1 : le plan ; 0 : la vue tactique
        private Vector3 shotPosition;
        private Quaternion shotRotation;
        private float shotFieldOfView;
        private float tacticalFieldOfView;

        /// <summary>Réglages appliqués par les outils d'éditeur (construction automatique des scènes).</summary>
        public void Configure(Camera cameraToControl, GridManager grid)
        {
            targetCamera = cameraToControl;
            gridManager = grid;
        }

        /// <summary>
        /// Base (pas de grille tactique) : la caméra reste dans cette zone, à cette hauteur de sol.
        /// Changer la hauteur (autre étage) déplace la caméra en douceur.
        /// </summary>
        public void SetFixedArea(Rect area, float groundHeight)
        {
            useFixedArea = true;
            fixedArea = area;
            fixedAreaHeight = groundHeight;
        }

        /// <summary>Réglages des distances de zoom (outils d'éditeur : la base est plus grande qu'une carte de combat).</summary>
        public void ConfigureDistances(float minimum, float maximum, float start)
        {
            minDistance = Mathf.Max(1f, minimum);
            maxDistance = Mathf.Max(minDistance, maximum);
            startDistance = Mathf.Clamp(start, minDistance, maxDistance);
        }

        /// <summary>
        /// Recentre la vue en douceur sur une position de la scène (utilisé plus tard à la sélection d'un soldat).
        /// </summary>
        public void FocusOn(Vector3 worldPosition)
        {
            focusTarget = ClampToGrid(new Vector3(worldPosition.x, 0f, worldPosition.z));
            focusVelocity = Vector3.zero;
            isFocusing = true;
        }

        /// <summary>
        /// Recentre la vue et la fait pivoter pour regarder dans une direction (par exemple du tireur vers sa cible).
        /// L'angle reste un multiple du pas de rotation des touches A et E, et le pivot prend le chemin le plus court.
        /// </summary>
        public void FocusOn(Vector3 worldPosition, Vector3 lookDirection)
        {
            FocusOn(worldPosition);
            targetYaw = GetClosestFacingYaw(targetYaw, lookDirection, rotationStep);
        }

        /// <summary>
        /// Montre un plan (caméra d'action, étape 110) : la caméra y passe d'un coup. La vue tactique continue d'avancer sans être montrée ;
        /// EndShot y revient en douceur.
        /// </summary>
        public void BeginShot(Vector3 position, Quaternion rotation, float fieldOfView)
        {
            if (shotWeight <= 0f)
            {
                tacticalFieldOfView = targetCamera.fieldOfView;
            }
            shotPosition = position;
            shotRotation = rotation;
            shotFieldOfView = fieldOfView;
            isShotPlaying = true;
            shotWeight = 1f;
        }

        public void EndShot()
        {
            isShotPlaying = false;
        }

        /// <summary>
        /// Angle (en degrés) proche de currentYaw, multiple de step, qui regarde au mieux vers direction.
        /// Rend currentYaw inchangé si la direction est nulle.
        /// </summary>
        public static float GetClosestFacingYaw(float currentYaw, Vector3 direction, float step)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f || step <= 0f)
            {
                return currentYaw;
            }

            float wantedYaw = Mathf.Round(Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg / step) * step;
            // Même angle, mais à moins d'un demi-tour de l'angle actuel (l'angle n'est pas borné).
            return currentYaw + Mathf.DeltaAngle(currentYaw, wantedYaw);
        }

        /// <summary>
        /// Place immédiatement le pivot et la caméra selon les réglages de départ, sans transition.
        /// Appelé au démarrage, et par l'outil de construction de scène.
        /// </summary>
        public void SnapToStartPose()
        {
            if (!ResolveCamera())
            {
                return;
            }

            focusPoint = new Vector3(transform.position.x, 0f, transform.position.z);
            currentHeight = TryGetGroundHeight(focusPoint, out float groundHeight) ? groundHeight : transform.position.y;
            currentYaw = targetYaw = Mathf.Round(transform.eulerAngles.y / rotationStep) * rotationStep;
            currentDistance = targetDistance = Mathf.Clamp(startDistance, minDistance, maxDistance);
            heightVelocity = yawVelocity = distanceVelocity = 0f;
            isFocusing = false;
            ApplyPose();
        }

        private void Awake()
        {
            if (!ResolveCamera() || !ResolveInputActions())
            {
                enabled = false;
                return;
            }

            if (gridManager == null && !useFixedArea)
            {
                gridManager = FindAnyObjectByType<GridManager>();
                if (gridManager == null)
                {
                    Debug.LogWarning(LogPrefix + "Aucun GridManager trouvé : la caméra n'aura ni limites ni suivi du relief.", this);
                }
            }

            SnapToStartPose();
        }

        private void OnEnable()
        {
            // La carte fait partie des actions du projet, partagées : on l'active ici,
            // mais on ne la désactive pas en quittant, pour ne pas gêner d'autres scripts.
            moveAction?.actionMap.Enable();
        }

        private void LateUpdate()
        {
            // Temps réel : la caméra reste utilisable même si le jeu est en pause (Time.timeScale = 0).
            float deltaTime = Time.unscaledDeltaTime;

            // Pendant la saisie d'un texte, les touches (ZQSD, A/E) servent à écrire.
            bool typing = UiPointerGuard.IsTyping();
            if (!typing)
            {
                ReadRotationInput();
            }
            ReadZoomInput();
            ReadMovementInput(deltaTime, typing);
            // Les recentrages (sur un garde, un soldat) suivent la vitesse du jeu, jamais plus lents que le temps réel.
            UpdateFocus(deltaTime * Mathf.Max(1f, Time.timeScale));

            focusPoint = ClampToGrid(focusPoint);

            if (TryGetGroundHeight(focusPoint, out float groundHeight))
            {
                currentHeight = Mathf.SmoothDamp(currentHeight, groundHeight, ref heightVelocity, heightSmoothTime, Mathf.Infinity, deltaTime);
            }
            currentYaw = Mathf.SmoothDamp(currentYaw, targetYaw, ref yawVelocity, rotationSmoothTime, Mathf.Infinity, deltaTime);
            currentDistance = Mathf.SmoothDamp(currentDistance, targetDistance, ref distanceVelocity, zoomSmoothTime, Mathf.Infinity, deltaTime);

            ApplyPose();
            ApplyShot(deltaTime * Mathf.Max(1f, Time.timeScale));
        }

        // ------------------------------------------------------------------
        // Lecture des touches
        // ------------------------------------------------------------------

        private void ReadRotationInput()
        {
            // A tourne la vue vers la gauche, E vers la droite (sauf si invertRotation).
            float direction = invertRotation != GameOptionsStore.Current.invertCameraRotation ? -1f : 1f;
            if (rotateLeftAction.WasPressedThisFrame())
            {
                targetYaw -= rotationStep * direction;
            }
            if (rotateRightAction.WasPressedThisFrame())
            {
                targetYaw += rotationStep * direction;
            }
        }

        private void ReadZoomInput()
        {
            // Seul le sens de la molette compte : un cran = un pas de zoom, quelle que soit la souris.
            // Molette au-dessus de l'interface : pas de zoom.
            float scroll = zoomAction.ReadValue<float>();
            if (Mathf.Abs(scroll) > ScrollDeadZone && !UiPointerGuard.IsPointerOverUi())
            {
                targetDistance = Mathf.Clamp(targetDistance - Mathf.Sign(scroll) * zoomStep * GameOptionsStore.Current.cameraZoomPercent / 100f, minDistance, maxDistance);
            }
        }

        private void ReadMovementInput(float deltaTime, bool ignoreKeyboard)
        {
            Quaternion yawRotation = Quaternion.Euler(0f, currentYaw, 0f);
            float zoomFactor = currentDistance / Mathf.Max(startDistance, 0.01f);

            Vector2 keyboard = ignoreKeyboard ? Vector2.zero : moveAction.ReadValue<Vector2>();
            GameOptions options = GameOptionsStore.Current;
            if (options.edgeScrolling && keyboard.sqrMagnitude <= 0f && !isPanning && moveAction.enabled && Application.isFocused
                && Mouse.current != null)
            {
                keyboard = GetEdgeDirection(Mouse.current.position.ReadValue(), Screen.width, Screen.height);
            }
            if (keyboard.sqrMagnitude > 0f)
            {
                Vector3 direction = yawRotation * new Vector3(keyboard.x, 0f, keyboard.y);
                focusPoint += direction * (moveSpeed * options.cameraMovePercent / 100f * zoomFactor * deltaTime);
                isFocusing = false;
            }

            // Le glissement ne commence que si le clic molette a lieu hors de l'interface.
            if (panAction.WasPressedThisFrame())
            {
                isPanning = !UiPointerGuard.IsPointerOverUi();
            }
            if (!panAction.IsPressed())
            {
                isPanning = false;
            }

            if (isPanning)
            {
                // On "attrape" le sol : il suit la souris, donc le pivot part dans le sens opposé.
                Vector2 mouseDelta = panDeltaAction.ReadValue<Vector2>();
                if (mouseDelta.sqrMagnitude > 0f)
                {
                    Vector3 direction = yawRotation * new Vector3(-mouseDelta.x, 0f, -mouseDelta.y);
                    focusPoint += direction * (panSensitivity * options.cameraDragPercent / 100f * currentDistance);
                    isFocusing = false;
                }
            }
        }

        /// <summary>Sens du défilement quand la souris touche un bord de l'écran (zéro ailleurs, ou hors de la fenêtre).</summary>
        public static Vector2 GetEdgeDirection(Vector2 pointer, float width, float height)
        {
            if (pointer.x < 0f || pointer.y < 0f || pointer.x > width || pointer.y > height)
            {
                return Vector2.zero;
            }
            var direction = new Vector2(
                pointer.x <= EdgePixels ? -1f : pointer.x >= width - EdgePixels ? 1f : 0f,
                pointer.y <= EdgePixels ? -1f : pointer.y >= height - EdgePixels ? 1f : 0f);
            return direction.normalized;
        }

        private void UpdateFocus(float deltaTime)
        {
            if (!isFocusing)
            {
                return;
            }

            focusPoint = Vector3.SmoothDamp(focusPoint, focusTarget, ref focusVelocity, focusSmoothTime, Mathf.Infinity, deltaTime);
            if ((focusPoint - focusTarget).sqrMagnitude < FocusArrivalDistance * FocusArrivalDistance)
            {
                focusPoint = focusTarget;
                isFocusing = false;
            }
        }

        // ------------------------------------------------------------------
        // Placement
        // ------------------------------------------------------------------

        /// <summary>Applique l'état courant au pivot et à la caméra.</summary>
        private void ApplyPose()
        {
            transform.SetPositionAndRotation(
                new Vector3(focusPoint.x, currentHeight, focusPoint.z),
                Quaternion.Euler(0f, currentYaw, 0f));

            // De près, vue plus rasante (immersive) ; de loin, vue plus plongeante (lisibilité tactique).
            float zoomRatio = Mathf.InverseLerp(minDistance, maxDistance, currentDistance);
            Quaternion pitchRotation = Quaternion.Euler(Mathf.Lerp(pitchNear, pitchFar, zoomRatio), 0f, 0f);

            Transform cameraTransform = targetCamera.transform;
            cameraTransform.localRotation = pitchRotation;
            cameraTransform.localPosition = pitchRotation * new Vector3(0f, 0f, -currentDistance);
        }

        /// <summary>Plan de la caméra d'action, ou retour vers la vue tactique qui vient d'être placée.</summary>
        private void ApplyShot(float deltaTime)
        {
            if (shotWeight <= 0f)
            {
                return;
            }
            if (!isShotPlaying)
            {
                shotWeight = Mathf.Max(0f, shotWeight - deltaTime / ShotReturnTime);
            }
            float weight = Mathf.SmoothStep(0f, 1f, shotWeight);
            Transform cameraTransform = targetCamera.transform;
            cameraTransform.SetPositionAndRotation(Vector3.Lerp(cameraTransform.position, shotPosition, weight),
                Quaternion.Slerp(cameraTransform.rotation, shotRotation, weight));
            targetCamera.fieldOfView = Mathf.Lerp(tacticalFieldOfView, shotFieldOfView, weight);
        }

        /// <summary>Garde un point à l'intérieur de la grille (si une grille est disponible).</summary>
        private Vector3 ClampToGrid(Vector3 point)
        {
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            if (grid == null)
            {
                if (useFixedArea)
                {
                    point.x = Mathf.Clamp(point.x, fixedArea.xMin, fixedArea.xMax);
                    point.z = Mathf.Clamp(point.z, fixedArea.yMin, fixedArea.yMax);
                }
                return point;
            }

            point.x = Mathf.Clamp(point.x, grid.Origin.x, grid.Origin.x + grid.Width * grid.CellSize);
            point.z = Mathf.Clamp(point.z, grid.Origin.z, grid.Origin.z + grid.Depth * grid.CellSize);
            return point;
        }

        /// <summary>Hauteur de la surface de la case sous le point, lue dans la grille.</summary>
        private bool TryGetGroundHeight(Vector3 point, out float height)
        {
            height = 0f;
            TacticalGrid grid = gridManager != null ? gridManager.Grid : null;
            if (grid == null)
            {
                height = fixedAreaHeight;
                return useFixedArea;
            }

            // Un point exactement sur le bord nord ou est tombe juste hors de la grille : on le ramène dedans.
            GridPosition position = grid.WorldToGrid(point);
            position = new GridPosition(Mathf.Clamp(position.X, 0, grid.Width - 1), Mathf.Clamp(position.Z, 0, grid.Depth - 1));

            if (!grid.TryGetCell(position, out GridCell cell) || !cell.HasGround)
            {
                return false;
            }

            height = cell.SurfaceHeight;
            return true;
        }

        // ------------------------------------------------------------------
        // Initialisation
        // ------------------------------------------------------------------

        private bool ResolveCamera()
        {
            if (targetCamera == null)
            {
                targetCamera = GetComponentInChildren<Camera>();
            }

            if (targetCamera == null)
            {
                Debug.LogError(LogPrefix + "Aucune caméra trouvée en enfant de " + name + ".", this);
                return false;
            }
            return true;
        }

        private bool ResolveInputActions()
        {
            InputActionAsset actions = InputSystem.actions;
            InputActionMap map = actions != null ? actions.FindActionMap(ActionMapName) : null;
            if (map == null)
            {
                Debug.LogError(LogPrefix + $"Carte d'actions \"{ActionMapName}\" introuvable dans les actions du projet "
                    + "(Edit > Project Settings > Input System Package).", this);
                return false;
            }

            moveAction = map.FindAction("Move", true);
            rotateLeftAction = map.FindAction("RotateLeft", true);
            rotateRightAction = map.FindAction("RotateRight", true);
            zoomAction = map.FindAction("Zoom", true);
            panAction = map.FindAction("Pan", true);
            panDeltaAction = map.FindAction("PanDelta", true);
            return true;
        }

        private void OnValidate()
        {
            maxDistance = Mathf.Max(maxDistance, minDistance);
            startDistance = Mathf.Clamp(startDistance, minDistance, maxDistance);
        }
    }
}
