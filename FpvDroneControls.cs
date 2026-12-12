using System;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BetterFlyCamControls
{
    public sealed partial class BetterFlyCamControlsMod
    {
        private const float DefaultFpvAcceleration = 18f;
        private const float MinimumFpvAcceleration = 0.5f;
        private const float MaximumFpvAcceleration = 120f;
        private const float DefaultFpvMaxSpeed = 30f;
        private const float MinimumFpvMaxSpeed = 5f;
        private const float MaximumFpvMaxSpeed = 80f;
        private const float DefaultFpvDrag = 1.5f;
        private const float MinimumFpvDrag = 0f;
        private const float MaximumFpvDrag = 8f;
        private const float DefaultFpvMaxTilt = 45f;
        private const float MinimumFpvMaxTilt = 10f;
        private const float MaximumFpvMaxTilt = 360f;
        private const float DefaultFpvTurnRate = 120f;
        private const float MinimumFpvTurnRate = 30f;
        private const float MaximumFpvTurnRate = 720f;
        private const float DefaultFpvGravity = 9.81f;
        private const float MinimumFpvGravity = 0f;
        private const float MaximumFpvGravity = 100f;
        private const float DefaultFpvCollisionScale = 0.6f;
        private const float MinimumFpvCollisionScale = 0.05f;
        private const float MaximumFpvCollisionScale = 2f;
        private const float FpvCollisionSkin = 0.02f;
        private const float FpvCollisionRestitution = 0.15f;
        private const float FpvGroundRecoveryDistance = 0.2f;
        private const float FpvHorizontalCollisionScale = 0.25f;
        private const float MinimumFpvCollisionHalfExtent = 0.05f;
        private const float FpvStickDeadzone = 0.12f;
        private const float FpvMouseSensitivityScale = 0.0015f;

        private MelonPreferences_Entry<float> _fpvAccelerationEntry;
        private MelonPreferences_Entry<float> _fpvMaxSpeedEntry;
        private MelonPreferences_Entry<float> _fpvDragEntry;
        private MelonPreferences_Entry<float> _fpvMaxTiltEntry;
        private MelonPreferences_Entry<float> _fpvTurnRateEntry;
        private MelonPreferences_Entry<float> _fpvGravityEntry;
        private MelonPreferences_Entry<float> _fpvCollisionScaleEntry;
        private MelonPreferences_Entry<bool> _fpvSelfLevelEntry;
        private MelonPreferences_Entry<bool> _fpvAttitudeHudEntry;
        private MelonPreferences_Entry<bool> _fpvJetHudEntry;

        private bool _fpvModeEnabled;
        private bool _fpvSelfLevel;
        private bool _fpvAttitudeHudEnabled;
        private bool _fpvJetHudEnabled;
        private float _fpvAcceleration = DefaultFpvAcceleration;
        private float _fpvMaxSpeed = DefaultFpvMaxSpeed;
        private float _fpvDrag = DefaultFpvDrag;
        private float _fpvMaxTilt = DefaultFpvMaxTilt;
        private float _fpvTurnRate = DefaultFpvTurnRate;
        private float _fpvGravity = DefaultFpvGravity;
        private float _fpvCollisionScale = DefaultFpvCollisionScale;
        private bool _fpvHasState;
        private Vector3 _fpvPosition;
        private Vector3 _fpvVelocity;
        private float _fpvYaw;
        private float _fpvPitch;
        private float _fpvRoll;
        private readonly RaycastHit[] _fpvCollisionHits = new RaycastHit[32];

        private RectTransform _fpvPage;
        private Button _fpvTabButton;
        private bool _fpvTabActive;
        private Button _fpvModeButton;
        private Text _fpvModeButtonText;
        private Text _fpvStatusText;
        private Text _fpvAccelerationValue;
        private Text _fpvMaxSpeedValue;
        private Text _fpvDragValue;
        private Text _fpvMaxTiltValue;
        private Text _fpvTurnRateValue;
        private Text _fpvGravityValue;
        private Text _fpvCollisionScaleValue;
        private Text _fpvSelfLevelButtonText;
        private Text _fpvAttitudeHudButtonText;
        private Text _fpvJetHudButtonText;
        private Slider _fpvAccelerationSlider;
        private Slider _fpvMaxSpeedSlider;
        private Slider _fpvDragSlider;
        private Slider _fpvMaxTiltSlider;
        private Slider _fpvTurnRateSlider;
        private Slider _fpvGravitySlider;
        private Slider _fpvCollisionScaleSlider;

        private void LoadFpvDronePreferences()
        {
            _fpvAccelerationEntry = _preferences.CreateEntry<float>(
                "FpvAcceleration",
                DefaultFpvAcceleration,
                "FPV acceleration",
                "Drone thrust acceleration in units per second squared.",
                false,
                false,
                null,
                null);
            _fpvMaxSpeedEntry = _preferences.CreateEntry<float>(
                "FpvMaxSpeed",
                DefaultFpvMaxSpeed,
                "FPV maximum speed",
                "Maximum drone movement speed.",
                false,
                false,
                null,
                null);
            _fpvDragEntry = _preferences.CreateEntry<float>(
                "FpvDrag",
                DefaultFpvDrag,
                "FPV drag",
                "How quickly the drone slows when thrust is released.",
                false,
                false,
                null,
                null);
            _fpvMaxTiltEntry = _preferences.CreateEntry<float>(
                "FpvMaxTilt",
                DefaultFpvMaxTilt,
                "FPV maximum tilt",
                "Pitch and roll limit in degrees; set to 360 for continuous flips.",
                false,
                false,
                null,
                null);
            _fpvTurnRateEntry = _preferences.CreateEntry<float>(
                "FpvTurnRate",
                DefaultFpvTurnRate,
                "FPV turn rate",
                "Pitch, roll, and yaw rotation speed in degrees per second.",
                false,
                false,
                null,
                null);
            _fpvGravityEntry = _preferences.CreateEntry<float>(
                "FpvGravity",
                DefaultFpvGravity,
                "FPV gravity",
                "World-down acceleration in units per second squared.",
                false,
                false,
                null,
                null);
            _fpvCollisionScaleEntry = _preferences.CreateEntry<float>(
                "FpvCollisionScale",
                DefaultFpvCollisionScale,
                "FPV collision cube scale",
                "Collision cube size relative to the flycam transform scale.",
                false,
                false,
                null,
                null);
            _fpvSelfLevelEntry = _preferences.CreateEntry<bool>(
                "FpvSelfLevel",
                false,
                "FPV self-level",
                "Ease pitch and roll back to level when the stick is released.",
                false,
                false,
                null,
                null);
            _fpvAttitudeHudEntry = _preferences.CreateEntry<bool>(
                "FpvAttitudeHudEnabled",
                false,
                "FPV attitude HUD",
                "Show yaw, pitch, and roll while FPV mode is enabled.",
                false,
                false,
                null,
                null);
            _fpvJetHudEntry = _preferences.CreateEntry<bool>(
                "FpvJetHudEnabled",
                false,
                "FPV jet HUD",
                "Show a helmet-style flight overlay while FPV mode is enabled.",
                false,
                false,
                null,
                null);

            _fpvModeEnabled = false;
            _fpvAcceleration = ReadFloatPreference(
                _fpvAccelerationEntry.Value,
                DefaultFpvAcceleration,
                MinimumFpvAcceleration,
                MaximumFpvAcceleration,
                "FPV acceleration");
            _fpvMaxSpeed = ReadFloatPreference(
                _fpvMaxSpeedEntry.Value,
                DefaultFpvMaxSpeed,
                MinimumFpvMaxSpeed,
                MaximumFpvMaxSpeed,
                "FPV maximum speed");
            _fpvDrag = ReadFloatPreference(
                _fpvDragEntry.Value,
                DefaultFpvDrag,
                MinimumFpvDrag,
                MaximumFpvDrag,
                "FPV drag");
            _fpvMaxTilt = ReadFloatPreference(
                _fpvMaxTiltEntry.Value,
                DefaultFpvMaxTilt,
                MinimumFpvMaxTilt,
                MaximumFpvMaxTilt,
                "FPV maximum tilt");
            _fpvTurnRate = ReadFloatPreference(
                _fpvTurnRateEntry.Value,
                DefaultFpvTurnRate,
                MinimumFpvTurnRate,
                MaximumFpvTurnRate,
                "FPV turn rate");
            _fpvGravity = ReadFloatPreference(
                _fpvGravityEntry.Value,
                DefaultFpvGravity,
                MinimumFpvGravity,
                MaximumFpvGravity,
                "FPV gravity");
            _fpvCollisionScale = ReadFloatPreference(
                _fpvCollisionScaleEntry.Value,
                DefaultFpvCollisionScale,
                MinimumFpvCollisionScale,
                MaximumFpvCollisionScale,
                "FPV collision cube scale");
            _fpvSelfLevel = _fpvSelfLevelEntry.Value;
            _fpvAttitudeHudEnabled = _fpvAttitudeHudEntry.Value;
            _fpvJetHudEnabled = _fpvJetHudEntry.Value;
            LoadGroundDronePreferences();
        }

        private void SaveFpvDronePreferences()
        {
            if (_fpvAccelerationEntry == null)
                return;

            _fpvAccelerationEntry.Value = _fpvAcceleration;
            _fpvMaxSpeedEntry.Value = _fpvMaxSpeed;
            _fpvDragEntry.Value = _fpvDrag;
            _fpvMaxTiltEntry.Value = _fpvMaxTilt;
            _fpvTurnRateEntry.Value = _fpvTurnRate;
            _fpvGravityEntry.Value = _fpvGravity;
            _fpvCollisionScaleEntry.Value = _fpvCollisionScale;
            _fpvSelfLevelEntry.Value = _fpvSelfLevel;
            _fpvAttitudeHudEntry.Value = _fpvAttitudeHudEnabled;
            _fpvJetHudEntry.Value = _fpvJetHudEnabled;
            SaveGroundDronePreferences();
        }

        private void ConfigureFpvDrone()
        {
            PatchFlyCamProperty(
                _flyCamPlayerType,
                "ClimbSpeed",
                typeof(float),
                "FpvClimbSpeedPostfix");

            Type locomotionType = AccessTools.TypeByName("FlyCamLocomotionController");
            MethodInfo update = locomotionType == null
                ? null
                : AccessTools.Method(locomotionType, "Update");
            MethodInfo updatePrefix = GetPatchMethod("FpvLocomotionUpdatePrefix");
            MethodInfo updatePostfix = GetPatchMethod("FpvLocomotionUpdatePostfix");
            if (update == null || updatePrefix == null || updatePostfix == null)
                throw new MissingMethodException("Could not resolve flycam movement for FPV mode.");

            _harmony.Patch(
                update,
                new HarmonyMethod(updatePrefix),
                new HarmonyMethod(updatePostfix),
                null,
                null,
                null);
        }

        private static void FpvClimbSpeedPostfix(
            object __instance,
            ref float __result)
        {
            if (_instance == null ||
                !_instance.IsLocalFlyCamComponent(__instance))
                return;

            __result = _instance._movementEnabled &&
                !_instance._menuOpen &&
                !_instance._flightPathPlaying &&
                !_instance._fpvModeEnabled &&
                !_instance._groundDroneModeEnabled &&
                _instance._targetCameraMode == TargetCameraMode.Off
                ? _instance._movementSpeed
                : 0f;
        }

        private static Gamepad GetFlyCamGamepad()
        {
            return _instance != null &&
                (_instance._fpvModeEnabled ||
                    _instance._groundDroneModeEnabled)
                ? Gamepad.current
                : null;
        }

        private static bool FpvLocomotionUpdatePrefix(object __instance)
        {
            if (_instance == null ||
                !_instance.IsLocalFlyCamComponent(__instance))
                return true;

            bool runOriginal =
                !_instance._fpvModeEnabled &&
                !_instance._groundDroneModeEnabled &&
                _instance._targetCameraMode == TargetCameraMode.Off;
            if (runOriginal &&
                _instance._thirdPersonCameraEnabled &&
                _instance._movementEnabled &&
                !_instance._menuOpen &&
                !_instance._flightPathPlaying &&
                _instance._flyCamPlayerTransform != null)
            {
                _instance._thirdPersonMovementOriginalRotation =
                    _instance._flyCamPlayerTransform.rotation;
                _instance._thirdPersonMovementRotationOverridden = true;
                _instance._flyCamPlayerTransform.rotation = Quaternion.Euler(
                    0f,
                    _instance.GetThirdPersonCameraForwardYaw(),
                    0f);
            }

            return runOriginal;
        }

        private static void FpvLocomotionUpdatePostfix(object __instance)
        {
            if (_instance == null ||
                !_instance.IsLocalFlyCamComponent(__instance) ||
                !_instance._thirdPersonMovementRotationOverridden)
            {
                return;
            }

            _instance._thirdPersonMovementRotationOverridden = false;
            if (_instance._flyCamPlayerTransform != null)
            {
                _instance._flyCamPlayerTransform.rotation =
                    _instance._thirdPersonMovementOriginalRotation;
            }
        }

        private void ToggleFpvMode()
        {
            _fpvModeEnabled = !_fpvModeEnabled;
            if (_fpvModeEnabled)
            {
                _groundDroneModeEnabled = false;
                _groundDroneHasState = false;
            }
            SetNonVrControllerBindingsSuppressed(
                !_fpvModeEnabled &&
                    !_groundDroneModeEnabled);
            _fpvVelocity = Vector3.zero;
            _fpvHasState = false;
            if (_fpvModeEnabled)
            {
                ClearTargetCameraLock();
                EnsureLocalFlyCamPlayer();
                SetStatus("FPV on; normal movement off. Left stick: throttle/yaw; right stick: pitch/roll.");
            }
            else
            {
                SetStatus("FPV drone mode disabled.");
            }

            RefreshFpvDroneUi();
            RefreshGroundDroneUi();
            MarkSettingsDirty();
        }

        private void ToggleFpvSelfLevel()
        {
            _fpvSelfLevel = !_fpvSelfLevel;
            _fpvSelfLevelEntry.Value = _fpvSelfLevel;
            SetStatus(_fpvSelfLevel
                ? "FPV self-level enabled."
                : "FPV self-level disabled.");
            RefreshFpvDroneUi();
            MarkSettingsDirty();
        }

        private void ToggleFpvAttitudeHud()
        {
            _fpvAttitudeHudEnabled = !_fpvAttitudeHudEnabled;
            _fpvAttitudeHudEntry.Value = _fpvAttitudeHudEnabled;
            SetStatus(_fpvAttitudeHudEnabled
                ? "FPV attitude HUD enabled; visible only while FPV mode is on."
                : "FPV attitude HUD disabled.");
            RefreshFpvDroneUi();
            MarkSettingsDirty();
        }

        private void ToggleFpvJetHud()
        {
            _fpvJetHudEnabled = !_fpvJetHudEnabled;
            _fpvJetHudEntry.Value = _fpvJetHudEnabled;
            SetStatus(_fpvJetHudEnabled
                ? "FPV jet HUD enabled; visible only while FPV mode is on."
                : "FPV jet HUD disabled.");
            RefreshFpvDroneUi();
            MarkSettingsDirty();
        }

        private void ResetFpvDroneAttitude()
        {
            EnsureLocalFlyCamPlayer();
            if (_flyCamPlayerTransform != null)
            {
                Vector3 euler = _flyCamPlayerTransform.rotation.eulerAngles;
                _fpvYaw = euler.y;
                _fpvPitch = NormalizeFpvAngle(euler.x);
                _fpvRoll = 0f;
                _fpvVelocity = Vector3.zero;
                _fpvPosition = _flyCamPlayerTransform.position;
                _fpvHasState = true;
                _flyCamPlayerTransform.rotation = Quaternion.Euler(
                    _fpvPitch,
                    _fpvYaw,
                    _fpvRoll);
            }
            SetStatus("FPV attitude leveled and velocity cleared.");
        }

        private void ResetFpvDroneSettings()
        {
            _fpvModeEnabled = false;
            SetNonVrControllerBindingsSuppressed(
                !_groundDroneModeEnabled);
            _fpvSelfLevel = false;
            _fpvAttitudeHudEnabled = false;
            _fpvJetHudEnabled = false;
            _fpvAcceleration = DefaultFpvAcceleration;
            _fpvMaxSpeed = DefaultFpvMaxSpeed;
            _fpvDrag = DefaultFpvDrag;
            _fpvMaxTilt = DefaultFpvMaxTilt;
            _fpvTurnRate = DefaultFpvTurnRate;
            _fpvGravity = DefaultFpvGravity;
            _fpvCollisionScale = DefaultFpvCollisionScale;
            _fpvVelocity = Vector3.zero;
            _fpvHasState = false;

            if (_fpvAccelerationEntry != null)
            {
                _fpvAccelerationEntry.Value = _fpvAcceleration;
                _fpvMaxSpeedEntry.Value = _fpvMaxSpeed;
                _fpvDragEntry.Value = _fpvDrag;
                _fpvMaxTiltEntry.Value = _fpvMaxTilt;
                _fpvTurnRateEntry.Value = _fpvTurnRate;
                _fpvGravityEntry.Value = _fpvGravity;
                _fpvCollisionScaleEntry.Value = _fpvCollisionScale;
                _fpvSelfLevelEntry.Value = _fpvSelfLevel;
                _fpvAttitudeHudEntry.Value = _fpvAttitudeHudEnabled;
                _fpvJetHudEntry.Value = _fpvJetHudEnabled;
                SaveGroundDronePreferences();
            }

            RefreshFpvDroneUi();
            RefreshGroundDroneUi();
            MarkSettingsDirty();
            SavePreferences();
        }

        private void RestoreFpvDrone()
        {
            _fpvVelocity = Vector3.zero;
            _fpvHasState = false;
            RestoreGroundDrone();
        }

        private void SetFpvDroneTab()
        {
            SetControlsTab(3);
        }

        private void OnFpvAccelerationChanged(float value)
        {
            _fpvAcceleration = Mathf.Clamp(
                value,
                MinimumFpvAcceleration,
                MaximumFpvAcceleration);
            RefreshFpvDroneUi();
            MarkSettingsDirty();
        }

        private void OnFpvMaxSpeedChanged(float value)
        {
            _fpvMaxSpeed = Mathf.Clamp(
                value,
                MinimumFpvMaxSpeed,
                MaximumFpvMaxSpeed);
            RefreshFpvDroneUi();
            MarkSettingsDirty();
        }

        private void OnFpvDragChanged(float value)
        {
            _fpvDrag = Mathf.Clamp(value, MinimumFpvDrag, MaximumFpvDrag);
            RefreshFpvDroneUi();
            MarkSettingsDirty();
        }

        private void OnFpvMaxTiltChanged(float value)
        {
            _fpvMaxTilt = Mathf.Clamp(
                value,
                MinimumFpvMaxTilt,
                MaximumFpvMaxTilt);
            _fpvPitch = ApplyFpvTiltLimit(_fpvPitch);
            _fpvRoll = ApplyFpvTiltLimit(_fpvRoll);
            RefreshFpvDroneUi();
            MarkSettingsDirty();
        }

        private void OnFpvTurnRateChanged(float value)
        {
            _fpvTurnRate = Mathf.Clamp(
                value,
                MinimumFpvTurnRate,
                MaximumFpvTurnRate);
            RefreshFpvDroneUi();
            MarkSettingsDirty();
        }

        private void OnFpvGravityChanged(float value)
        {
            _fpvGravity = Mathf.Clamp(
                value,
                MinimumFpvGravity,
                MaximumFpvGravity);
            RefreshFpvDroneUi();
            MarkSettingsDirty();
        }

        private void OnFpvCollisionScaleChanged(float value)
        {
            _fpvCollisionScale = Mathf.Clamp(
                value,
                MinimumFpvCollisionScale,
                MaximumFpvCollisionScale);
            RefreshFpvDroneUi();
            MarkSettingsDirty();
        }

        private void RefreshFpvDroneUi()
        {
            if (_fpvAccelerationSlider != null &&
                !Mathf.Approximately(_fpvAccelerationSlider.value, _fpvAcceleration))
            {
                _fpvAccelerationSlider.value = _fpvAcceleration;
            }
            if (_fpvMaxSpeedSlider != null &&
                !Mathf.Approximately(_fpvMaxSpeedSlider.value, _fpvMaxSpeed))
            {
                _fpvMaxSpeedSlider.value = _fpvMaxSpeed;
            }
            if (_fpvDragSlider != null &&
                !Mathf.Approximately(_fpvDragSlider.value, _fpvDrag))
            {
                _fpvDragSlider.value = _fpvDrag;
            }
            if (_fpvMaxTiltSlider != null &&
                !Mathf.Approximately(_fpvMaxTiltSlider.value, _fpvMaxTilt))
            {
                _fpvMaxTiltSlider.value = _fpvMaxTilt;
            }
            if (_fpvTurnRateSlider != null &&
                !Mathf.Approximately(_fpvTurnRateSlider.value, _fpvTurnRate))
            {
                _fpvTurnRateSlider.value = _fpvTurnRate;
            }
            if (_fpvGravitySlider != null &&
                !Mathf.Approximately(_fpvGravitySlider.value, _fpvGravity))
            {
                _fpvGravitySlider.value = _fpvGravity;
            }
            if (_fpvCollisionScaleSlider != null &&
                !Mathf.Approximately(_fpvCollisionScaleSlider.value, _fpvCollisionScale))
            {
                _fpvCollisionScaleSlider.value = _fpvCollisionScale;
            }

            if (_fpvModeButtonText != null)
            {
                _fpvModeButtonText.text = _fpvModeEnabled
                    ? "FPV Drone Mode: ON"
                    : "FPV Drone Mode: OFF";
            }
            if (_fpvAccelerationValue != null)
            {
                _fpvAccelerationValue.text =
                    _fpvAcceleration.ToString("0.0", CultureInfo.InvariantCulture);
            }
            if (_fpvMaxSpeedValue != null)
            {
                _fpvMaxSpeedValue.text =
                    _fpvMaxSpeed.ToString("0", CultureInfo.InvariantCulture) + " m/s";
            }
            if (_fpvDragValue != null)
            {
                _fpvDragValue.text = _fpvDrag.ToString("0.0", CultureInfo.InvariantCulture);
            }
            if (_fpvMaxTiltValue != null)
            {
                _fpvMaxTiltValue.text =
                    _fpvMaxTilt.ToString("0", CultureInfo.InvariantCulture) + "°";
            }
            if (_fpvTurnRateValue != null)
            {
                _fpvTurnRateValue.text =
                    _fpvTurnRate.ToString("0", CultureInfo.InvariantCulture) + "°/s";
            }
            if (_fpvGravityValue != null)
            {
                _fpvGravityValue.text =
                    _fpvGravity.ToString("0.0", CultureInfo.InvariantCulture) + " m/s^2";
            }
            if (_fpvCollisionScaleValue != null)
            {
                _fpvCollisionScaleValue.text =
                    _fpvCollisionScale.ToString("0.00", CultureInfo.InvariantCulture) + "x";
            }
            if (_fpvSelfLevelButtonText != null)
            {
                _fpvSelfLevelButtonText.text = _fpvSelfLevel
                    ? "Self-level: ON"
                    : "Self-level: OFF";
            }
            if (_fpvAttitudeHudButtonText != null)
            {
                _fpvAttitudeHudButtonText.text = _fpvAttitudeHudEnabled
                    ? "Attitude HUD: ON"
                    : "Attitude HUD: OFF";
            }
            if (_fpvJetHudButtonText != null)
            {
                _fpvJetHudButtonText.text = _fpvJetHudEnabled
                    ? "Jet Helmet HUD: ON"
                    : "Jet Helmet HUD: OFF";
            }
        }

        private void BuildFpvDroneUi(Transform parent)
        {
            CreateText(
                parent,
                "FPV Instructions",
                "Controls: left stick throttle/yaw; right stick pitch/roll; shoulders or Q/E vertical. For continuous flips, set pitch/roll to 360° and raise turn rate.",
                12f,
                0f,
                612f,
                40f,
                14,
                TextAnchor.MiddleCenter);

            _fpvModeButton = CreateButton(
                parent,
                "FPV Drone Mode Toggle",
                "FPV Drone Mode",
                12f,
                48f,
                612f,
                38f,
                ToggleFpvMode);
            _fpvModeButtonText = _fpvModeButton.GetComponentInChildren<Text>();

            CreateText(parent, "FPV Acceleration Label", "Acceleration", 12f, 98f, 250f, 22f, 15, TextAnchor.MiddleLeft);
            _fpvAccelerationValue = CreateText(parent, "FPV Acceleration Value", string.Empty, 492f, 98f, 132f, 22f, 15, TextAnchor.MiddleRight);
            _fpvAccelerationSlider = CreateSlider(
                parent,
                "FPV Acceleration Slider",
                12f,
                120f,
                612f,
                26f,
                MinimumFpvAcceleration,
                MaximumFpvAcceleration,
                _fpvAcceleration,
                OnFpvAccelerationChanged);

            CreateText(parent, "FPV Maximum Speed Label", "Maximum speed", 12f, 154f, 250f, 22f, 15, TextAnchor.MiddleLeft);
            _fpvMaxSpeedValue = CreateText(parent, "FPV Maximum Speed Value", string.Empty, 492f, 154f, 132f, 22f, 15, TextAnchor.MiddleRight);
            _fpvMaxSpeedSlider = CreateSlider(
                parent,
                "FPV Maximum Speed Slider",
                12f,
                176f,
                612f,
                26f,
                MinimumFpvMaxSpeed,
                MaximumFpvMaxSpeed,
                _fpvMaxSpeed,
                OnFpvMaxSpeedChanged);

            CreateText(parent, "FPV Drag Label", "Drag / braking", 12f, 210f, 250f, 22f, 15, TextAnchor.MiddleLeft);
            _fpvDragValue = CreateText(parent, "FPV Drag Value", string.Empty, 492f, 210f, 132f, 22f, 15, TextAnchor.MiddleRight);
            _fpvDragSlider = CreateSlider(
                parent,
                "FPV Drag Slider",
                12f,
                232f,
                612f,
                26f,
                MinimumFpvDrag,
                MaximumFpvDrag,
                _fpvDrag,
                OnFpvDragChanged);

            CreateText(parent, "FPV Maximum Tilt Label", "Pitch / roll limit (360 = spins)", 12f, 266f, 330f, 22f, 15, TextAnchor.MiddleLeft);
            _fpvMaxTiltValue = CreateText(parent, "FPV Maximum Tilt Value", string.Empty, 492f, 266f, 132f, 22f, 15, TextAnchor.MiddleRight);
            _fpvMaxTiltSlider = CreateSlider(
                parent,
                "FPV Maximum Tilt Slider",
                12f,
                288f,
                612f,
                26f,
                MinimumFpvMaxTilt,
                MaximumFpvMaxTilt,
                _fpvMaxTilt,
                OnFpvMaxTiltChanged);

            CreateText(parent, "FPV Turn Rate Label", "Turn rate", 12f, 322f, 250f, 22f, 15, TextAnchor.MiddleLeft);
            _fpvTurnRateValue = CreateText(parent, "FPV Turn Rate Value", string.Empty, 492f, 322f, 132f, 22f, 15, TextAnchor.MiddleRight);
            _fpvTurnRateSlider = CreateSlider(
                parent,
                "FPV Turn Rate Slider",
                12f,
                344f,
                612f,
                26f,
                MinimumFpvTurnRate,
                MaximumFpvTurnRate,
                _fpvTurnRate,
                OnFpvTurnRateChanged);

            _fpvSelfLevelButtonText = CreateButton(
                parent,
                "FPV Self Level Toggle",
                string.Empty,
                12f,
                388f,
                300f,
                36f,
                ToggleFpvSelfLevel).GetComponentInChildren<Text>();
            CreateButton(
                parent,
                "Reset FPV Attitude",
                "Level / brake",
                324f,
                388f,
                300f,
                36f,
                ResetFpvDroneAttitude);

            _fpvStatusText = CreateText(
                parent,
                "FPV Drone Status",
                string.Empty,
                12f,
                446f,
                612f,
                44f,
                14,
                TextAnchor.MiddleCenter);

            CreateText(parent, "FPV Gravity Label", "Gravity", 12f, 492f, 250f, 22f, 15, TextAnchor.MiddleLeft);
            _fpvGravityValue = CreateText(parent, "FPV Gravity Value", string.Empty, 492f, 492f, 132f, 22f, 15, TextAnchor.MiddleRight);
            _fpvGravitySlider = CreateSlider(
                parent,
                "FPV Gravity Slider",
                12f,
                514f,
                612f,
                26f,
                MinimumFpvGravity,
                MaximumFpvGravity,
                _fpvGravity,
                OnFpvGravityChanged);

            CreateText(parent, "FPV Collision Scale Label", "Collision cube size (flycam scale)", 12f, 550f, 380f, 22f, 15, TextAnchor.MiddleLeft);
            _fpvCollisionScaleValue = CreateText(parent, "FPV Collision Scale Value", string.Empty, 492f, 550f, 132f, 22f, 15, TextAnchor.MiddleRight);
            _fpvCollisionScaleSlider = CreateSlider(
                parent,
                "FPV Collision Scale Slider",
                12f,
                572f,
                612f,
                26f,
                MinimumFpvCollisionScale,
                MaximumFpvCollisionScale,
                _fpvCollisionScale,
                OnFpvCollisionScaleChanged);

            _fpvAttitudeHudButtonText = CreateButton(
                parent,
                "FPV Attitude HUD Toggle",
                string.Empty,
                12f,
                606f,
                300f,
                32f,
                ToggleFpvAttitudeHud).GetComponentInChildren<Text>();
            _fpvJetHudButtonText = CreateButton(
                parent,
                "FPV Jet Helmet HUD Toggle",
                string.Empty,
                324f,
                606f,
                300f,
                32f,
                ToggleFpvJetHud).GetComponentInChildren<Text>();

            CreateButton(
                parent,
                "Reset FPV Settings",
                "Reset FPV settings",
                138f,
                646f,
                170f,
                40f,
                ResetFpvDroneSettings);
            CreateButton(
                parent,
                "Close FPV Drone",
                "Close",
                328f,
                646f,
                170f,
                40f,
                delegate { SetMenuOpen(false); });
            RefreshFpvDroneUi();
        }

        private void UpdateFpvDrone()
        {
            if (!_fpvModeEnabled)
                return;

            if (_flightPathPlaying)
            {
                _fpvVelocity = Vector3.zero;
                _fpvHasState = false;
                return;
            }

            if (_flyCamPlayerTransform == null)
                return;

            if (_menuOpen || !_movementEnabled)
            {
                _fpvVelocity = Vector3.zero;
                _fpvPosition = _flyCamPlayerTransform.position;
                Vector3 pausedEuler = _flyCamPlayerTransform.rotation.eulerAngles;
                _fpvYaw = pausedEuler.y;
                _fpvPitch = NormalizeFpvAngle(pausedEuler.x);
                _fpvRoll = NormalizeFpvAngle(pausedEuler.z);
                _fpvHasState = true;
                return;
            }

            if (!_fpvHasState)
            {
                _fpvPosition = _flyCamPlayerTransform.position;
                Vector3 euler = _flyCamPlayerTransform.rotation.eulerAngles;
                _fpvYaw = euler.y;
                _fpvPitch = NormalizeFpvAngle(euler.x);
                _fpvRoll = NormalizeFpvAngle(euler.z);
                _fpvVelocity = Vector3.zero;
                _fpvHasState = true;
            }

            float deltaTime = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (deltaTime <= 0f)
                return;

            float throttle;
            float yawInput;
            float pitchInput;
            float rollInput;
            float verticalInput;
            Vector2 mouseLook;
            ReadFpvControls(
                out throttle,
                out yawInput,
                out pitchInput,
                out rollInput,
                out verticalInput,
                out mouseLook);

            float rotationStep = _fpvTurnRate * deltaTime;
            _fpvYaw = Mathf.Repeat(
                _fpvYaw + (yawInput * rotationStep) +
                    (mouseLook.x * _sensitivity * FpvMouseSensitivityScale),
                360f);
            _fpvPitch = ApplyFpvTiltLimit(
                _fpvPitch - (pitchInput * rotationStep) -
                    (mouseLook.y * _sensitivity * FpvMouseSensitivityScale));
            _fpvRoll = ApplyFpvTiltLimit(
                _fpvRoll - (rollInput * rotationStep));

            if (_fpvSelfLevel)
            {
                if (Mathf.Abs(pitchInput) < FpvStickDeadzone &&
                    Mathf.Abs(mouseLook.y) < 0.01f)
                {
                    _fpvPitch = Mathf.MoveTowards(
                        _fpvPitch,
                        0f,
                        _fpvTurnRate * deltaTime * 0.5f);
                }
                if (Mathf.Abs(rollInput) < FpvStickDeadzone)
                {
                    _fpvRoll = Mathf.MoveTowards(
                        _fpvRoll,
                        0f,
                        _fpvTurnRate * deltaTime * 0.5f);
                }
            }

            Quaternion rotation = Quaternion.Euler(_fpvPitch, _fpvYaw, _fpvRoll);
            Vector3 droneUp = rotation * Vector3.up;
            Vector3 verticalDirection = _alternateAscendDescend
                ? Vector3.up
                : droneUp;
            _fpvVelocity += droneUp * throttle * _fpvAcceleration * deltaTime;
            _fpvVelocity += verticalDirection * verticalInput * _fpvAcceleration * deltaTime;
            _fpvVelocity += Vector3.down * _fpvGravity * deltaTime;
            _fpvVelocity = Vector3.Lerp(
                _fpvVelocity,
                Vector3.zero,
                Mathf.Clamp01(_fpvDrag * deltaTime));

            float speed = _fpvVelocity.magnitude;
            if (speed > _fpvMaxSpeed)
                _fpvVelocity = (_fpvVelocity / speed) * _fpvMaxSpeed;

            Vector3 displacement = _fpvVelocity * deltaTime;
            Vector3 nextPosition = _fpvPosition + displacement;
            if (displacement.sqrMagnitude > 0.000001f)
            {
                RaycastHit collisionHit;
                Vector3 direction = displacement.normalized;
                if (TryGetFpvCollisionHit(
                    _fpvPosition,
                    direction,
                    displacement.magnitude,
                    rotation,
                    out collisionHit))
                {
                    float travelDistance = Mathf.Max(
                        collisionHit.distance - FpvCollisionSkin,
                        0f);
                    nextPosition = _fpvPosition + direction * travelDistance;
                    float inwardVelocity = Vector3.Dot(
                        _fpvVelocity,
                        collisionHit.normal);
                    if (inwardVelocity < 0f)
                    {
                        float restitution = collisionHit.normal.y > 0.5f
                            ? 0f
                            : FpvCollisionRestitution;
                        _fpvVelocity -= collisionHit.normal *
                            inwardVelocity *
                            (1f + restitution);
                    }

                    float collisionFraction = Mathf.Clamp01(
                        collisionHit.distance / displacement.magnitude);
                    float remainingTime = deltaTime * (1f - collisionFraction);
                    Vector3 remainingDisplacement = _fpvVelocity * remainingTime;
                    float remainingIntoSurface = Vector3.Dot(
                        remainingDisplacement,
                        collisionHit.normal);
                    if (remainingIntoSurface < 0f)
                    {
                        remainingDisplacement -=
                            collisionHit.normal * remainingIntoSurface;
                    }

                    if (remainingDisplacement.sqrMagnitude > 0.000001f)
                    {
                        RaycastHit slideHit;
                        Vector3 slideDirection = remainingDisplacement.normalized;
                        if (TryGetFpvCollisionHit(
                            nextPosition,
                            slideDirection,
                            remainingDisplacement.magnitude,
                            rotation,
                            out slideHit))
                        {
                            float slideDistance = Mathf.Max(
                                slideHit.distance - FpvCollisionSkin,
                                0f);
                            nextPosition += slideDirection * slideDistance;
                            float slideInwardVelocity = Vector3.Dot(
                                _fpvVelocity,
                                slideHit.normal);
                            if (slideInwardVelocity < 0f)
                            {
                                float restitution = slideHit.normal.y > 0.5f
                                    ? 0f
                                    : FpvCollisionRestitution;
                                _fpvVelocity -= slideHit.normal *
                                    slideInwardVelocity *
                                    (1f + restitution);
                            }
                        }
                        else
                        {
                            nextPosition += remainingDisplacement;
                        }
                    }
                }
            }

            nextPosition = ResolveFpvGroundContact(nextPosition, rotation);
            _fpvPosition = nextPosition;
            _flyCamPlayerTransform.SetPositionAndRotation(_fpvPosition, rotation);
        }

        private Vector3 ResolveFpvGroundContact(
            Vector3 position,
            Quaternion rotation)
        {
            Vector3 halfExtents = GetFpvCollisionHalfExtents();
            Vector3 probeCenter = position + Vector3.up *
                (halfExtents.y + FpvGroundRecoveryDistance + FpvCollisionSkin);
            int hitCount = Physics.BoxCastNonAlloc(
                probeCenter,
                halfExtents,
                Vector3.down,
                _fpvCollisionHits,
                rotation,
                FpvGroundRecoveryDistance + halfExtents.y + FpvCollisionSkin * 2f,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            RaycastHit groundHit = default(RaycastHit);
            float closestDistance = float.PositiveInfinity;
            bool foundGround = false;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = _fpvCollisionHits[i];
                if (IsFpvCollisionCollider(hit.collider) ||
                    hit.normal.y <= 0.5f ||
                    hit.distance >= closestDistance)
                {
                    continue;
                }

                groundHit = hit;
                closestDistance = hit.distance;
                foundGround = true;
            }

            if (!foundGround)
                return position;

            float safeHeight = probeCenter.y -
                Mathf.Max(groundHit.distance - FpvCollisionSkin, 0f);
            if (safeHeight <= position.y)
                return position;

            position.y = safeHeight;
            if (_fpvVelocity.y < 0f)
                _fpvVelocity.y = 0f;
            return position;
        }

        private bool TryGetFpvCollisionHit(
            Vector3 center,
            Vector3 direction,
            float distance,
            Quaternion rotation,
            out RaycastHit closestHit)
        {
            closestHit = default(RaycastHit);
            int hitCount = Physics.BoxCastNonAlloc(
                center,
                GetFpvCollisionHalfExtents(),
                direction,
                _fpvCollisionHits,
                rotation,
                distance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            bool foundHit = false;
            float closestDistance = float.PositiveInfinity;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = _fpvCollisionHits[i];
                Collider collider = hit.collider;
                if (IsFpvCollisionCollider(collider))
                    continue;

                if (hit.distance < closestDistance)
                {
                    closestHit = hit;
                    closestDistance = hit.distance;
                    foundHit = true;
                }
            }

            return foundHit;
        }

        private bool IsFpvCollisionCollider(Collider collider)
        {
            return collider == null ||
                collider.transform == _flyCamPlayerTransform ||
                collider.transform.IsChildOf(_flyCamPlayerTransform) ||
                (_playerControllerType != null &&
                    collider.GetComponentInParent(_playerControllerType) != null) ||
                (_personalSpaceType != null &&
                    collider.GetComponentInParent(_personalSpaceType) != null);
        }

        private Vector3 GetFpvCollisionHalfExtents()
        {
            Vector3 scale = _flyCamPlayerTransform.lossyScale;
            float horizontalScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float horizontalHalfExtent = Mathf.Max(
                MinimumFpvCollisionHalfExtent,
                horizontalScale * _fpvCollisionScale * FpvHorizontalCollisionScale);
            float verticalHalfExtent = Mathf.Max(
                MinimumFpvCollisionHalfExtent,
                Mathf.Abs(scale.y) * _fpvCollisionScale * 0.5f);
            return new Vector3(
                horizontalHalfExtent,
                verticalHalfExtent,
                horizontalHalfExtent);
        }

        private void ReadFpvControls(
            out float throttle,
            out float yaw,
            out float pitch,
            out float roll,
            out float vertical,
            out Vector2 mouseLook)
        {
            throttle = 0f;
            yaw = 0f;
            pitch = 0f;
            roll = 0f;
            vertical = 0f;
            mouseLook = Vector2.zero;

            Gamepad gamepad = Gamepad.current;
            if (gamepad != null)
            {
                Vector2 leftStick = gamepad.leftStick.ReadValue();
                Vector2 rightStick = gamepad.rightStick.ReadValue();
                throttle += ApplyFpvDeadzone(leftStick.y);
                yaw += ApplyFpvDeadzone(leftStick.x);
                pitch += ApplyFpvDeadzone(rightStick.y);
                roll += ApplyFpvDeadzone(rightStick.x);
                if (gamepad.rightShoulder.isPressed)
                    vertical += 1f;
                if (gamepad.leftShoulder.isPressed)
                    vertical -= 1f;
            }
            else
            {
                Joystick joystick = Joystick.current;
                if (joystick != null)
                {
                    Vector2 stick = joystick.stick.ReadValue();
                    throttle += ApplyFpvDeadzone(stick.y);
                    yaw += ApplyFpvDeadzone(stick.x);
                    if (joystick.trigger.isPressed)
                        vertical += 1f;
                }
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed)
                    throttle += 1f;
                if (keyboard.sKey.isPressed)
                    throttle -= 1f;
                if (keyboard.dKey.isPressed)
                    yaw += 1f;
                if (keyboard.aKey.isPressed)
                    yaw -= 1f;
                if (keyboard.upArrowKey.isPressed)
                    pitch += 1f;
                if (keyboard.downArrowKey.isPressed)
                    pitch -= 1f;
                if (keyboard.rightArrowKey.isPressed)
                    roll += 1f;
                if (keyboard.leftArrowKey.isPressed)
                    roll -= 1f;

                if (IsPressed(keyboard, GetNativeKey(NativeBinding.Ascend)))
                    vertical += 1f;
                if (IsPressed(keyboard, GetNativeKey(NativeBinding.Descend)))
                    vertical -= 1f;
            }

            throttle = Mathf.Clamp(throttle, -1f, 1f);
            yaw = Mathf.Clamp(yaw, -1f, 1f);
            pitch = Mathf.Clamp(pitch, -1f, 1f);
            roll = Mathf.Clamp(roll, -1f, 1f);
            vertical = Mathf.Clamp(vertical, -1f, 1f);

            Mouse mouse = Mouse.current;
            if (mouse != null && !_thirdPersonCameraEnabled)
                mouseLook = mouse.delta.ReadValue();
        }

        private static float ApplyFpvDeadzone(float value)
        {
            float magnitude = Mathf.Abs(value);
            if (magnitude <= FpvStickDeadzone)
                return 0f;

            float scaled = (magnitude - FpvStickDeadzone) / (1f - FpvStickDeadzone);
            return Mathf.Sign(value) * scaled;
        }

        private float ApplyFpvTiltLimit(float angle)
        {
            if (_fpvMaxTilt >= MaximumFpvMaxTilt)
                return NormalizeFpvAngle(angle);

            angle = NormalizeFpvAngle(angle);
            return Mathf.Clamp(angle, -_fpvMaxTilt, _fpvMaxTilt);
        }

        private static float NormalizeFpvAngle(float angle)
        {
            angle %= 360f;
            if (angle > 180f)
                angle -= 360f;
            if (angle < -180f)
                angle += 360f;
            return angle;
        }
    }
}
