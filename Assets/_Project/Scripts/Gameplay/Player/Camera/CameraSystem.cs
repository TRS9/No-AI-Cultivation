using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Cinemachine;
using CultivationGame.Core;

namespace CultivationGame.Player
{
    public class CameraSystem : MonoBehaviour
    {
        private static CameraSystem _instance;
        public static bool IsFirstPersonActive => _instance != null && _instance._firstPersonView != null && _instance._firstPersonView.Active;
        public bool FirstPersonSelected => _firstPersonSelected;
        public static void RetireCurrentRig()
        {
            if (_instance == null) return;
            var old = _instance; _instance = null;
            old.gameObject.SetActive(false); Destroy(old.gameObject);
        }
        [Header("Cinemachine (Action Mode)")]
        [SerializeField] [Tooltip("Cinemachine brain component attached to the main camera.")] private CinemachineBrain cinemachineBrain;
        [SerializeField] [Tooltip("The active Cinemachine virtual camera used in action mode.")] private CinemachineCamera cinemachineVCam;

        [Header("Spirit Sense (Free Camera)")]
        [SerializeField] [Tooltip("The Spirit Sense free camera used during meditation.")] private SpiritSenseCamera spiritSenseCamera;

        [Header("Player")]
        [SerializeField] [Tooltip("The player's transform, used to compute camera positions during transitions.")] private Transform playerTransform;
        [SerializeField] [Tooltip("Player stats, used to read the current realm's Spirit Sense range.")] private PlayerStats playerStats;

        [Header("Transition")]
        [SerializeField] [Tooltip("Duration in seconds for the camera blend between action and Spirit Sense modes.")] private float transitionDuration = 1.0f;
        [SerializeField] [Tooltip("Animation curve defining the easing of camera transitions.")] private AnimationCurve transitionCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Header("Input")]
        [SerializeField] [Tooltip("The Input Action Asset containing Player and BuildMode action maps.")] private InputActionAsset inputActions;
        [SerializeField] [Tooltip("Name of the Player action map inside the Input Action Asset.")] private string playerMapName = "Player";
        [SerializeField] [Tooltip("Name of the BuildMode action map inside the Input Action Asset.")] private string buildModeMapName = "BuildMode";

        private Camera _mainCamera;
        private Rigidbody actionBody;
        private PlayerCombatController combat;
        private float authoredFov, fovVelocity;
        [SerializeField, Range(0, 1)] private float lensResponse = .8f;

        private void UpdateActionLens()
        {
            if (!cinemachineVCam || authoredFov <= 0 || Time.deltaTime <= 0) return;
            float offset = 0;
            if (!_inSpiritSense && !_isTransitioning && !_firstPersonSelected && !_isBuildMode && !_lookBlockedByPanel)
            {
                if (actionBody)
                {
                    Vector3 velocity = actionBody.linearVelocity;
                    velocity.y = 0;
                    offset = Mathf.SmoothStep(0, 4, Mathf.InverseLerp(2, 5, velocity.magnitude));
                }
                if (combat) offset += combat.IsDodging ? 3 : -5 * combat.ChargeProgress;
            }
            var lens = cinemachineVCam.Lens;
            lens.FieldOfView = Mathf.SmoothDamp(lens.FieldOfView, authoredFov + offset * lensResponse,
                ref fovVelocity, .23f, 35, Time.deltaTime);
            cinemachineVCam.Lens = lens;
        }
        private bool _isTransitioning;
        private bool _inSpiritSense;
        private bool _desiredSpiritSense;
        private bool _isBuildMode;
        private InputActionMap _playerMap;
        private InputActionMap _buildModeMap;
        private InputAction _meditateAction;
        private InputAction _buildToggleAction;
        private CinemachineInputAxisController _inputAxisController;
        private FirstPersonView _firstPersonView;
        private bool _firstPersonSelected;
        private InputAction _lookAction;
        [SerializeField, Min(.01f)] private float firstPersonMouseSensitivity = .12f;
        [SerializeField, Min(1f)] private float firstPersonStickSensitivity = 140f;

