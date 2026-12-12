using System.Globalization;
using MelonLoader;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BetterFlyCamControls
{
    public sealed partial class BetterFlyCamControlsMod
    {
        private const float DefaultGroundDroneSpeed = 4.5f;
        private const float MinimumGroundDroneSpeed = 1f;
        private const float MaximumGroundDroneSpeed = 12f;
        private const float DefaultGroundDroneTurnRate = 160f;
        private const float MinimumGroundDroneTurnRate = 45f;
        private const float MaximumGroundDroneTurnRate = 360f;
        private const float DefaultGroundDroneJumpForce = 3.2f;
        private const float MinimumGroundDroneJumpForce = 0.5f;
        private const float MaximumGroundDroneJumpForce = 8f;
        private const float GroundDroneAcceleration = 14f;
        private const float GroundDroneBraking = 18f;
        private const float GroundDroneGravity = 9.81f;
        private const float GroundDroneCameraHeight = 0.45f;
        private const float GroundDroneProbeUp = 0.6f;
        private const float GroundDroneGroundSnapDistance = 0.3f;
        private const float GroundDroneMaximumStepHeight = 0.4f;
        private const float GroundDroneMinimumWalkableNormalY = 0.35f;
        private const float GroundDroneCollisionSkin = 0.02f;
        private const float GroundDroneMaximumPitch = 40f;

        private MelonPreferences_Entry<float> _groundDroneSpeedEntry;
        private MelonPreferences_Entry<float> _groundDroneTurnRateEntry;
        private MelonPreferences_Entry<float> _groundDroneJumpForceEntry;

        private bool _groundDroneModeEnabled;
        private bool _groundDroneHasState;
        private bool _groundDroneGrounded;
        private float _groundDroneSpeed = DefaultGroundDroneSpeed;
        private float _groundDroneTurnRate = DefaultGroundDroneTurnRate;
        private float _groundDroneJumpForce = DefaultGroundDroneJumpForce;
        private float _groundDroneYaw;
        private float _groundDronePitch;
        private float _groundDroneVerticalVelocity;
        private Vector3 _groundDronePosition;
        private Vector3 _groundDronePlanarVelocity;
        private readonly Collider[] _groundDroneOverlapColliders =
            new Collider[32];

        private Button _groundDroneTabButton;
        private RectTransform _groundDronePage;
        private bool _groundDroneTabActive;
        private Button _groundDroneModeButton;
        private Text _groundDroneModeButtonText;
        private Text _groundDroneSpeedValue;
        private Text _groundDroneTurnRateValue;
        private Text _groundDroneJumpForceValue;
        private Text _groundDroneStatusText;
        private Slider _groundDroneSpeedSlider;
        private Slider _groundDroneTurnRateSlider;
        private Slider _groundDroneJumpForceSlider;

        private void LoadGroundDronePreferences()
        {
            _groundDroneSpeedEntry = _preferences.CreateEntry<float>(
                "GroundDroneSpeed",
                DefaultGroundDroneSpeed,
                "Ground drone speed",
                "Maximum ground-rover drive speed.",
                false,
                false,
                null,
                null);
            _groundDroneTurnRateEntry = _preferences.CreateEntry<float>(
                "GroundDroneTurnRate",
                DefaultGroundDroneTurnRate,
                "Ground drone turn rate",
                "Ground-rover steering and look speed in degrees per second.",
                false,
                false,
                null,
                null);
            _groundDroneJumpForceEntry = _preferences.CreateEntry<float>(
                "GroundDroneJumpForce",
                DefaultGroundDroneJumpForce,
                "Ground drone jump force",
                "Hop strength for clearing small obstacles.",
                false,
                false,
                null,
                null);

            _groundDroneModeEnabled = false;
            _groundDroneSpeed = ReadFloatPreference(
                _groundDroneSpeedEntry.Value,
                DefaultGroundDroneSpeed,
                MinimumGroundDroneSpeed,
                MaximumGroundDroneSpeed,
                "ground drone speed");
            _groundDroneTurnRate = ReadFloatPreference(
                _groundDroneTurnRateEntry.Value,
                DefaultGroundDroneTurnRate,
                MinimumGroundDroneTurnRate,
                MaximumGroundDroneTurnRate,
                "ground drone turn rate");
            _groundDroneJumpForce = ReadFloatPreference(
                _groundDroneJumpForceEntry.Value,
                DefaultGroundDroneJumpForce,
                MinimumGroundDroneJumpForce,
                MaximumGroundDroneJumpForce,
                "ground drone jump force");
        }

        private void SaveGroundDronePreferences()
        {
            if (_groundDroneSpeedEntry == null)
                return;

            _groundDroneSpeedEntry.Value = _groundDroneSpeed;
            _groundDroneTurnRateEntry.Value = _groundDroneTurnRate;
            _groundDroneJumpForceEntry.Value = _groundDroneJumpForce;
        }

        private void ToggleGroundDroneMode()
        {
            if (!_groundDroneModeEnabled && _flightPathPlaying)
            {
                SetStatus("Stop flight-path playback before enabling Ground Drone.");
                return;
            }

            _groundDroneModeEnabled = !_groundDroneModeEnabled;
            _groundDronePlanarVelocity = Vector3.zero;
            _groundDroneVerticalVelocity = 0f;
            _groundDroneHasState = false;

            if (_groundDroneModeEnabled)
            {
                _fpvModeEnabled = false;
                _fpvVelocity = Vector3.zero;
                _fpvHasState = false;
                ClearTargetCameraLock();
                EnsureLocalFlyCamPlayer();
                InitializeGroundDrone();
                SetStatus(
                    "Ground Drone on. W/S drive, A/D steer, mouse look, Space hops. " +
                    "Controller: left stick drives/steers, right stick looks, A hops.");
            }
            else
            {
                SetStatus("Ground Drone mode disabled.");
            }

            SetNonVrControllerBindingsSuppressed(
                !_fpvModeEnabled &&
                    !_groundDroneModeEnabled);
            RefreshFpvDroneUi();
            RefreshGroundDroneUi();
            MarkSettingsDirty();
        }

        private void InitializeGroundDrone()
        {
            if (_flyCamPlayerTransform == null)
                return;

            _groundDronePosition = _flyCamPlayerTransform.position;
            Vector3 euler = _flyCamPlayerTransform.rotation.eulerAngles;
            _groundDroneYaw = _thirdPersonCameraEnabled
                ? 0f
                : euler.y;
            _groundDronePitch = Mathf.Clamp(
                NormalizeFpvAngle(euler.x),
                -GroundDroneMaximumPitch,
                GroundDroneMaximumPitch);
            _groundDroneVerticalVelocity = 0f;
            _groundDronePlanarVelocity = Vector3.zero;

            RaycastHit groundHit;
            if (TryFindGroundDroneSurface(
                _groundDronePosition,
                100f,
                out groundHit))
            {
                _groundDronePosition.y = GetGroundDroneSurfaceHeight(
                    groundHit.point.y);
                _groundDroneGrounded = true;
            }
            else
            {
                _groundDroneGrounded = false;
            }

            _groundDroneHasState = true;
            _flyCamPlayerTransform.SetPositionAndRotation(
                _groundDronePosition,
                Quaternion.Euler(_groundDronePitch, _groundDroneYaw, 0f));
        }

        private void RestoreGroundDrone()
        {
            _groundDroneModeEnabled = false;
            _groundDroneHasState = false;
            _groundDroneGrounded = false;
            _groundDronePlanarVelocity = Vector3.zero;
            _groundDroneVerticalVelocity = 0f;
        }

        private void ResetGroundDroneSettings()
        {
            _groundDroneModeEnabled = false;
            _groundDroneSpeed = DefaultGroundDroneSpeed;
            _groundDroneTurnRate = DefaultGroundDroneTurnRate;
            _groundDroneJumpForce = DefaultGroundDroneJumpForce;
            _groundDronePlanarVelocity = Vector3.zero;
            _groundDroneVerticalVelocity = 0f;
            _groundDroneHasState = false;
            _groundDroneSpeedEntry.Value = _groundDroneSpeed;
            _groundDroneTurnRateEntry.Value = _groundDroneTurnRate;
            _groundDroneJumpForceEntry.Value = _groundDroneJumpForce;
            SetNonVrControllerBindingsSuppressed(
                !_fpvModeEnabled &&
                    !_groundDroneModeEnabled);
            RefreshGroundDroneUi();
            MarkSettingsDirty();
            SavePreferences();
        }

        private void SetGroundDroneTab()
        {
            SetControlsTab(4);
        }

        private void OnGroundDroneSpeedChanged(float value)
        {
            _groundDroneSpeed = Mathf.Clamp(
                value,
                MinimumGroundDroneSpeed,
                MaximumGroundDroneSpeed);
            RefreshGroundDroneUi();
            MarkSettingsDirty();
        }

        private void OnGroundDroneTurnRateChanged(float value)
        {
            _groundDroneTurnRate = Mathf.Clamp(
                value,
                MinimumGroundDroneTurnRate,
                MaximumGroundDroneTurnRate);
            RefreshGroundDroneUi();
            MarkSettingsDirty();
        }

        private void OnGroundDroneJumpForceChanged(float value)
        {
            _groundDroneJumpForce = Mathf.Clamp(
                value,
                MinimumGroundDroneJumpForce,
                MaximumGroundDroneJumpForce);
            RefreshGroundDroneUi();
            MarkSettingsDirty();
        }

        private void RefreshGroundDroneUi()
        {
            if (_groundDroneSpeedSlider != null &&
                !Mathf.Approximately(_groundDroneSpeedSlider.value, _groundDroneSpeed))
            {
                _groundDroneSpeedSlider.value = _groundDroneSpeed;
            }
            if (_groundDroneTurnRateSlider != null &&
                !Mathf.Approximately(_groundDroneTurnRateSlider.value, _groundDroneTurnRate))
            {
                _groundDroneTurnRateSlider.value = _groundDroneTurnRate;
            }
            if (_groundDroneJumpForceSlider != null &&
                !Mathf.Approximately(_groundDroneJumpForceSlider.value, _groundDroneJumpForce))
            {
                _groundDroneJumpForceSlider.value = _groundDroneJumpForce;
            }

            if (_groundDroneModeButtonText != null)
            {
                _groundDroneModeButtonText.text = _groundDroneModeEnabled
                    ? "Ground Drone Mode: ON"
                    : "Ground Drone Mode: OFF";
            }
            if (_groundDroneSpeedValue != null)
            {
                _groundDroneSpeedValue.text =
                    _groundDroneSpeed.ToString("0.0", CultureInfo.InvariantCulture) + " m/s";
            }
            if (_groundDroneTurnRateValue != null)
            {
                _groundDroneTurnRateValue.text =
                    _groundDroneTurnRate.ToString("0", CultureInfo.InvariantCulture) + "°/s";
            }
            if (_groundDroneJumpForceValue != null)
            {
                _groundDroneJumpForceValue.text =
                    _groundDroneJumpForce.ToString("0.0", CultureInfo.InvariantCulture) + " m/s";
            }
        }

        private void BuildGroundDroneUi(Transform parent)
        {
            CreateText(
                parent,
                "Ground Drone Instructions",
                "W/S drive, A/D steer, mouse looks; Space hops. Controller: left stick drives/steers, right stick looks, A hops.",
                12f,
                0f,
                612f,
                40f,
                14,
                TextAnchor.MiddleCenter);

            _groundDroneModeButton = CreateButton(
                parent,
                "Ground Drone Mode Toggle",
                "Ground Drone Mode",
                12f,
                48f,
                612f,
                38f,
                ToggleGroundDroneMode);
            _groundDroneModeButtonText =
                _groundDroneModeButton.GetComponentInChildren<Text>();

            CreateText(
                parent,
                "Ground Drone Speed Label",
                "Drive speed",
                12f,
                98f,
                250f,
                22f,
                15,
                TextAnchor.MiddleLeft);
            _groundDroneSpeedValue = CreateText(
                parent,
                "Ground Drone Speed Value",
                string.Empty,
                492f,
                98f,
                132f,
                22f,
                15,
                TextAnchor.MiddleRight);
            _groundDroneSpeedSlider = CreateSlider(
                parent,
                "Ground Drone Speed Slider",
                12f,
                120f,
                612f,
                26f,
                MinimumGroundDroneSpeed,
                MaximumGroundDroneSpeed,
                _groundDroneSpeed,
                OnGroundDroneSpeedChanged);

            CreateText(
                parent,
                "Ground Drone Turn Rate Label",
                "Steering / look rate",
                12f,
                154f,
                250f,
                22f,
                15,
                TextAnchor.MiddleLeft);
            _groundDroneTurnRateValue = CreateText(
                parent,
                "Ground Drone Turn Rate Value",
                string.Empty,
                492f,
                154f,
                132f,
                22f,
                15,
                TextAnchor.MiddleRight);
            _groundDroneTurnRateSlider = CreateSlider(
                parent,
                "Ground Drone Turn Rate Slider",
                12f,
                176f,
                612f,
                26f,
                MinimumGroundDroneTurnRate,
                MaximumGroundDroneTurnRate,
                _groundDroneTurnRate,
                OnGroundDroneTurnRateChanged);

            CreateText(
                parent,
                "Ground Drone Jump Strength Label",
                "Jump strength",
                12f,
                210f,
                250f,
                22f,
                15,
                TextAnchor.MiddleLeft);
            _groundDroneJumpForceValue = CreateText(
                parent,
                "Ground Drone Jump Strength Value",
                string.Empty,
                492f,
                210f,
                132f,
                22f,
                15,
                TextAnchor.MiddleRight);
            _groundDroneJumpForceSlider = CreateSlider(
                parent,
                "Ground Drone Jump Strength Slider",
                12f,
                232f,
                612f,
                26f,
                MinimumGroundDroneJumpForce,
                MaximumGroundDroneJumpForce,
                _groundDroneJumpForce,
                OnGroundDroneJumpForceChanged);

            _groundDroneStatusText = CreateText(
                parent,
                "Ground Drone Status",
                string.Empty,
                12f,
                278f,
                612f,
                46f,
                14,
                TextAnchor.MiddleCenter);

            CreateButton(
                parent,
                "Reset Ground Drone Settings",
                "Reset Ground Drone settings",
                138f,
                646f,
                170f,
                40f,
                ResetGroundDroneSettings);
            CreateButton(
                parent,
                "Close Ground Drone",
                "Close",
                328f,
                646f,
                170f,
                40f,
                delegate { SetMenuOpen(false); });
            RefreshGroundDroneUi();
        }

        private void UpdateGroundDrone()
        {
            if (!_groundDroneModeEnabled)
                return;

            if (_flightPathPlaying)
            {
                _groundDronePlanarVelocity = Vector3.zero;
                _groundDroneHasState = false;
                return;
            }

            if (_flyCamPlayerTransform == null)
                return;

            if (!_groundDroneHasState)
                InitializeGroundDrone();
            if (!_groundDroneHasState)
                return;

            if (_menuOpen || !_movementEnabled)
            {
                _groundDronePlanarVelocity = Vector3.zero;
                _groundDroneVerticalVelocity = 0f;
                _groundDronePosition = _flyCamPlayerTransform.position;
                Vector3 pausedEuler = _flyCamPlayerTransform.rotation.eulerAngles;
                _groundDroneYaw = _thirdPersonCameraEnabled
                    ? 0f
                    : pausedEuler.y;
                _groundDronePitch = Mathf.Clamp(
                    NormalizeFpvAngle(pausedEuler.x),
                    -GroundDroneMaximumPitch,
                    GroundDroneMaximumPitch);
                _groundDroneHasState = true;
                return;
            }

            float deltaTime = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (deltaTime <= 0f)
                return;

            float drive;
            float steering;
            float lookYaw;
            float lookPitch;
            bool jumpPressed;
            ReadGroundDroneControls(
                out drive,
                out steering,
                out lookYaw,
                out lookPitch,
                out jumpPressed);

            _groundDroneYaw = Mathf.Repeat(
                _groundDroneYaw +
                    ((steering + lookYaw) * _groundDroneTurnRate * deltaTime) +
                    ReadGroundDroneMouseYaw(),
                360f);
            _groundDronePitch = Mathf.Clamp(
                _groundDronePitch -
                    (lookPitch * _groundDroneTurnRate * deltaTime) -
                    ReadGroundDroneMousePitch(),
                -GroundDroneMaximumPitch,
                GroundDroneMaximumPitch);

            float facingYaw = _thirdPersonCameraEnabled
                ? GetThirdPersonCameraForwardYaw() + _groundDroneYaw
                : _groundDroneYaw;
            Vector3 planarForward =
                Quaternion.Euler(0f, facingYaw, 0f) * Vector3.forward;
            Vector3 desiredVelocity = planarForward * drive * _groundDroneSpeed;
            float acceleration = Mathf.Abs(drive) > 0.01f
                ? GroundDroneAcceleration
                : GroundDroneBraking;
            _groundDronePlanarVelocity = Vector3.MoveTowards(
                _groundDronePlanarVelocity,
                desiredVelocity,
                acceleration * deltaTime);
            _groundDronePlanarVelocity.y = 0f;

            Vector3 nextPosition = MoveGroundDronePlanar(deltaTime);
            bool wasGrounded = IsGroundDroneGrounded(_groundDronePosition);
            if (jumpPressed && wasGrounded)
            {
                _groundDroneVerticalVelocity = _groundDroneJumpForce;
                wasGrounded = false;
            }
            else if (wasGrounded)
            {
                _groundDroneVerticalVelocity = 0f;
            }
            else
            {
                _groundDroneVerticalVelocity -= GroundDroneGravity * deltaTime;
            }

            nextPosition = MoveGroundDroneVertical(
                nextPosition,
                deltaTime,
                wasGrounded);
            nextPosition = ResolveGroundDronePenetration(nextPosition);
            _groundDronePosition = nextPosition;
            _flyCamPlayerTransform.SetPositionAndRotation(
                _groundDronePosition,
                Quaternion.Euler(_groundDronePitch, facingYaw, 0f));
        }

        private void ReadGroundDroneControls(
            out float drive,
            out float steering,
            out float lookYaw,
            out float lookPitch,
            out bool jumpPressed)
        {
            drive = 0f;
            steering = 0f;
            lookYaw = 0f;
            lookPitch = 0f;
            jumpPressed = false;

            Gamepad gamepad = Gamepad.current;
            if (gamepad != null)
            {
                Vector2 leftStick = gamepad.leftStick.ReadValue();
                Vector2 rightStick = gamepad.rightStick.ReadValue();
                drive += ApplyFpvDeadzone(leftStick.y);
                steering += ApplyFpvDeadzone(leftStick.x);
                lookYaw += ApplyFpvDeadzone(rightStick.x);
                lookPitch += ApplyFpvDeadzone(rightStick.y);
                jumpPressed = gamepad.buttonSouth.wasPressedThisFrame;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed)
                    drive += 1f;
                if (keyboard.sKey.isPressed)
                    drive -= 1f;
                if (keyboard.dKey.isPressed)
                    steering += 1f;
                if (keyboard.aKey.isPressed)
                    steering -= 1f;
                jumpPressed |= keyboard.spaceKey.wasPressedThisFrame;
            }

            drive = Mathf.Clamp(drive, -1f, 1f);
            steering = Mathf.Clamp(steering, -1f, 1f);
            lookYaw = Mathf.Clamp(lookYaw, -1f, 1f);
            lookPitch = Mathf.Clamp(lookPitch, -1f, 1f);
        }

        private float ReadGroundDroneMouseYaw()
        {
            if (_thirdPersonCameraEnabled)
                return 0f;

            Mouse mouse = Mouse.current;
            return mouse == null
                ? 0f
                : mouse.delta.ReadValue().x * _sensitivity * FpvMouseSensitivityScale;
        }

        private float ReadGroundDroneMousePitch()
        {
            if (_thirdPersonCameraEnabled)
                return 0f;

            Mouse mouse = Mouse.current;
            return mouse == null
                ? 0f
                : mouse.delta.ReadValue().y * _sensitivity * FpvMouseSensitivityScale;
        }

        private Vector3 MoveGroundDronePlanar(float deltaTime)
        {
            Vector3 displacement = _groundDronePlanarVelocity * deltaTime;
            if (displacement.sqrMagnitude <= 0.000001f)
                return _groundDronePosition;

            Vector3 direction = displacement.normalized;
            Quaternion bodyRotation = Quaternion.Euler(0f, _groundDroneYaw, 0f);
            if (IsGroundDroneGrounded(_groundDronePosition))
            {
                Vector3 targetPosition = _groundDronePosition + displacement;
                RaycastHit targetGround;
                float groundSearchDistance = GetGroundDroneSurfaceOffset() +
                    GroundDroneMaximumStepHeight +
                    GroundDroneGroundSnapDistance;
                if (TryFindGroundDroneSurface(
                    targetPosition,
                    groundSearchDistance,
                    out targetGround))
                {
                    targetPosition.y = GetGroundDroneSurfaceHeight(
                        targetGround.point.y);
                    float heightChange = targetPosition.y - _groundDronePosition.y;
                    if (heightChange <= GroundDroneMaximumStepHeight &&
                        heightChange >= -GroundDroneMaximumStepHeight &&
                        CanGroundDroneTraverseStep(
                            targetPosition,
                            heightChange,
                            bodyRotation))
                    {
                        return targetPosition;
                    }
                }
            }

            RaycastHit hit;
            if (!TryGetFpvCollisionHit(
                _groundDronePosition,
                direction,
                displacement.magnitude,
                bodyRotation,
                out hit))
            {
                return _groundDronePosition + displacement;
            }

            float travelDistance = Mathf.Max(
                hit.distance - GroundDroneCollisionSkin,
                0f);
            Vector3 nextPosition =
                _groundDronePosition + direction * travelDistance;
            float inwardVelocity = Vector3.Dot(
                _groundDronePlanarVelocity,
                hit.normal);
            if (inwardVelocity < 0f)
            {
                _groundDronePlanarVelocity -= hit.normal * inwardVelocity;
                _groundDronePlanarVelocity.y = 0f;
            }

            return nextPosition;
        }

        private bool CanGroundDroneTraverseStep(
            Vector3 targetPosition,
            float heightChange,
            Quaternion bodyRotation)
        {
            float stepUp = Mathf.Max(heightChange, 0f);
            if (stepUp > GroundDroneCollisionSkin)
            {
                RaycastHit ceilingHit;
                if (TryGetGroundDroneVerticalHit(
                    _groundDronePosition,
                    Vector3.up,
                    stepUp,
                    out ceilingHit))
                {
                    return false;
                }
            }

            Vector3 castStart =
                _groundDronePosition + Vector3.up * stepUp;
            Vector3 castEnd = targetPosition;
            if (heightChange < 0f)
                castEnd.y = _groundDronePosition.y;

            Vector3 castDisplacement = castEnd - castStart;
            if (castDisplacement.sqrMagnitude <= 0.000001f)
                return true;

            RaycastHit obstacle;
            if (!TryGetFpvCollisionHit(
                castStart,
                castDisplacement.normalized,
                castDisplacement.magnitude,
                bodyRotation,
                out obstacle))
            {
                return true;
            }

            return obstacle.normal.y >= GroundDroneMinimumWalkableNormalY;
        }

        private Vector3 MoveGroundDroneVertical(
            Vector3 position,
            float deltaTime,
            bool wasGrounded)
        {
            float verticalDisplacement = _groundDroneVerticalVelocity * deltaTime;
            bool landed = false;
            if (Mathf.Abs(verticalDisplacement) > 0.0001f)
            {
                Vector3 direction = verticalDisplacement > 0f
                    ? Vector3.up
                    : Vector3.down;
                RaycastHit hit;
                if (TryGetGroundDroneVerticalHit(
                    position,
                    direction,
                    Mathf.Abs(verticalDisplacement),
                    out hit))
                {
                    float travelDistance = Mathf.Max(
                        hit.distance - GroundDroneCollisionSkin,
                        0f);
                    position.y += direction.y * travelDistance;
                    _groundDroneVerticalVelocity = 0f;
                    landed = direction.y < 0f &&
                        hit.normal.y >= GroundDroneMinimumWalkableNormalY;
                }
                else
                {
                    position.y += verticalDisplacement;
                }
            }

            if (!landed && _groundDroneVerticalVelocity <= 0f)
            {
                RaycastHit groundHit;
                float searchDistance = GetGroundDroneSurfaceOffset() +
                    GroundDroneMaximumStepHeight +
                    GroundDroneGroundSnapDistance;
                if (TryFindGroundDroneSurface(position, searchDistance, out groundHit))
                {
                    float groundSurfaceHeight = GetGroundDroneSurfaceHeight(
                        groundHit.point.y);
                    float heightDifference = groundSurfaceHeight - position.y;
                    bool followingGround = wasGrounded &&
                        heightDifference <= GroundDroneMaximumStepHeight &&
                        heightDifference >= -GroundDroneMaximumStepHeight;
                    bool catchingGround = !wasGrounded &&
                        heightDifference >= 0f &&
                        heightDifference <= GroundDroneGroundSnapDistance;
                    if (followingGround || catchingGround || landed)
                    {
                        position.y = groundSurfaceHeight;
                        _groundDroneVerticalVelocity = 0f;
                        _groundDroneGrounded = true;
                        return position;
                    }
                }
            }

            _groundDroneGrounded = landed;
            return position;
        }

        private bool IsGroundDroneGrounded(Vector3 position)
        {
            if (_groundDroneVerticalVelocity > 0.01f)
            {
                _groundDroneGrounded = false;
                return false;
            }

            RaycastHit hit;
            if (!TryFindGroundDroneSurface(
                position,
                GetGroundDroneSurfaceOffset() +
                    GroundDroneGroundSnapDistance,
                out hit))
            {
                _groundDroneGrounded = false;
                return false;
            }

            float expectedY = GetGroundDroneSurfaceHeight(hit.point.y);
            _groundDroneGrounded = Mathf.Abs(position.y - expectedY) <=
                GroundDroneGroundSnapDistance;
            return _groundDroneGrounded;
        }

        private float GetGroundDroneSurfaceHeight(float groundHeight)
        {
            return groundHeight + GetGroundDroneSurfaceOffset();
        }

        private float GetGroundDroneSurfaceOffset()
        {
            return Mathf.Max(
                GroundDroneCameraHeight,
                GetFpvCollisionHalfExtents().y + GroundDroneCollisionSkin);
        }

        private Vector3 ResolveGroundDronePenetration(Vector3 position)
        {
            Quaternion bodyRotation = Quaternion.Euler(
                0f,
                _groundDroneYaw,
                0f);
            Vector3 halfExtents = GetFpvCollisionHalfExtents();
            int overlapCount = Physics.OverlapBoxNonAlloc(
                position,
                halfExtents,
                _groundDroneOverlapColliders,
                bodyRotation,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            bool overlapsWorld = false;
            for (int i = 0; i < overlapCount; i++)
            {
                if (!IsFpvCollisionCollider(_groundDroneOverlapColliders[i]))
                {
                    overlapsWorld = true;
                    break;
                }
            }

            if (!overlapsWorld)
                return position;

            float recoveryDistance =
                halfExtents.y + GroundDroneGroundSnapDistance;
            Vector3 probeCenter = position + Vector3.up *
                (halfExtents.y + recoveryDistance + GroundDroneCollisionSkin);
            int hitCount = Physics.BoxCastNonAlloc(
                probeCenter,
                halfExtents,
                Vector3.down,
                _fpvCollisionHits,
                bodyRotation,
                recoveryDistance + halfExtents.y +
                    GroundDroneCollisionSkin * 2f,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            RaycastHit groundHit = default(RaycastHit);
            float closestDistance = float.PositiveInfinity;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = _fpvCollisionHits[i];
                if (IsFpvCollisionCollider(hit.collider) ||
                    hit.normal.y < GroundDroneMinimumWalkableNormalY ||
                    hit.distance >= closestDistance ||
                    !IsGroundDroneOverlappingCollider(hit.collider, overlapCount))
                {
                    continue;
                }

                groundHit = hit;
                closestDistance = hit.distance;
            }

            if (closestDistance == float.PositiveInfinity)
                return position;

            float safeHeight = GetGroundDroneSurfaceHeight(groundHit.point.y);
            if (safeHeight <= position.y + GroundDroneCollisionSkin)
                return position;

            position.y = safeHeight;
            _groundDroneVerticalVelocity = 0f;
            _groundDroneGrounded = true;
            return position;
        }

        private bool IsGroundDroneOverlappingCollider(
            Collider collider,
            int overlapCount)
        {
            for (int i = 0; i < overlapCount; i++)
            {
                if (_groundDroneOverlapColliders[i] == collider)
                    return true;
            }

            return false;
        }

        private bool TryFindGroundDroneSurface(
            Vector3 position,
            float maximumDistance,
            out RaycastHit closestHit)
        {
            closestHit = default(RaycastHit);
            int hitCount = Physics.RaycastNonAlloc(
                position + Vector3.up * GroundDroneProbeUp,
                Vector3.down,
                _fpvCollisionHits,
                maximumDistance + GroundDroneProbeUp,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            bool foundGround = false;
            float closestDistance = float.PositiveInfinity;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = _fpvCollisionHits[i];
                if (IsFpvCollisionCollider(hit.collider) ||
                    hit.normal.y < GroundDroneMinimumWalkableNormalY ||
                    hit.distance >= closestDistance)
                {
                    continue;
                }

                closestHit = hit;
                closestDistance = hit.distance;
                foundGround = true;
            }

            return foundGround;
        }

        private bool TryGetGroundDroneVerticalHit(
            Vector3 position,
            Vector3 direction,
            float distance,
            out RaycastHit closestHit)
        {
            closestHit = default(RaycastHit);
            int hitCount = Physics.BoxCastNonAlloc(
                position,
                GetFpvCollisionHalfExtents(),
                direction,
                _fpvCollisionHits,
                Quaternion.Euler(0f, _groundDroneYaw, 0f),
                distance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            bool foundHit = false;
            float closestDistance = float.PositiveInfinity;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = _fpvCollisionHits[i];
                if (IsFpvCollisionCollider(hit.collider) ||
                    Vector3.Dot(direction, hit.normal) >= -0.001f ||
                    hit.distance >= closestDistance)
                {
                    continue;
                }

                closestHit = hit;
                closestDistance = hit.distance;
                foundHit = true;
            }

            return foundHit;
        }
    }
}