        // Saved Cinemachine state for smooth return transition
        private Vector3 _savedActionPos;
        private Quaternion _savedActionRot;
        private bool _hasSavedActionState;
        private bool _savedActionWasFirstPerson;

        private void Awake()
        {
            // The authored rig consists of separate scene roots. Keep them together
            // across portals, and retire a complete duplicate on return to the hub.
            void Adopt(Component component)
            {
                if (component != null && component.transform != transform)
                    component.transform.SetParent(transform, true);
            }
            Adopt(cinemachineBrain); Adopt(cinemachineVCam); Adopt(spiritSenseCamera);
            if (_instance != null && _instance != this)
            {
                gameObject.SetActive(false); Destroy(gameObject); return;
            }
            _instance = this;
            if (cinemachineVCam) authoredFov = cinemachineVCam.Lens.FieldOfView;
            if (playerTransform)
            {
                actionBody = playerTransform.GetComponent<Rigidbody>();
                combat = playerTransform.GetComponent<PlayerCombatController>();
            }
            DontDestroyOnLoad(gameObject);
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
            if (cinemachineBrain != null)
                _mainCamera = cinemachineBrain.GetComponent<Camera>();

            if (cinemachineVCam != null)
                _inputAxisController = cinemachineVCam.GetComponent<CinemachineInputAxisController>();

            if (inputActions != null)
            {
                _playerMap = inputActions.FindActionMap(playerMapName);
                _buildModeMap = inputActions.FindActionMap(buildModeMapName);
                _meditateAction = _playerMap?.FindAction("Meditate");
                _buildToggleAction = _playerMap?.FindAction("BuildToggle");
                _lookAction = _playerMap?.FindAction("Look");
            }
            _firstPersonSelected = GameSettings.FirstPerson;
            if (_mainCamera != null)
            {
                _firstPersonView = new FirstPersonView(_mainCamera);
                _firstPersonView.Bind(playerTransform);
            }
        }

        private void OnDestroy()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            if (_instance == this) _instance = null;
        }

        private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (_instance != this) return;
            StopAllCoroutines();
            _firstPersonView?.Deactivate();
            _isTransitioning = _inSpiritSense = _desiredSpiritSense = false;
            _hasSavedActionState = false;
            _lookBlockingPanels.Clear();
            _lookBlockedByPanel = _lookBlockedByPause = false;
            SetBuildMode(false);
            spiritSenseCamera.SetEnabled(false);
            if (playerStats != null) playerStats.isMeditating = false;
            MeditationToggledEvent.Publish(false);
            cinemachineBrain.enabled = true;
            _playerMap?.Enable(); _buildModeMap?.Disable();
            if (_inputAxisController != null) _inputAxisController.enabled = true;
            CursorState.SetFreeCursorMode(false);
            StartCoroutine(ResetCameraAfterSpawn());
        }

        private IEnumerator ResetCameraAfterSpawn()
        {
            yield return null; // SceneEntryPoint teleports during Start.
            if (cinemachineVCam != null) cinemachineVCam.PreviousStateIsValid = false;
            ApplyActionPerspective(true);
        }

        private void Start()
        {
            spiritSenseCamera.SetEnabled(false);
            _buildModeMap?.Disable();
        }

        private void OnEnable()
        {
            EventBus<PlayerSpawnedEvent>.Subscribe(ReceivePlayerSpawned);
            EventBus<MeditationToggledEvent>.Subscribe(ReceiveMeditationToggled);
            EventBus<PanelStateChangedEvent>.Subscribe(ReceivePanelStateChanged);
            EventBus<PauseStateChangedEvent>.Subscribe(ReceivePauseStateChanged);

            if (_buildToggleAction != null)
                _buildToggleAction.performed += OnBuildTogglePerformed;
        }

        private void OnDisable()
        {
            EventBus<PlayerSpawnedEvent>.Unsubscribe(ReceivePlayerSpawned);
            _firstPersonView?.Deactivate();
            EventBus<MeditationToggledEvent>.Unsubscribe(ReceiveMeditationToggled);
            EventBus<PanelStateChangedEvent>.Unsubscribe(ReceivePanelStateChanged);
            EventBus<PauseStateChangedEvent>.Unsubscribe(ReceivePauseStateChanged);

            if (_buildToggleAction != null)
                _buildToggleAction.performed -= OnBuildTogglePerformed;
        }

        private void ReceivePlayerSpawned(PlayerSpawnedEvent value) => BindPlayer(value.Player);

        private void BindPlayer(GameObject player)
        {
            if (player == null) return;
            playerTransform = player.transform;
            actionBody = player.GetComponent<Rigidbody>();
            combat = player.GetComponent<PlayerCombatController>();
            playerStats = player.GetComponent<PlayerStats>();
            _firstPersonView?.Bind(playerTransform);
            if (!_inSpiritSense && !_isTransitioning) ApplyActionPerspective(true);
        }

        private void Update()
        {
            UpdateActionLens();
            if (!_lookBlockedByPanel && !_lookBlockedByPause && Keyboard.current != null && Keyboard.current.f3Key.wasPressedThisFrame)
                SetFirstPerson(!_firstPersonSelected);
            if (_firstPersonView == null || !_firstPersonView.Active || _isTransitioning ||
                _lookBlockedByPanel || _lookBlockedByPause) return;
            Vector2 look = _lookAction != null ? _lookAction.ReadValue<Vector2>() :
                (Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero);
            bool stick = _lookAction?.activeControl?.device is Gamepad || _lookAction?.activeControl?.device is Joystick;
            _firstPersonView.Look(look * (stick ? firstPersonStickSensitivity * Time.unscaledDeltaTime : firstPersonMouseSensitivity));
        }

        private void LateUpdate()
        {
            if (!_isTransitioning && !_inSpiritSense) _firstPersonView?.ApplyPose();
        }

        /// <summary>F3 changes the walking/building view. Meditation keeps Spirit Sense;
        /// the selected perspective is restored when meditation ends.</summary>
        public void SetFirstPerson(bool firstPerson)
        {
            if (_isTransitioning || _lookBlockedByPanel || _lookBlockedByPause || _mainCamera == null) return;
            if (_firstPersonSelected == firstPerson) return;
            _firstPersonSelected = firstPerson;
            GameSettings.FirstPerson = firstPerson;
            if (!_inSpiritSense) ApplyActionPerspective(true);
            NotificationEvent.Publish(firstPerson ? "First-person view" : "Third-person view", NotificationKind.Info);
        }

        private void ApplyActionPerspective(bool readCameraRotation)
        {
            if (_mainCamera == null || _firstPersonView == null || playerTransform == null) return;
            if (_firstPersonSelected)
            {
                cinemachineBrain.enabled = false;
                _firstPersonView.Activate(readCameraRotation);
            }
            else
            {
                if (_firstPersonView.Active)
                {
                    Quaternion heading = _firstPersonView.Rotation;
                    Vector3 behind = _firstPersonView.EyePosition - heading * Vector3.forward * 4.5f;
                    _firstPersonView.Deactivate();
                    // Infer the orbit from the new heading instead of returning to a stale yaw.
                    if (cinemachineVCam != null) cinemachineVCam.ForceCameraPosition(behind, heading);
                }
                cinemachineBrain.enabled = true;
            }
            ApplyLookEnabled();
        }

        // ------------------------------------------------------------------ //
        //  Build Mode Toggle (B key — works in any camera perspective)
        // ------------------------------------------------------------------ //

        private void OnBuildTogglePerformed(InputAction.CallbackContext ctx)
        {
            if (_isTransitioning) return;
            SetBuildMode(!_isBuildMode);
        }

        /// <summary>
        /// Force-exit build mode when a UI panel opens (Inventory, MachineInspect, etc.).
        /// The Machine Catalogue is special: it stays inside build mode but disables
        /// camera look so the free cursor can be used for drag-and-drop.
        /// </summary>
        // Camera look is suppressed by more than one thing at a time (an open catalogue,
        // the pause menu). Track the reasons separately and derive the enabled state, or
        // whichever one is lifted first would hand mouse-look back to the other.
        private bool _lookBlockedByPanel;
        private bool _lookBlockedByPause;
        private readonly HashSet<string> _lookBlockingPanels = new();

        private void ApplyLookEnabled()
        {
            if (_inputAxisController != null)
                _inputAxisController.enabled = !_lookBlockedByPanel && !_lookBlockedByPause &&
                    !_firstPersonSelected && !_inSpiritSense && !_isTransitioning;
        }

        private void ReceivePanelStateChanged(PanelStateChangedEvent value) => HandlePanelOpened(value.PanelId, value.IsOpen);

        private void HandlePanelOpened(string panelId, bool isOpen)
        {
            if (isOpen) _lookBlockingPanels.Add(panelId); else _lookBlockingPanels.Remove(panelId);
            _lookBlockedByPanel = _lookBlockingPanels.Count > 0;
            ApplyLookEnabled();
            if (panelId == "MachineCatalogue")
            {
                return;
            }

            if (isOpen && _isBuildMode)
                SetBuildMode(false);
        }

        private void ReceivePauseStateChanged(PauseStateChangedEvent value) => HandlePauseStateChanged(value.IsPaused);

        /// <summary>
        /// Freezes mouse-look while paused. Time.timeScale alone does not stop Cinemachine
        /// reading the mouse, so the camera used to swing around as the player moved the
        /// cursor toward a pause-menu button — the single biggest reason pause did not
        /// feel like pause.
        /// </summary>
        private void HandlePauseStateChanged(bool paused)
        {
            _lookBlockedByPause = paused;
            ApplyLookEnabled();
        }

        private void SetBuildMode(bool enabled)
        {
            if (_isBuildMode == enabled) return;
            _isBuildMode = enabled;

            if (_isBuildMode)
            {
                // Enable BuildMode map (may already be enabled in Spirit Sense for camera controls)
                _buildModeMap?.Enable();

                // Keep Cinemachine mouse look enabled — placement uses screen-centre
                // raycasts, not the mouse cursor, so free-look still works.
            }
            else
            {
                if (!_inSpiritSense)
                {
                    // Back to pure 3rd person — disable BuildMode map
                    _buildModeMap?.Disable();
                }
                // else: in Spirit Sense, keep BuildMode map enabled for camera controls
            }

            // Third person keeps the cursor locked; Spirit Sense keeps it free (build by pointing).
            CursorState.ApplyDefault();

            BuildModeToggledEvent.Publish(_isBuildMode);
        }

        // ------------------------------------------------------------------ //
        //  Meditation → Spirit Sense camera transition
        // ------------------------------------------------------------------ //

        private void ReceiveMeditationToggled(MeditationToggledEvent value) => HandleMeditationToggled(value.IsMeditating);

        private void HandleMeditationToggled(bool isMeditating)
        {
            // Remember the latest request — toggles arriving mid-transition used to
            // be dropped, desyncing the camera from the meditation state.
            _desiredSpiritSense = isMeditating;
            if (_isTransitioning) return;
            if (_inSpiritSense == isMeditating) return;
            StartCoroutine(TransitionCoroutine(isMeditating));
        }

        private IEnumerator TransitionCoroutine(bool toSpiritSense)
        {
            _isTransitioning = true;

            if (toSpiritSense)
                yield return TransitionToSpiritSense();
            else
                yield return TransitionToAction();

            _inSpiritSense = toSpiritSense;
            _isTransitioning = false;
            ApplyLookEnabled();

            // Catch up with a toggle that happened while we were animating.
            if (_desiredSpiritSense != _inSpiritSense)
                StartCoroutine(TransitionCoroutine(_desiredSpiritSense));
        }

        private IEnumerator TransitionToSpiritSense()
        {
            _savedActionWasFirstPerson = _firstPersonView != null && _firstPersonView.Active;
            _firstPersonView?.RememberLook(_mainCamera.transform.rotation);
            _firstPersonView?.Deactivate();
            Vector3 startPos = _mainCamera.transform.position;
            Quaternion startRot = _mainCamera.transform.rotation;
            float currentYaw = _mainCamera.transform.eulerAngles.y;

            // Save Cinemachine state BEFORE disabling — used for smooth return
            _savedActionPos = _mainCamera.transform.position;
            _savedActionRot = _mainCamera.transform.rotation;
            _hasSavedActionState = true;

            // Disable Cinemachine so we can manually drive the main camera
            cinemachineBrain.enabled = false;

            ApplyLookEnabled();

            // Set realm-based zoom range
            if (playerStats != null && playerStats.currentRealm != null)
                spiritSenseCamera.SetMaxZoom(playerStats.currentRealm.spiritSenseRange);

            // Initialize spirit sense — it will drive _mainCamera.transform from now on
            spiritSenseCamera.Initialize(_mainCamera.transform, playerTransform.position, currentYaw);
            var (endPos, endRot) = spiritSenseCamera.GetCurrentState();

            // Animate the main camera from action pose to spirit sense pose
            yield return AnimateCamera(_mainCamera.transform, startPos, startRot, endPos, endRot);

            // Spirit sense takes over driving the main camera
            spiritSenseCamera.SetEnabled(true);

            // Input: disable Player map, re-enable Meditate and BuildToggle,
            // enable BuildMode map for camera controls (Pan/Orbit/Zoom)
            _playerMap?.Disable();
            _meditateAction?.Enable();
            _buildToggleAction?.Enable();
            _buildModeMap?.Enable();

            // Spirit Sense frees the cursor: placement and dismantling aim where the
            // mouse points, orbit is middle mouse, pan is WASD.
            CursorState.SetFreeCursorMode(true);
        }

        private IEnumerator TransitionToAction()
        {
            var (startPos, startRot) = spiritSenseCamera.GetCurrentState();

            // Spirit sense stops driving the camera
            spiritSenseCamera.SetEnabled(false);

            // Use saved Cinemachine position for smooth return (no jump)
            Vector3 endPos;
            Quaternion endRot;
            if (_firstPersonSelected && _firstPersonView != null)
            {
                endPos = _firstPersonView.EyePosition;
                endRot = _firstPersonView.Rotation;
            }
            else if (_hasSavedActionState)
            {
                endPos = _savedActionWasFirstPerson
                    ? playerTransform.position + Vector3.up * 2f - _savedActionRot * Vector3.forward * 4.5f
                    : _savedActionPos;
                endRot = _savedActionRot;
            }
            else
            {
                endPos = ComputeActionCameraPosition();
                endRot = Quaternion.LookRotation(
                    playerTransform.position + Vector3.up * 1.5f - endPos);
            }

            // Animate back toward action position
            yield return AnimateCamera(_mainCamera.transform, startPos, startRot, endPos, endRot);

            // Set camera transform to end position before re-enabling Cinemachine
            // so Cinemachine blends from the correct position
            _mainCamera.transform.position = endPos;
            _mainCamera.transform.rotation = endRot;

            // Re-enable Cinemachine — it picks up from the current transform
            ApplyActionPerspective(false);

            // Re-enable full Player map
            _playerMap?.Enable();

            // Restore locked cursor and normal camera controls
            ApplyLookEnabled();
            CursorState.SetFreeCursorMode(false);

            if (!_isBuildMode)
                _buildModeMap?.Disable();
        }

        private IEnumerator AnimateCamera(Transform cam, Vector3 startPos, Quaternion startRot,
            Vector3 endPos, Quaternion endRot)
        {
            float elapsed = 0f;
            while (elapsed < transitionDuration)
            {
                elapsed += Time.deltaTime;
                float t = transitionCurve.Evaluate(Mathf.Clamp01(elapsed / transitionDuration));
                cam.position = Vector3.Lerp(startPos, endPos, t);
                cam.rotation = Quaternion.Slerp(startRot, endRot, t);
                yield return null;
            }
            cam.position = endPos;
            cam.rotation = endRot;
        }

        private Vector3 ComputeActionCameraPosition()
        {
            Vector3 playerPos = playerTransform.position;
            Vector3 back = -playerTransform.forward;
            return playerPos + back * 5f + Vector3.up * 2f;
        }
    }
}
