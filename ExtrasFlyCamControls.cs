using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace BetterFlyCamControls
{
    public sealed partial class BetterFlyCamControlsMod
    {
        private const float DefaultFieldOfView = 70f;
        private const float MinimumFieldOfView = 40f;
        private const float MaximumFieldOfView = 110f;
        private const float DefaultAccelerationSmoothing = 0.15f;
        private const float DefaultDecelerationSmoothing = 0.1f;
        private const float MinimumSmoothing = 0.02f;
        private const float MaximumSmoothing = 0.8f;
        private const float FlightPathSampleInterval = 0.05f;
        private const int MaximumFlightPathSamples = 12000;
        private const float InfoHudFpsSampleWindow = 0.5f;
        private const float InfoHudNetworkStatsUpdateInterval = 1f;
        private const float DefaultTargetCameraDistance = 4.5f;
        private const float MinimumTargetCameraDistance = 0.5f;
        private const float MaximumTargetCameraDistance = 20f;
        private const float TargetCameraScrollSensitivity = 0.01f;
        private const float TargetOrbitMouseSensitivity = 0.12f;
        private const float TargetFocusHeightSpeed = 0.8f;
        private const float MaximumTargetFocusOffset = 2f;
        private const float MaximumTargetOrbitPitch = 85f;
        private const float DefaultThirdPersonCameraDistance = 4.5f;
        private const float MinimumThirdPersonCameraDistance = 1.5f;
        private const float MaximumThirdPersonCameraDistance = 20f;
        private const float ThirdPersonCameraHeight = 0.65f;
        private const float ThirdPersonMouseSensitivity = 0.12f;
        private const string FlightPathFileName = "BetterFlyCamControls_FlightPath.csv";

        private enum TargetCameraMode
        {
            Off,
            Orbit
        }

        private sealed class FlightPathSample
        {
            internal float Time;
            internal Vector3 Position;
            internal Quaternion Rotation;

            internal FlightPathSample(float time, Vector3 position, Quaternion rotation)
            {
                Time = time;
                Position = position;
                Rotation = rotation;
            }
        }

        private sealed class PhotoCanvasState
        {
            internal readonly WeakReference Canvas;
            internal readonly bool Enabled;

            internal PhotoCanvasState(Canvas canvas)
            {
                Canvas = new WeakReference(canvas);
                Enabled = canvas.enabled;
            }
        }

        private readonly List<FlightPathSample> _flightPath =
            new List<FlightPathSample>();
        private readonly Dictionary<int, PhotoCanvasState> _photoCanvasStates =
            new Dictionary<int, PhotoCanvasState>();

        private MelonPreferences_Entry<float> _fieldOfViewEntry;
        private MelonPreferences_Entry<bool> _smoothMovementEntry;
        private MelonPreferences_Entry<float> _accelerationSmoothingEntry;
        private MelonPreferences_Entry<float> _decelerationSmoothingEntry;
        private MelonPreferences_Entry<bool> _reticleEntry;
        private MelonPreferences_Entry<bool> _telemetryEntry;
        private MelonPreferences_Entry<bool> _ghostHandsEntry;
        private MelonPreferences_Entry<bool> _alternateAscendDescendEntry;
        private MelonPreferences_Entry<string> _photoModeKeyEntry;
        private MelonPreferences_Entry<string> _copyPositionKeyEntry;
        private MelonPreferences_Entry<string> _orbitLockKeyEntry;

        private Type _flyCamPlayerType;
        private FieldInfo _cameraToEnableField;
        private PropertyInfo _flyCamIsLocalProperty;
        private PropertyInfo _playerCameraProperty;
        private PropertyInfo _playerControllerCurrentProperty;
        private PropertyInfo _playerControllerNetworkPlayerProperty;
        private PropertyInfo _playerAllPlayersProperty;
        private PropertyInfo _playerAllPlayersCountProperty;
        private PropertyInfo _networkSocketCurrentProperty;
        private PropertyInfo _pingMessageLastPingInSecondsProperty;
        private PropertyInfo _playerChunkManagerProperty;
        private PropertyInfo _playerChunkProperty;
        private PropertyInfo _chunkIdentifierProperty;
        private PropertyInfo _chunkIndexProperty;
        private FieldInfo _chunkLookupField;
        private MethodInfo _getBestChunkContainingPositionMethod;
        private PropertyInfo _playerControllerLeftControllerProperty;
        private PropertyInfo _playerControllerRightControllerProperty;
        private PropertyInfo _playerControllerHeadProperty;
        private PropertyInfo _playerControllerFeetPositionProperty;
        private PropertyInfo _personalSpaceCharacterProperty;
        private PropertyInfo _controllerHandProperty;
        private PropertyInfo _handIKTargetProperty;
        private PropertyInfo _handIKWristProperty;
        private PropertyInfo _handInteractorProperty;
        private PropertyInfo _interactorIsInteractingProperty;
        private Type _playerControllerType;
        private Type _locationChunkType;
        private Type _personalSpaceType;
        private Type _liveDataDisplayViewType;
        private Type _nativePingDisplayType;
        private FieldInfo _liveDataDisplayViewPlayerControllerField;
        private FieldInfo _nativePingDisplayGamePingField;
        private MethodInfo _nativePingDisplayInternalUpdateMethod;

        private RectTransform _extrasPage;
        private Button _extrasTabButton;
        private Text _extrasStatusText;
        private Text _fieldOfViewValue;
        private Text _accelerationSmoothingValue;
        private Text _decelerationSmoothingValue;
        private Text _smoothingButtonText;
        private Text _thirdPersonCameraButtonText;
        private Text _reticleButtonText;
        private Text _telemetryButtonText;
        private Text _ghostHandsButtonText;
        private Text _alternateAscendDescendButtonText;
        private Text _photoModeButtonText;
        private Text _photoModeKeyText;
        private Text _copyPositionKeyText;
        private Text _orbitLockKeyText;
        private Text _recordPathButtonText;
        private Text _playPathButtonText;
        private Text _flightPathInfoText;
        private Slider _fieldOfViewSlider;
        private Slider _accelerationSmoothingSlider;
        private Slider _decelerationSmoothingSlider;
        private GameObject _overlayRoot;
        private GameObject _reticleOverlay;
        private GameObject _fpvJetHudOverlay;
        private RectTransform _fpvJetHudPitchLadder;
        private Text[] _fpvJetHudHeadingTicks = new Text[7];
        private Text _fpvJetHudHeadingText;
        private Text _fpvJetHudLeftDataText;
        private Text _fpvJetHudRightDataText;
        private GameObject _fpvAttitudePanel;
        private Text _fpvAttitudeText;
        private GameObject _leftGhostHandIndicator;
        private GameObject _rightGhostHandIndicator;
        private Material _ghostHandIndicatorMaterial;
        private Material _ghostHandInnerMaterial;
        private Text _telemetrySpeedText;
        private Text _telemetryPositionText;
        private Text _telemetryChunkText;
        private Text _telemetryFpsText;
        private Text _telemetryPingText;
        private Text _telemetryPlayerCountText;
        private Button _telemetryCopyButton;

        private object _flyCamPlayer;
        private Component _lockedPlayerController;
        private Transform _lockedPersonalSpaceTransform;
        private Transform _flyCamPlayerTransform;
        private Camera _flyCamCamera;
        private float _originalFieldOfView;
        private bool _hasOriginalFieldOfView;
        private float _fieldOfView = DefaultFieldOfView;
        private float _accelerationSmoothing = DefaultAccelerationSmoothing;
        private float _decelerationSmoothing = DefaultDecelerationSmoothing;
        private bool _smoothMovementEnabled;
        private bool _reticleEnabled;
        private bool _telemetryEnabled;
        private bool _ghostHandsEnabled;
        private bool _alternateAscendDescend;
        private bool _photoModeEnabled;
        private Key _photoModeKey = Key.F12;
        private Key _copyPositionKey = Key.Z;
        private Key _orbitLockKey = Key.Enter;
        private bool _photoModeCapturePending;
        private bool _copyPositionCapturePending;
        private bool _orbitLockCapturePending;
        private bool _extrasTabActive;
        private bool _ghostHandDiscoveryWarningLogged;
        private bool _ghostHandShaderWarningLogged;
        private TargetCameraMode _targetCameraMode;
        private bool _targetCameraOwnsCursorLock;
        private bool _targetCameraPreviousCursorVisible;
        private CursorLockMode _targetCameraPreviousCursorLock;
        private float _targetCameraDistance = DefaultTargetCameraDistance;
        private float _targetOrbitYaw;
        private float _targetOrbitPitch;
        private float _targetFocusHeightOffset;
        private bool _thirdPersonCameraEnabled;
        private bool _thirdPersonCameraOwnsCursorLock;
        private CursorLockMode _thirdPersonPreviousCursorLock;
        private bool _thirdPersonPreviousCursorVisible;
        private Vector3 _thirdPersonOriginalCameraLocalPosition;
        private Quaternion _thirdPersonOriginalCameraLocalRotation;
        private Vector3 _thirdPersonOriginalCameraWorldOffset;
        private Quaternion _thirdPersonOriginalCameraWorldRotation;
        private float _thirdPersonCameraDistance = DefaultThirdPersonCameraDistance;
        private float _thirdPersonCameraYaw;
        private float _thirdPersonCameraPitch;
        private Quaternion _thirdPersonMovementOriginalRotation;
        private bool _thirdPersonMovementRotationOverridden;
        private bool _photoModePreviousCursorVisible;
        private CursorLockMode _photoModePreviousCursorLock;
        private bool _flightPathRecording;
        private bool _flightPathPlaying;
        private float _flightPathStartTime;
        private float _nextFlightPathSampleTime;
        private float _flightPathPlaybackStartTime;
        private int _flightPathPlaybackIndex;
        private float _nextFlyCamSearchTime;
        private float _nextPhotoCanvasSearchTime;
        private float _nextOverlayUiEnsureTime;
        private float _nextTelemetryUpdateTime;
        private float _lastTelemetryUpdateTime;
        private Vector3 _lastTelemetryPosition;
        private bool _hasLastTelemetryPosition;
        private float _telemetrySpeed;
        private float _infoHudFpsSampleElapsed;
        private int _infoHudFpsSampleFrames;
        private float _infoHudFramesPerSecond;
        private object _nativePingDisplay;
        private Component _localLiveDataDisplayView;
        private float _nextInfoHudNetworkStatsUpdateTime;
        private bool _infoHudPingWarningLogged;
        private float _jetHudLastUpdateTime;
        private Vector3 _jetHudLastPosition;
        private bool _hasJetHudLastPosition;
        private float _jetHudSpeed;
        private float _jetHudVerticalSpeed;

        private void LoadExtrasPreferences()
        {
            _fieldOfViewEntry = _preferences.CreateEntry<float>(
                "FieldOfView",
                DefaultFieldOfView,
                "Camera field of view",
                "Local flycam camera field of view.",
                false,
                false,
                null,
                null);
            _smoothMovementEntry = _preferences.CreateEntry<bool>(
                "SmoothMovement",
                false,
                "Smooth movement",
                "Ease flycam movement in and out.",
                false,
                false,
                null,
                null);
            _accelerationSmoothingEntry = _preferences.CreateEntry<float>(
                "AccelerationSmoothing",
                DefaultAccelerationSmoothing,
                "Acceleration smoothing",
                "Lower values ease movement in more slowly.",
                false,
                false,
                null,
                null);
            _decelerationSmoothingEntry = _preferences.CreateEntry<float>(
                "DecelerationSmoothing",
                DefaultDecelerationSmoothing,
                "Deceleration smoothing",
                "Lower values ease movement out more slowly.",
                false,
                false,
                null,
                null);
            _reticleEntry = _preferences.CreateEntry<bool>(
                "ReticleEnabled",
                false,
                "Reticle enabled",
                "Show a local screen-center reticle.",
                false,
                false,
                null,
                null);
            _telemetryEntry = _preferences.CreateEntry<bool>(
                "TelemetryEnabled",
                false,
                "Info HUD enabled",
                "Show local speed, position, field of view, and current chunk.",
                false,
                false,
                null,
                null);
            _ghostHandsEntry = _preferences.CreateEntry<bool>(
                "GhostHandsEnabled",
                false,
                "Ghost hands enabled",
                "Keep local ghost hands visible while using the flycam.",
                false,
                false,
                null,
                null);
            _alternateAscendDescendEntry = _preferences.CreateEntry<bool>(
                "AlternateAscendDescend",
                false,
                "Alternate ascend/descend",
                "Use world vertical instead of camera vertical for ascend and descend.",
                false,
                false,
                null,
                null);
            _photoModeKeyEntry = _preferences.CreateEntry<string>(
                "PhotoModeKey",
                Key.F12.ToString(),
                "Photo mode key",
                "Toggle clean-HUD photo mode.",
                false,
                false,
                null,
                null);
            _copyPositionKeyEntry = _preferences.CreateEntry<string>(
                "CopyPositionKey",
                Key.Z.ToString(),
                "Copy position key",
                "Copy flycam coordinates while telemetry is enabled.",
                false,
                false,
                null,
                null);
            _orbitLockKeyEntry = _preferences.CreateEntry<string>(
                "OrbitLockKey",
                Key.Enter.ToString(),
                "Orbit lock key",
                "Lock onto a player under the screen center or release the lock.",
                false,
                false,
                null,
                null);

            _fieldOfView = ReadFloatPreference(
                _fieldOfViewEntry.Value,
                DefaultFieldOfView,
                MinimumFieldOfView,
                MaximumFieldOfView,
                "camera field of view");
            _smoothMovementEnabled = _smoothMovementEntry.Value;
            _accelerationSmoothing = ReadFloatPreference(
                _accelerationSmoothingEntry.Value,
                DefaultAccelerationSmoothing,
                MinimumSmoothing,
                MaximumSmoothing,
                "acceleration smoothing");
            _decelerationSmoothing = ReadFloatPreference(
                _decelerationSmoothingEntry.Value,
                DefaultDecelerationSmoothing,
                MinimumSmoothing,
                MaximumSmoothing,
                "deceleration smoothing");
            _reticleEnabled = _reticleEntry.Value;
            _telemetryEnabled = _telemetryEntry.Value;
            _ghostHandsEnabled = _ghostHandsEntry.Value;
            _alternateAscendDescend = _alternateAscendDescendEntry.Value;
            _photoModeKey = ReadKeyPreference(
                _photoModeKeyEntry.Value,
                Key.F12,
                "photo mode");
            _copyPositionKey = ReadKeyPreference(
                _copyPositionKeyEntry.Value,
                Key.Z,
                "copy position");
            _orbitLockKey = ReadKeyPreference(
                _orbitLockKeyEntry.Value,
                Key.Enter,
                "orbit lock");
            LoadFpvDronePreferences();
        }

        private void SaveExtrasPreferences()
        {
            if (_fieldOfViewEntry == null)
                return;

            _fieldOfViewEntry.Value = _fieldOfView;
            _smoothMovementEntry.Value = _smoothMovementEnabled;
            _accelerationSmoothingEntry.Value = _accelerationSmoothing;
            _decelerationSmoothingEntry.Value = _decelerationSmoothing;
            _reticleEntry.Value = _reticleEnabled;
            _telemetryEntry.Value = _telemetryEnabled;
            _ghostHandsEntry.Value = _ghostHandsEnabled;
            _alternateAscendDescendEntry.Value = _alternateAscendDescend;
            _photoModeKeyEntry.Value = _photoModeKey.ToString();
            _copyPositionKeyEntry.Value = _copyPositionKey.ToString();
            _orbitLockKeyEntry.Value = _orbitLockKey.ToString();
            SaveFpvDronePreferences();
        }

        private void ConfigureExtras()
        {
            _flyCamPlayerType = AccessTools.TypeByName("FlyCamPlayer");
            Type playerControllerType = AccessTools.TypeByName("PlayerController");
            if (_flyCamPlayerType == null || playerControllerType == null)
                throw new TypeLoadException("Could not resolve the local flycam player for extra features.");

            _playerControllerType = playerControllerType;
            _cameraToEnableField = AccessTools.Field(
                _flyCamPlayerType,
                "cameraToEnableForLocal");
            _flyCamIsLocalProperty = AccessTools.Property(
                playerControllerType,
                "IsLocalPlayer");
            _playerCameraProperty = AccessTools.Property(
                playerControllerType,
                "Camera");
            MethodInfo linkedToPlayer = AccessTools.Method(
                _flyCamPlayerType,
                "OnLinkedToPlayer");
            MethodInfo flyCamAwake = AccessTools.Method(_flyCamPlayerType, "Awake");
            MethodInfo cameraLifecyclePostfix = GetPatchMethod(
                "FlyCamPlayerLifecyclePostfix");

            if (_cameraToEnableField == null ||
                _flyCamIsLocalProperty == null ||
                _playerCameraProperty == null ||
                linkedToPlayer == null ||
                flyCamAwake == null ||
                cameraLifecyclePostfix == null)
            {
                throw new MissingMemberException("Could not resolve the flycam camera settings.");
            }

            PatchFlyCamProperty(
                _flyCamPlayerType,
                "CinematicLerp",
                typeof(float),
                "AccelerationSmoothingPostfix");
            PatchFlyCamProperty(
                _flyCamPlayerType,
                "CinematicLerpStop",
                typeof(float),
                "DecelerationSmoothingPostfix");
            _harmony.Patch(
                linkedToPlayer,
                null,
                new HarmonyMethod(cameraLifecyclePostfix),
                null,
                null,
                null);
            _harmony.Patch(
                flyCamAwake,
                null,
                new HarmonyMethod(cameraLifecyclePostfix),
                null,
                null,
                null);

            ConfigureAlternateAscendDescend();
            ConfigureFpvDrone();
            ConfigureGhostHands();
            ConfigurePersonalSpaceTarget();
            ConfigureChunkInfo();
            ConfigureInfoHudNetworkStats();
        }

        private void ConfigurePersonalSpaceTarget()
        {
            _personalSpaceType = AccessTools.TypeByName("Alta.Character.PersonalSpace");
            _personalSpaceCharacterProperty = _personalSpaceType == null
                ? null
                : AccessTools.Property(_personalSpaceType, "Character");
            if (_personalSpaceType == null ||
                _personalSpaceCharacterProperty == null ||
                _personalSpaceCharacterProperty.PropertyType != _playerControllerType)
            {
                throw new MissingMemberException(
                    "Could not resolve player Personal Space targets for Orbit.");
            }
        }

        private void ConfigureChunkInfo()
        {
            Type playerType = AccessTools.TypeByName("Player");
            Type playerChunkManagerType = AccessTools.TypeByName("PlayerChunkManager");
            Type chunkType = AccessTools.TypeByName("Alta.Chunks.Chunk");
            _locationChunkType = AccessTools.TypeByName("Alta.Chunks.LocationChunk");
            Type chunkLookupType = AccessTools.TypeByName("Alta.Chunks.FastChunkLookup");
            Type chunkLookupHelperType = AccessTools.TypeByName("Alta.Chunks.LocationChunkHelper");
            _playerControllerNetworkPlayerProperty = _playerControllerType == null
                ? null
                : AccessTools.Property(_playerControllerType, "NetworkPlayer");
            _playerChunkManagerProperty = playerType == null
                ? null
                : AccessTools.Property(playerType, "ChunkManager");
            _playerChunkProperty = playerChunkManagerType == null
                ? null
                : AccessTools.Property(playerChunkManagerType, "Chunk");
            _chunkIdentifierProperty = chunkType == null
                ? null
                : AccessTools.Property(chunkType, "ChunkIdentifier");
            _chunkIndexProperty = chunkType == null
                ? null
                : AccessTools.Property(chunkType, "Index");
            _chunkLookupField = chunkLookupHelperType == null
                ? null
                : AccessTools.Field(chunkLookupHelperType, "chunkLookup");
            _getBestChunkContainingPositionMethod = chunkLookupType == null ||
                _locationChunkType == null
                ? null
                : AccessTools.Method(
                    chunkLookupType,
                    "GetBestChunkContainingPosition",
                    new Type[] { typeof(Vector3), _locationChunkType });

            if (playerType == null ||
                playerChunkManagerType == null ||
                chunkType == null ||
                _locationChunkType == null ||
                chunkLookupType == null ||
                _chunkLookupField == null ||
                !_chunkLookupField.IsStatic ||
                _getBestChunkContainingPositionMethod == null ||
                _playerControllerCurrentProperty == null ||
                _playerControllerNetworkPlayerProperty == null ||
                _playerChunkManagerProperty == null ||
                _playerChunkProperty == null ||
                _chunkIdentifierProperty == null ||
                _chunkIndexProperty == null)
            {
                throw new MissingMemberException(
                    "Could not resolve the local player's chunk information for the Info HUD.");
            }
        }

        private void ConfigureInfoHudNetworkStats()
        {
            Type playerType = AccessTools.TypeByName("Player");
            _playerAllPlayersProperty = playerType == null
                ? null
                : AccessTools.Property(playerType, "AllPlayers");
            _playerAllPlayersCountProperty = _playerAllPlayersProperty == null
                ? null
                : AccessTools.Property(
                    _playerAllPlayersProperty.PropertyType,
                    "Count");

            Type socketType = AccessTools.TypeByName("Alta.Networking.Socket");
            _networkSocketCurrentProperty = socketType == null
                ? null
                : AccessTools.Property(socketType, "Current");

            Type pingMessageType =
                AccessTools.TypeByName("Alta.Networking.PingMessage");
            _pingMessageLastPingInSecondsProperty = pingMessageType == null
                ? null
                : AccessTools.Property(pingMessageType, "LastPingInSeconds");

            _liveDataDisplayViewType = AccessTools.TypeByName(
                "Alta.Utilities.Profiling.LiveDataDisplayView");
            _liveDataDisplayViewPlayerControllerField =
                _liveDataDisplayViewType == null
                    ? null
                    : AccessTools.Field(
                        _liveDataDisplayViewType,
                        "playerController");
            _nativePingDisplayType = AccessTools.TypeByName(
                "Alta.Utilities.Profiling.PingDisplay");
            _nativePingDisplayGamePingField = _nativePingDisplayType == null
                ? null
                : AccessTools.Field(_nativePingDisplayType, "gamePing");
            _nativePingDisplayInternalUpdateMethod =
                _nativePingDisplayType == null ||
                    _liveDataDisplayViewType == null
                    ? null
                    : AccessTools.Method(
                        _nativePingDisplayType,
                        "InternalUpdate",
                        new Type[] { _liveDataDisplayViewType });

            if (_playerAllPlayersProperty == null ||
                _playerAllPlayersCountProperty == null)
            {
                LoggerInstance.Warning(
                    "Could not resolve the player roster for the Info HUD.");
            }

            if (_pingMessageLastPingInSecondsProperty == null ||
                _networkSocketCurrentProperty == null ||
                _liveDataDisplayViewType == null ||
                _liveDataDisplayViewPlayerControllerField == null ||
                _nativePingDisplayGamePingField == null ||
                _nativePingDisplayInternalUpdateMethod == null)
            {
                LoggerInstance.Warning(
                    "Could not resolve the game's ping data source for the Info HUD.");
            }
        }

        private void ConfigureAlternateAscendDescend()
        {
            Type locomotionType = AccessTools.TypeByName("FlyCamLocomotionController");
            MethodInfo update = locomotionType == null
                ? null
                : AccessTools.Method(locomotionType, "Update");
            MethodInfo transpiler = GetPatchMethod("AlternateAscendDescendTranspiler");
            if (update == null || transpiler == null)
                throw new MissingMethodException("Could not resolve FlyCam ascend/descend movement.");

            _harmony.Patch(
                update,
                null,
                null,
                new HarmonyMethod(transpiler),
                null,
                null);
        }

        private static IEnumerable<CodeInstruction> AlternateAscendDescendTranspiler(
            IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> code = new List<CodeInstruction>(instructions);
            MethodInfo worldUpGetter = AccessTools.Method(typeof(Vector3), "get_up");
            MethodInfo rotateDirection = AccessTools.Method(
                typeof(Quaternion),
                "op_Multiply",
                new Type[] { typeof(Quaternion), typeof(Vector3) });
            PropertyInfo gamepadCurrentProperty = AccessTools.Property(
                typeof(Gamepad),
                "current");
            MethodInfo gamepadCurrentGetter = gamepadCurrentProperty == null
                ? null
                : gamepadCurrentProperty.GetGetMethod(true);
            MethodInfo alternateDirection = GetPatchMethod("TransformAscendDirection");
            MethodInfo filteredGamepadGetter = GetPatchMethod("GetFlyCamGamepad");
            if (worldUpGetter == null ||
                rotateDirection == null ||
                gamepadCurrentGetter == null ||
                alternateDirection == null ||
                filteredGamepadGetter == null)
            {
                throw new MissingMethodException(
                    "Could not resolve flycam movement input filters.");
            }

            int replaced = 0;
            int replacedGamepadReaders = 0;
            for (int i = 0; i < code.Count; i++)
            {
                MethodInfo currentCall = code[i].operand as MethodInfo;
                if (currentCall != null &&
                    currentCall.Equals(gamepadCurrentGetter))
                {
                    code[i].operand = filteredGamepadGetter;
                    replacedGamepadReaders++;
                }

                if (i == 0)
                    continue;

                MethodInfo previousCall = code[i - 1].operand as MethodInfo;
                if (currentCall != null &&
                    previousCall != null &&
                    currentCall.Equals(rotateDirection) &&
                    previousCall.Equals(worldUpGetter))
                {
                    code[i].operand = alternateDirection;
                    replaced++;
                }
            }

            if (replaced != 1 || replacedGamepadReaders == 0)
            {
                throw new MissingMethodException(
                    "Expected one camera-relative ascend/descend transform and at least one gamepad input, found " +
                    replaced.ToString(CultureInfo.InvariantCulture) + " and " +
                    replacedGamepadReaders.ToString(CultureInfo.InvariantCulture) + ".");
            }

            return code;
        }

        private static Vector3 TransformAscendDirection(
            Quaternion cameraRotation,
            Vector3 direction)
        {
            if (_instance != null && _instance._alternateAscendDescend)
                return Vector3.up;

            return cameraRotation * direction;
        }

        private void ConfigureGhostHands()
        {
            Type controllerType = AccessTools.TypeByName("Controller");
            Type handType = AccessTools.TypeByName("Alta.Character.Hand");
            Type interactorType = AccessTools.TypeByName("Interactor");
            _playerControllerCurrentProperty = _playerControllerType == null
                ? null
                : AccessTools.Property(_playerControllerType, "Current");
            _playerControllerLeftControllerProperty = _playerControllerType == null
                ? null
                : AccessTools.Property(_playerControllerType, "LeftController");
            _playerControllerRightControllerProperty = _playerControllerType == null
                ? null
                : AccessTools.Property(_playerControllerType, "RightController");
            _playerControllerHeadProperty = _playerControllerType == null
                ? null
                : AccessTools.Property(_playerControllerType, "Head");
            _playerControllerFeetPositionProperty = _playerControllerType == null
                ? null
                : AccessTools.Property(_playerControllerType, "PlayerFeetPosition");
            _controllerHandProperty = controllerType == null
                ? null
                : AccessTools.Property(controllerType, "Hand");
            _handIKTargetProperty = handType == null
                ? null
                : AccessTools.Property(handType, "HandIKTarget");
            _handIKWristProperty = handType == null
                ? null
                : AccessTools.Property(handType, "IKWrist");
            _handInteractorProperty = handType == null
                ? null
                : AccessTools.Property(handType, "Interactor");
            _interactorIsInteractingProperty = interactorType == null
                ? null
                : AccessTools.Property(interactorType, "IsInteracting");

            if (_playerControllerCurrentProperty == null ||
                _playerControllerCurrentProperty.GetGetMethod(true) == null ||
                !_playerControllerCurrentProperty.GetGetMethod(true).IsStatic ||
                _playerControllerLeftControllerProperty == null ||
                _playerControllerRightControllerProperty == null ||
                _playerControllerHeadProperty == null ||
                _playerControllerFeetPositionProperty == null ||
                controllerType == null ||
                handType == null ||
                interactorType == null ||
                _controllerHandProperty == null ||
                _handIKTargetProperty == null ||
                _handIKWristProperty == null ||
                _handInteractorProperty == null ||
                _interactorIsInteractingProperty == null)
            {
                throw new MissingMemberException(
                    "Could not resolve the local player hand transforms for ghost indicators.");
            }
        }

        private static void FlyCamPlayerLifecyclePostfix(object __instance)
        {
            if (_instance != null)
                _instance.TrackFlyCamPlayer(__instance);
        }

        private static void AccelerationSmoothingPostfix(ref float __result)
        {
            if (_instance != null && _instance._smoothMovementEnabled)
                __result = _instance.GetFrameRateAdjustedSmoothing(
                    _instance._accelerationSmoothing);
        }

        private static void DecelerationSmoothingPostfix(ref float __result)
        {
            if (_instance != null && _instance._smoothMovementEnabled)
                __result = _instance.GetFrameRateAdjustedSmoothing(
                    _instance._decelerationSmoothing);
        }

        private float GetFrameRateAdjustedSmoothing(float smoothing)
        {
            float deltaTime = Mathf.Min(Time.deltaTime, 0.05f);
            if (deltaTime <= 0f)
                return 0f;

            float perFrameSmoothing = Mathf.Clamp01(smoothing);
            return 1f - Mathf.Pow(
                1f - perFrameSmoothing,
                deltaTime * 60f);
        }

        private void TrackFlyCamPlayer(object player)
        {
            if (player == null ||
                !_flyCamPlayerType.IsInstanceOfType(player) ||
                !(bool)_flyCamIsLocalProperty.GetValue(player, null))
            {
                return;
            }

            _flyCamPlayer = player;
            Component playerComponent = player as Component;
            _flyCamPlayerTransform = playerComponent == null
                ? null
                : playerComponent.transform;
            CacheFlyCamCamera(player);
        }

        private bool IsLocalFlyCamComponent(object target)
        {
            Component component = target as Component;
            if (component == null)
                return false;

            Transform targetTransform = component.transform;
            if (_playerControllerType != null &&
                _flyCamIsLocalProperty != null)
            {
                Component playerController =
                    targetTransform.GetComponentInParent(_playerControllerType);
                if (playerController != null)
                {
                    return (bool)_flyCamIsLocalProperty.GetValue(
                        playerController,
                        null);
                }
            }

            return _flyCamPlayerTransform != null &&
                (targetTransform == _flyCamPlayerTransform ||
                    targetTransform.IsChildOf(_flyCamPlayerTransform));
        }

        private void EnsureLocalFlyCamPlayer()
        {
            UnityEngine.Object unityPlayer = _flyCamPlayer as UnityEngine.Object;
            if (unityPlayer != null &&
                (bool)_flyCamIsLocalProperty.GetValue(_flyCamPlayer, null))
            {
                if (_flyCamCamera == null && Time.unscaledTime >= _nextFlyCamSearchTime)
                    CacheFlyCamCamera(_flyCamPlayer);
                return;
            }

            if (Time.unscaledTime < _nextFlyCamSearchTime)
                return;
            _nextFlyCamSearchTime = Time.unscaledTime + 1f;

            UnityEngine.Object[] players =
                Resources.FindObjectsOfTypeAll(_flyCamPlayerType);
            for (int i = 0; i < players.Length; i++)
            {
                if ((bool)_flyCamIsLocalProperty.GetValue(players[i], null))
                {
                    TrackFlyCamPlayer(players[i]);
                    return;
                }
            }
        }

        private void CacheFlyCamCamera(object player)
        {
            GameObject cameraObject = _cameraToEnableField.GetValue(player) as GameObject;
            Camera camera = cameraObject == null
                ? null
                : cameraObject.GetComponentInChildren<Camera>(true);

            if (camera == null)
                camera = _playerCameraProperty.GetValue(player, null) as Camera;
            if (camera == null || camera == _flyCamCamera)
                return;

            RestoreFlyCamCamera();
            _flyCamCamera = camera;
            _originalFieldOfView = camera.fieldOfView;
            _hasOriginalFieldOfView = true;
            ApplyFieldOfView();
        }

        private void ApplyFieldOfView()
        {
            if (_flyCamCamera != null)
                _flyCamCamera.fieldOfView = _fieldOfView;
        }

        private void RestoreFlyCamCamera()
        {
            if (_flyCamCamera != null && _hasOriginalFieldOfView)
                _flyCamCamera.fieldOfView = _originalFieldOfView;

            _flyCamCamera = null;
            _hasOriginalFieldOfView = false;
        }

        private void OnFieldOfViewChanged(float value)
        {
            _fieldOfView = Mathf.Clamp(
                value,
                MinimumFieldOfView,
                MaximumFieldOfView);
            ApplyFieldOfView();
            RefreshExtrasUi();
            MarkSettingsDirty();
        }

        private void OnAccelerationSmoothingChanged(float value)
        {
            _accelerationSmoothing = Mathf.Clamp(
                value,
                MinimumSmoothing,
                MaximumSmoothing);
            RefreshExtrasUi();
            MarkSettingsDirty();
        }

        private void OnDecelerationSmoothingChanged(float value)
        {
            _decelerationSmoothing = Mathf.Clamp(
                value,
                MinimumSmoothing,
                MaximumSmoothing);
            RefreshExtrasUi();
            MarkSettingsDirty();
        }

        private void ToggleSmoothMovement()
        {
            _smoothMovementEnabled = !_smoothMovementEnabled;
            SetStatus(_smoothMovementEnabled
                ? "Smooth acceleration and deceleration enabled."
                : "Smooth acceleration and deceleration disabled.");
            RefreshUi();
            MarkSettingsDirty();
        }

        private void ToggleReticle()
        {
            _reticleEnabled = !_reticleEnabled;
            SetStatus(_reticleEnabled
                ? "Reticle enabled."
                : "Reticle disabled.");
            RefreshExtrasUi();
            MarkSettingsDirty();
        }

        private void ToggleThirdPersonCamera()
        {
            if (_thirdPersonCameraEnabled)
            {
                ClearThirdPersonCamera();
                SetStatus("Third-person camera disabled.");
                RefreshExtrasUi();
                return;
            }

            if (_photoModeEnabled)
            {
                SetStatus("Disable photo mode before enabling third-person camera.");
                return;
            }

            EnsureLocalFlyCamPlayer();
            if (_flyCamPlayerTransform == null || _flyCamCamera == null)
            {
                SetStatus("FlyCam camera is unavailable; third-person camera could not start.");
                return;
            }

            ClearTargetCameraLock();
            _thirdPersonPreviousCursorLock = _menuOpen
                ? _cursorLockBeforeMenu
                : Cursor.lockState;
            _thirdPersonPreviousCursorVisible = _menuOpen
                ? _cursorVisibleBeforeMenu
                : Cursor.visible;
            _thirdPersonOriginalCameraLocalPosition =
                _flyCamCamera.transform.localPosition;
            _thirdPersonOriginalCameraLocalRotation =
                _flyCamCamera.transform.localRotation;
            _thirdPersonOriginalCameraWorldOffset =
                _flyCamCamera.transform.position - _flyCamPlayerTransform.position;
            _thirdPersonOriginalCameraWorldRotation =
                _flyCamCamera.transform.rotation;
            _thirdPersonCameraDistance = DefaultThirdPersonCameraDistance;
            InitializeThirdPersonCameraOrbit();
            float thirdPersonForwardYaw = GetThirdPersonCameraForwardYaw();
            if (_groundDroneModeEnabled)
                _groundDroneYaw = 0f;
            _thirdPersonCameraEnabled = true;
            _thirdPersonCameraOwnsCursorLock = true;

            if (_menuOpen)
            {
                _cursorLockBeforeMenu = CursorLockMode.Locked;
                _cursorVisibleBeforeMenu = false;
            }
            else
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            SetStatus(
                "Third-person camera enabled. Mouse looks independently; scroll wheel zooms.");
            RefreshExtrasUi();
        }

        private void InitializeThirdPersonCameraOrbit()
        {
            Vector3 focusPoint = _flyCamPlayerTransform.position +
                Vector3.up * ThirdPersonCameraHeight;
            Vector3 offset = _flyCamCamera.transform.position - focusPoint;
            if (offset.sqrMagnitude <= 0.25f)
                offset = -_flyCamCamera.transform.forward;
            if (offset.sqrMagnitude <= 0.0001f)
                offset = Vector3.back;

            float distance = offset.magnitude;
            Vector3 direction = offset / distance;
            _thirdPersonCameraYaw =
                Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            _thirdPersonCameraPitch = Mathf.Clamp(
                Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f)) * Mathf.Rad2Deg,
                -65f,
                65f);
        }

        private void UpdateThirdPersonCamera()
        {
            if (!_thirdPersonCameraEnabled || _menuOpen)
                return;
            if (_flyCamPlayerTransform == null || _flyCamCamera == null)
                return;

            if (Cursor.lockState != CursorLockMode.Locked)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 mouseDelta = mouse.delta.ReadValue();
                _thirdPersonCameraYaw = Mathf.Repeat(
                    _thirdPersonCameraYaw +
                        mouseDelta.x * ThirdPersonMouseSensitivity,
                    360f);
                _thirdPersonCameraPitch = Mathf.Clamp(
                    _thirdPersonCameraPitch -
                        mouseDelta.y * ThirdPersonMouseSensitivity,
                    -70f,
                    70f);
                float scroll = mouse.scroll.ReadValue().y;
                if (!Mathf.Approximately(scroll, 0f))
                {
                    _thirdPersonCameraDistance = Mathf.Clamp(
                        _thirdPersonCameraDistance -
                            scroll * TargetCameraScrollSensitivity,
                        MinimumThirdPersonCameraDistance,
                        MaximumThirdPersonCameraDistance);
                }
            }

            if (!_fpvModeEnabled && !_groundDroneModeEnabled)
            {
                _flyCamPlayerTransform.rotation = Quaternion.Euler(
                    0f,
                    GetThirdPersonCameraForwardYaw(),
                    0f);
            }

            Vector3 focusPoint = _flyCamPlayerTransform.position +
                Vector3.up * ThirdPersonCameraHeight;
            float yaw = _thirdPersonCameraYaw * Mathf.Deg2Rad;
            float pitch = _thirdPersonCameraPitch * Mathf.Deg2Rad;
            float horizontalRadius =
                Mathf.Cos(pitch) * _thirdPersonCameraDistance;
            Vector3 offset = new Vector3(
                Mathf.Sin(yaw) * horizontalRadius,
                Mathf.Sin(pitch) * _thirdPersonCameraDistance,
                Mathf.Cos(yaw) * horizontalRadius);
            Vector3 cameraPosition = focusPoint + offset;
            Vector3 lookDirection = focusPoint - cameraPosition;
            if (lookDirection.sqrMagnitude <= 0.0001f)
                return;

            Quaternion cameraRotation = Quaternion.LookRotation(
                lookDirection.normalized,
                Vector3.up);
            Transform cameraTransform = _flyCamCamera.transform;
            if (cameraTransform == _flyCamPlayerTransform)
            {
                _flyCamPlayerTransform.SetPositionAndRotation(
                    cameraPosition,
                    cameraRotation);
            }
            else
            {
                cameraTransform.SetPositionAndRotation(
                    cameraPosition,
                    cameraRotation);
            }
        }

        private float GetThirdPersonCameraForwardYaw()
        {
            return Mathf.Repeat(_thirdPersonCameraYaw + 180f, 360f);
        }

        private void ClearThirdPersonCamera()
        {
            if (!_thirdPersonCameraEnabled)
                return;

            float thirdPersonForwardYaw = GetThirdPersonCameraForwardYaw();
            if (_groundDroneModeEnabled)
            {
                _groundDroneYaw = Mathf.Repeat(
                    _groundDroneYaw + thirdPersonForwardYaw,
                    360f);
            }
            if (_flyCamCamera != null)
            {
                if (_fpvModeEnabled &&
                    _flyCamPlayerTransform != null &&
                    _flyCamCamera.transform != _flyCamPlayerTransform)
                {
                    _flyCamCamera.transform.SetPositionAndRotation(
                        _flyCamPlayerTransform.position +
                            _thirdPersonOriginalCameraWorldOffset,
                        _thirdPersonOriginalCameraWorldRotation);
                }
                else
                {
                    _flyCamCamera.transform.localPosition =
                        _thirdPersonOriginalCameraLocalPosition;
                    _flyCamCamera.transform.localRotation =
                        _thirdPersonOriginalCameraLocalRotation;
                }
            }

            if (_thirdPersonCameraOwnsCursorLock)
            {
                if (_menuOpen)
                {
                    _cursorLockBeforeMenu = _thirdPersonPreviousCursorLock;
                    _cursorVisibleBeforeMenu = _thirdPersonPreviousCursorVisible;
                }
                else if (_photoModeEnabled)
                {
                    _photoModePreviousCursorLock = _thirdPersonPreviousCursorLock;
                    _photoModePreviousCursorVisible = _thirdPersonPreviousCursorVisible;
                }
                else
                {
                    Cursor.lockState = _thirdPersonPreviousCursorLock;
                    Cursor.visible = _thirdPersonPreviousCursorVisible;
                }
            }

            _thirdPersonCameraOwnsCursorLock = false;
            _thirdPersonCameraEnabled = false;
            RefreshExtrasUi();
        }

        private void ToggleTelemetry()
        {
            _telemetryEnabled = !_telemetryEnabled;
            ResetInfoHudFrameRate();
            SetStatus(_telemetryEnabled ? "Info HUD enabled." : "Info HUD disabled.");
            RefreshExtrasUi();
            MarkSettingsDirty();
        }

        private void ToggleGhostHands()
        {
            _ghostHandsEnabled = !_ghostHandsEnabled;
            if (_ghostHandsEnabled)
            {
                ApplyGhostHands();
            }
            else
            {
                RestoreGhostHands();
            }

            SetStatus(_ghostHandsEnabled
                ? "Local ghost-hand indicators enabled; hidden while holding items."
                : "Local ghost hands restored.");
            RefreshExtrasUi();
            MarkSettingsDirty();
        }

        private void ToggleAlternateAscendDescend()
        {
            _alternateAscendDescend = !_alternateAscendDescend;
            _alternateAscendDescendEntry.Value = _alternateAscendDescend;
            SetStatus(_alternateAscendDescend
                ? "Alternate Ascend/Descend enabled: vertical movement follows world up."
                : "Alternate Ascend/Descend disabled: vertical movement follows camera up.");
            RefreshExtrasUi();
            MarkSettingsDirty();
        }

        private void TogglePhotoMode()
        {
            if (!_photoModeEnabled)
            {
                ClearTargetCameraLock();
                ClearThirdPersonCamera();
                _photoModePreviousCursorLock = _menuOpen
                    ? _cursorLockBeforeMenu
                    : Cursor.lockState;
                _photoModePreviousCursorVisible = _menuOpen
                    ? _cursorVisibleBeforeMenu
                    : Cursor.visible;
                _photoModeEnabled = true;
                if (_menuOpen)
                    SetMenuOpen(false);

                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                HidePhotoCanvases();
                SetStatus("Photo mode enabled. Press " + FormatKey(_photoModeKey) + " to restore the HUD.");
            }
            else
            {
                _photoModeEnabled = false;
                RestorePhotoCanvases();
                if (_menuOpen)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                }
                else
                {
                    Cursor.lockState = _photoModePreviousCursorLock;
                    Cursor.visible = _photoModePreviousCursorVisible;
                }

                SetStatus("Photo mode disabled; the HUD and cursor were restored.");
            }

            RefreshExtrasUi();
        }

        private void HandleExtrasInput(Keyboard keyboard)
        {
            if (!_photoModeEnabled && WasPressed(keyboard, _orbitLockKey))
                CycleTargetCameraMode();
            if (_telemetryEnabled && WasPressed(keyboard, _copyPositionKey))
                CopyPositionToClipboard();
            if (WasPressed(keyboard, _photoModeKey))
                TogglePhotoMode();
        }

        private void CycleTargetCameraMode()
        {
            if (_fpvModeEnabled)
            {
                SetStatus("Turn off FPV mode before locking onto a player.");
                return;
            }

            if (_targetCameraMode == TargetCameraMode.Off)
            {
                Component target = FindPlayerControllerUnderReticle();
                if (target == null)
                {
                    SetStatus(
                        "Aim the screen center at another player, then press " +
                        FormatKey(_orbitLockKey) + ".");
                    return;
                }

                ClearThirdPersonCamera();
                Component personalSpace = FindPlayerPersonalSpace(target);
                if (personalSpace == null)
                {
                    SetStatus("Could not find Personal Space for that player.");
                    return;
                }

                _lockedPlayerController = target;
                _lockedPersonalSpaceTransform = personalSpace.transform;
                _targetCameraDistance = DefaultTargetCameraDistance;
                _targetFocusHeightOffset = 0f;
                _targetCameraMode = TargetCameraMode.Orbit;
                _targetCameraPreviousCursorLock = Cursor.lockState;
                _targetCameraPreviousCursorVisible = Cursor.visible;
                _targetCameraOwnsCursorLock = true;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                InitializeTargetOrbit();
                SetStatus(
                    "Orbit locked to Personal Space. Move the mouse to orbit, Q/E to change body height, " +
                    "wheel to zoom. Press " + FormatKey(_orbitLockKey) + " to unlock.");
                return;
            }

            ClearTargetCameraLock();
            SetStatus("Player camera lock released.");
        }

        private Component FindPlayerControllerUnderReticle()
        {
            if (_flyCamCamera == null)
                return null;

            Ray ray = _flyCamCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            RaycastHit hit;
            if (!Physics.Raycast(
                ray,
                out hit,
                200f,
                Physics.AllLayers,
                QueryTriggerInteraction.Ignore))
            {
                return null;
            }

            Transform current = hit.collider == null
                ? null
                : hit.collider.transform;
            while (current != null)
            {
                Component playerController =
                    current.GetComponent(_playerControllerType);
                if (playerController != null)
                {
                    return (bool)_flyCamIsLocalProperty.GetValue(playerController, null)
                        ? null
                        : playerController;
                }

                current = current.parent;
            }

            return null;
        }

        private Component FindPlayerPersonalSpace(Component playerController)
        {
            UnityEngine.Object[] personalSpaces =
                Resources.FindObjectsOfTypeAll(_personalSpaceType);
            for (int i = 0; i < personalSpaces.Length; i++)
            {
                Component personalSpace = personalSpaces[i] as Component;
                if (personalSpace == null)
                    continue;

                object owner =
                    _personalSpaceCharacterProperty.GetValue(personalSpace, null);
                if (object.ReferenceEquals(owner, playerController))
                    return personalSpace;
            }

            return null;
        }

        private void InitializeTargetOrbit()
        {
            if (_lockedPlayerController == null ||
                _lockedPersonalSpaceTransform == null ||
                (_flyCamCamera == null && _flyCamPlayerTransform == null))
                return;

            Vector3 cameraPosition = _flyCamCamera == null
                ? _flyCamPlayerTransform.position
                : _flyCamCamera.transform.position;
            Vector3 offset = cameraPosition - _lockedPersonalSpaceTransform.position;
            float distance = offset.magnitude;
            if (distance <= 0.001f)
            {
                Vector3 cameraForward = _flyCamCamera == null
                    ? _flyCamPlayerTransform.forward
                    : _flyCamCamera.transform.forward;
                Vector3 fallbackDirection = -Vector3.ProjectOnPlane(
                    cameraForward,
                    Vector3.up);
                if (fallbackDirection.sqrMagnitude <= 0.0001f)
                {
                    fallbackDirection = -Vector3.ProjectOnPlane(
                        _lockedPersonalSpaceTransform.forward,
                        Vector3.up);
                }
                if (fallbackDirection.sqrMagnitude <= 0.0001f)
                    fallbackDirection = Vector3.back;

                offset = fallbackDirection.normalized * DefaultTargetCameraDistance;
                distance = offset.magnitude;
            }

            Vector3 direction = offset / distance;
            float worldYaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float playerYaw = GetTargetHorizontalYaw(_lockedPersonalSpaceTransform);
            _targetOrbitYaw = Mathf.DeltaAngle(playerYaw, worldYaw);
            _targetOrbitPitch = Mathf.Clamp(
                Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f)) * Mathf.Rad2Deg,
                -MaximumTargetOrbitPitch,
                MaximumTargetOrbitPitch);
        }

        private static float GetTargetHorizontalYaw(Transform personalSpace)
        {
            Vector3 forward = Vector3.ProjectOnPlane(
                personalSpace.forward,
                Vector3.up);
            if (forward.sqrMagnitude <= 0.0001f)
                return personalSpace.eulerAngles.y;

            forward.Normalize();
            return Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        }

        private Vector3 GetTargetFocusPoint(Component target)
        {
            Vector3 focusPoint = _lockedPersonalSpaceTransform.position;
            Vector3 feet = (Vector3)_playerControllerFeetPositionProperty.GetValue(
                target,
                null);
            Transform head = _playerControllerHeadProperty.GetValue(target, null) as Transform;
            float minimumY = Mathf.Max(
                feet.y + 0.15f,
                focusPoint.y - MaximumTargetFocusOffset);
            float maximumY = Mathf.Min(
                head == null
                    ? focusPoint.y + MaximumTargetFocusOffset
                    : head.position.y - 0.1f,
                focusPoint.y + MaximumTargetFocusOffset);
            if (maximumY < minimumY)
            {
                minimumY = focusPoint.y - MaximumTargetFocusOffset;
                maximumY = focusPoint.y + MaximumTargetFocusOffset;
            }

            _targetFocusHeightOffset = Mathf.Clamp(
                _targetFocusHeightOffset,
                minimumY - focusPoint.y,
                maximumY - focusPoint.y);
            focusPoint.y += _targetFocusHeightOffset;
            return focusPoint;
        }

        private void UpdateTargetCamera()
        {
            if (_targetCameraMode == TargetCameraMode.Off)
                return;

            if (_lockedPlayerController == null ||
                _lockedPersonalSpaceTransform == null ||
                _fpvModeEnabled ||
                _flightPathPlaying)
            {
                ClearTargetCameraLock();
                return;
            }

            if (_flyCamPlayerTransform == null)
                return;

            Component target = _lockedPlayerController;
            float deltaTime = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            if (!_menuOpen)
            {
                if (Cursor.lockState != CursorLockMode.Locked)
                {
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }

                AdjustTargetCameraDistanceFromWheel();
                UpdateTargetOrbitControls(deltaTime);
            }
            Vector3 focusPoint = GetTargetFocusPoint(target);
            float yaw = (GetTargetHorizontalYaw(_lockedPersonalSpaceTransform) +
                _targetOrbitYaw) *
                Mathf.Deg2Rad;
            float pitch = _targetOrbitPitch * Mathf.Deg2Rad;
            float horizontalRadius = Mathf.Cos(pitch) * _targetCameraDistance;
            Vector3 offset = new Vector3(
                Mathf.Sin(yaw) * horizontalRadius,
                Mathf.Sin(pitch) * _targetCameraDistance,
                Mathf.Cos(yaw) * horizontalRadius);
            Vector3 cameraPosition = focusPoint + offset;

            SetFlyCamCameraPose(cameraPosition, focusPoint);
        }

        private void UpdateTargetOrbitControls(float deltaTime)
        {
            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 mouseDelta = mouse.delta.ReadValue();
                _targetOrbitYaw = Mathf.Repeat(
                    _targetOrbitYaw + mouseDelta.x * TargetOrbitMouseSensitivity,
                    360f);
                _targetOrbitPitch = Mathf.Clamp(
                    _targetOrbitPitch - mouseDelta.y * TargetOrbitMouseSensitivity,
                    -MaximumTargetOrbitPitch,
                    MaximumTargetOrbitPitch);
            }

            Keyboard keyboard = Keyboard.current;
            float focusInput =
                (IsPressed(keyboard, Key.E) ? 1f : 0f) -
                (IsPressed(keyboard, Key.Q) ? 1f : 0f);

            _targetFocusHeightOffset = Mathf.Clamp(
                _targetFocusHeightOffset +
                    focusInput * TargetFocusHeightSpeed * deltaTime,
                -MaximumTargetFocusOffset,
                MaximumTargetFocusOffset);
        }

        private void AdjustTargetCameraDistanceFromWheel()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
                return;

            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Approximately(scroll, 0f))
                return;

            _targetCameraDistance = Mathf.Clamp(
                _targetCameraDistance - scroll * TargetCameraScrollSensitivity,
                MinimumTargetCameraDistance,
                MaximumTargetCameraDistance);
        }

        private void SetFlyCamCameraPose(Vector3 cameraPosition, Vector3 focusPoint)
        {
            Vector3 lookDirection = focusPoint - cameraPosition;
            if (lookDirection.sqrMagnitude <= 0.0001f)
                return;

            Transform rigTransform = _flyCamPlayerTransform;
            Transform viewTransform = _flyCamCamera == null
                ? rigTransform
                : _flyCamCamera.transform;
            Quaternion rotation = Quaternion.LookRotation(
                lookDirection.normalized,
                Vector3.up);
            Vector3 rigPosition = cameraPosition;
            if (viewTransform != rigTransform)
            {
                Vector3 localViewOffset =
                    rigTransform.InverseTransformPoint(viewTransform.position);
                rigPosition = cameraPosition - rotation * localViewOffset;
            }

            rigTransform.SetPositionAndRotation(rigPosition, rotation);
            if (viewTransform != rigTransform)
                viewTransform.rotation = rotation;
        }

        private void ClearTargetCameraLock()
        {
            if (_targetCameraOwnsCursorLock)
            {
                if (_menuOpen)
                {
                    _cursorLockBeforeMenu = _targetCameraPreviousCursorLock;
                    _cursorVisibleBeforeMenu = _targetCameraPreviousCursorVisible;
                }
                else if (_photoModeEnabled)
                {
                    _photoModePreviousCursorLock = _targetCameraPreviousCursorLock;
                    _photoModePreviousCursorVisible = _targetCameraPreviousCursorVisible;
                }
                else
                {
                    Cursor.lockState = _targetCameraPreviousCursorLock;
                    Cursor.visible = _targetCameraPreviousCursorVisible;
                }
            }

            _targetCameraOwnsCursorLock = false;
            _lockedPlayerController = null;
            _lockedPersonalSpaceTransform = null;
            _targetCameraMode = TargetCameraMode.Off;
            _targetFocusHeightOffset = 0f;
        }

        
        private void BeginPhotoModeKeyBinding()
        {
            _photoModeCapturePending = true;
            SetStatus("Press a key for photo mode. Escape cancels.");
            RefreshExtrasUi();
        }

        private void CapturePhotoModeKey(Keyboard keyboard)
        {
            if (keyboard == null)
                return;

            foreach (KeyControl control in keyboard.allKeys)
            {
                if (control == null || !control.wasPressedThisFrame)
                    continue;

                Key key = control.keyCode;
                if (key == Key.None)
                    continue;
                if (key == Key.Escape)
                {
                    CancelPhotoModeBindingCapture();
                    SetStatus("Photo mode rebind cancelled.");
                    return;
                }

                _photoModeKey = key;
                _photoModeKeyEntry.Value = key.ToString();
                _photoModeCapturePending = false;
                SetStatus("Photo mode bound to " + FormatKey(key) + ".");
                RefreshExtrasUi();
                MarkSettingsDirty();
                return;
            }
        }

        private void CancelPhotoModeBindingCapture()
        {
            _photoModeCapturePending = false;
            RefreshExtrasUi();
        }

        private void BeginCopyPositionKeyBinding()
        {
            _copyPositionCapturePending = true;
            SetStatus("Press a key to copy the position. Escape cancels.");
            RefreshExtrasUi();
        }

        private void CaptureCopyPositionKey(Keyboard keyboard)
        {
            if (keyboard == null)
                return;

            foreach (KeyControl control in keyboard.allKeys)
            {
                if (control == null || !control.wasPressedThisFrame)
                    continue;

                Key key = control.keyCode;
                if (key == Key.None)
                    continue;
                if (key == Key.Escape)
                {
                    CancelCopyPositionKeyBinding();
                    SetStatus("Copy position rebind cancelled.");
                    return;
                }

                _copyPositionKey = key;
                _copyPositionKeyEntry.Value = key.ToString();
                _copyPositionCapturePending = false;
                SetStatus("Copy position bound to " + FormatKey(key) + ".");
                RefreshExtrasUi();
                MarkSettingsDirty();
                return;
            }
        }

        private void CancelCopyPositionKeyBinding()
        {
            _copyPositionCapturePending = false;
            RefreshExtrasUi();
        }

        private void BeginOrbitLockKeyBinding()
        {
            _orbitLockCapturePending = true;
            SetStatus("Press a key to lock or unlock orbit. Escape cancels.");
            RefreshExtrasUi();
        }

        private void CaptureOrbitLockKey(Keyboard keyboard)
        {
            if (keyboard == null)
                return;

            foreach (KeyControl control in keyboard.allKeys)
            {
                if (control == null || !control.wasPressedThisFrame)
                    continue;

                Key key = control.keyCode;
                if (key == Key.None)
                    continue;
                if (key == Key.Escape)
                {
                    CancelOrbitLockKeyBinding();
                    SetStatus("Orbit lock rebind cancelled.");
                    return;
                }

                _orbitLockKey = key;
                _orbitLockKeyEntry.Value = key.ToString();
                _orbitLockCapturePending = false;
                SetStatus("Orbit lock bound to " + FormatKey(key) + ".");
                RefreshExtrasUi();
                MarkSettingsDirty();
                return;
            }
        }

        private void CancelOrbitLockKeyBinding()
        {
            _orbitLockCapturePending = false;
            RefreshExtrasUi();
        }

        private void CopyPositionToClipboard()
        {
            if (_flyCamPlayerTransform == null)
            {
                SetStatus("Flycam position is unavailable.");
                return;
            }

            Vector3 position = _flyCamPlayerTransform.position;
            GUIUtility.systemCopyBuffer =
                position.x.ToString("0.000", CultureInfo.InvariantCulture) + ", " +
                position.y.ToString("0.000", CultureInfo.InvariantCulture) + ", " +
                position.z.ToString("0.000", CultureInfo.InvariantCulture);
            SetStatus("Flycam position copied to clipboard.");
        }

        private void SetExtrasControlsTab()
        {
            SetControlsTab(2);
        }

        private void ApplyCameraPreset(
            float speed,
            float sensitivity,
            float fieldOfView,
            bool smoothMovement,
            float acceleration,
            float deceleration,
            bool cinematicMovement)
        {
            _movementSpeed = Mathf.Clamp(
                speed,
                MinimumMovementSpeed,
                MaximumMovementSpeed);
            _sensitivity = Mathf.Clamp(
                sensitivity,
                MinimumSensitivity,
                MaximumSensitivity);
            _fieldOfView = Mathf.Clamp(
                fieldOfView,
                MinimumFieldOfView,
                MaximumFieldOfView);
            _smoothMovementEnabled = smoothMovement;
            _accelerationSmoothing = Mathf.Clamp(
                acceleration,
                MinimumSmoothing,
                MaximumSmoothing);
            _decelerationSmoothing = Mathf.Clamp(
                deceleration,
                MinimumSmoothing,
                MaximumSmoothing);
            _cinematicMovement = cinematicMovement;

            _movementEnabledEntry.Value = _movementEnabled;
            _movementSpeedEntry.Value = _movementSpeed;
            _sensitivityEntry.Value = _sensitivity;
            _cinematicMovementEntry.Value = _cinematicMovement;
            if (_movementSlider != null)
                _movementSlider.value = _movementSpeed;
            if (_sensitivitySlider != null)
                _sensitivitySlider.value = _sensitivity;
            if (_fieldOfViewSlider != null)
                _fieldOfViewSlider.value = _fieldOfView;

            ApplySettingsToOriginal();
            ApplyFieldOfView();
            SetStatus("Camera preset applied.");
            RefreshUi();
            MarkSettingsDirty();
        }

        private void BuildExtrasControlsUi(Transform parent)
        {
            CreateText(
                parent,
                "Extras Header",
                "CAMERA PRESETS AND EXTRAS",
                12f,
                0f,
                612f,
                28f,
                18,
                TextAnchor.MiddleCenter);

            CreateText(
                parent,
                "Preset Label",
                "Presets",
                12f,
                36f,
                100f,
                32f,
                16,
                TextAnchor.MiddleLeft);
            CreateButton(
                parent,
                "Cinematic Preset",
                "Cinematic",
                120f,
                36f,
                150f,
                34f,
                delegate
                {
                    ApplyCameraPreset(5f, 30f, 55f, true, 0.08f, 0.06f, true);
                });
            CreateButton(
                parent,
                "Normal Preset",
                "Normal",
                280f,
                36f,
                150f,
                34f,
                delegate
                {
                    ApplyCameraPreset(10f, 45f, 70f, false, 0.15f, 0.1f, false);
                });
            CreateButton(
                parent,
                "Fast Preset",
                "Fast",
                440f,
                36f,
                170f,
                34f,
                delegate
                {
                    ApplyCameraPreset(35f, 60f, 90f, false, 0.15f, 0.1f, false);
                });

            CreateText(
                parent,
                "FOV Label",
                "Camera field of view",
                12f,
                82f,
                300f,
                24f,
                16,
                TextAnchor.MiddleLeft);
            _fieldOfViewValue = CreateText(
                parent,
                "FOV Value",
                string.Empty,
                492f,
                82f,
                132f,
                24f,
                16,
                TextAnchor.MiddleRight);
            _fieldOfViewSlider = CreateSlider(
                parent,
                "FOV Slider",
                12f,
                106f,
                612f,
                26f,
                MinimumFieldOfView,
                MaximumFieldOfView,
                _fieldOfView,
                OnFieldOfViewChanged);

            _smoothingButtonText = CreateButton(
                parent,
                "Smooth Movement Toggle",
                string.Empty,
                12f,
                145f,
                612f,
                36f,
                ToggleSmoothMovement).GetComponentInChildren<Text>();

            CreateText(
                parent,
                "Acceleration Smoothing Label",
                "Acceleration",
                12f,
                190f,
                200f,
                22f,
                15,
                TextAnchor.MiddleLeft);
            _accelerationSmoothingValue = CreateText(
                parent,
                "Acceleration Smoothing Value",
                string.Empty,
                492f,
                190f,
                132f,
                22f,
                15,
                TextAnchor.MiddleRight);
            _accelerationSmoothingSlider = CreateSlider(
                parent,
                "Acceleration Smoothing Slider",
                12f,
                212f,
                612f,
                25f,
                MinimumSmoothing,
                MaximumSmoothing,
                _accelerationSmoothing,
                OnAccelerationSmoothingChanged);

            CreateText(
                parent,
                "Deceleration Smoothing Label",
                "Deceleration",
                12f,
                244f,
                200f,
                22f,
                15,
                TextAnchor.MiddleLeft);
            _decelerationSmoothingValue = CreateText(
                parent,
                "Deceleration Smoothing Value",
                string.Empty,
                492f,
                244f,
                132f,
                22f,
                15,
                TextAnchor.MiddleRight);
            _decelerationSmoothingSlider = CreateSlider(
                parent,
                "Deceleration Smoothing Slider",
                12f,
                266f,
                612f,
                25f,
                MinimumSmoothing,
                MaximumSmoothing,
                _decelerationSmoothing,
                OnDecelerationSmoothingChanged);

            _reticleButtonText = CreateButton(
                parent,
                "Reticle Toggle",
                string.Empty,
                12f,
                304f,
                300f,
                34f,
                ToggleReticle).GetComponentInChildren<Text>();
            _telemetryButtonText = CreateButton(
                parent,
                "Info HUD Toggle",
                string.Empty,
                324f,
                304f,
                300f,
                34f,
                ToggleTelemetry).GetComponentInChildren<Text>();

            _ghostHandsButtonText = CreateButton(
                parent,
                "Ghost Hands Toggle",
                string.Empty,
                12f,
                348f,
                300f,
                36f,
                ToggleGhostHands).GetComponentInChildren<Text>();
            _photoModeButtonText = CreateButton(
                parent,
                "Photo Mode Toggle",
                string.Empty,
                324f,
                348f,
                300f,
                36f,
                TogglePhotoMode).GetComponentInChildren<Text>();

            _alternateAscendDescendButtonText = CreateButton(
                parent,
                "Alternate Ascend/Descend",
                string.Empty,
                12f,
                392f,
                612f,
                36f,
                ToggleAlternateAscendDescend).GetComponentInChildren<Text>();

            _thirdPersonCameraButtonText = CreateButton(
                parent,
                "Third Person Camera Toggle",
                string.Empty,
                12f,
                436f,
                612f,
                34f,
                ToggleThirdPersonCamera).GetComponentInChildren<Text>();

            CreateText(
                parent,
                "Photo Mode Key Label",
                "Photo mode key",
                12f,
                476f,
                190f,
                32f,
                15,
                TextAnchor.MiddleLeft);
            _photoModeKeyText = CreateButton(
                parent,
                "Photo Mode Key",
                FormatKey(_photoModeKey),
                205f,
                476f,
                180f,
                32f,
                BeginPhotoModeKeyBinding).GetComponentInChildren<Text>();
            CreateText(
                parent,
                "Orbit Lock Key Label",
                "Orbit lock key",
                392f,
                476f,
                98f,
                32f,
                14,
                TextAnchor.MiddleLeft);
            _orbitLockKeyText = CreateButton(
                parent,
                "Orbit Lock Key",
                FormatKey(_orbitLockKey),
                492f,
                476f,
                132f,
                32f,
                BeginOrbitLockKeyBinding).GetComponentInChildren<Text>();

            CreateText(
                parent,
                "Copy Position Key Label",
                "Copy position key",
                12f,
                512f,
                190f,
                32f,
                15,
                TextAnchor.MiddleLeft);
            _copyPositionKeyText = CreateButton(
                parent,
                "Copy Position Key",
                FormatKey(_copyPositionKey),
                205f,
                512f,
                180f,
                32f,
                BeginCopyPositionKeyBinding).GetComponentInChildren<Text>();

            _recordPathButtonText = CreateButton(
                parent,
                "Record Flight Path",
                "Record path",
                12f,
                550f,
                142f,
                36f,
                ToggleFlightPathRecording).GetComponentInChildren<Text>();
            _playPathButtonText = CreateButton(
                parent,
                "Play Flight Path",
                "Play path",
                164f,
                550f,
                142f,
                36f,
                ToggleFlightPathPlayback).GetComponentInChildren<Text>();
            CreateButton(
                parent,
                "Save Flight Path",
                "Save",
                316f,
                550f,
                142f,
                36f,
                SaveFlightPath);
            CreateButton(
                parent,
                "Load Flight Path",
                "Load",
                468f,
                550f,
                142f,
                36f,
                LoadFlightPath);

            _flightPathInfoText = CreateText(
                parent,
                "Flight Path Info",
                string.Empty,
                12f,
                592f,
                612f,
                30f,
                14,
                TextAnchor.MiddleCenter);
            _extrasStatusText = CreateText(
                parent,
                "Extras Status",
                string.Empty,
                12f,
                626f,
                612f,
                18f,
                14,
                TextAnchor.MiddleCenter);

            CreateButton(
                parent,
                "Reset Extras",
                "Reset extras",
                138f,
                646f,
                170f,
                40f,
                ResetExtras);
            CreateButton(
                parent,
                "Close Extras",
                "Close",
                328f,
                646f,
                170f,
                40f,
                delegate { SetMenuOpen(false); });

            BuildScreenOverlays();
            RefreshExtrasUi();
        }

        private void RefreshExtrasUi()
        {
            if (_fieldOfViewSlider != null &&
                !Mathf.Approximately(_fieldOfViewSlider.value, _fieldOfView))
            {
                _fieldOfViewSlider.value = _fieldOfView;
            }
            if (_accelerationSmoothingSlider != null &&
                !Mathf.Approximately(
                    _accelerationSmoothingSlider.value,
                    _accelerationSmoothing))
            {
                _accelerationSmoothingSlider.value = _accelerationSmoothing;
            }
            if (_decelerationSmoothingSlider != null &&
                !Mathf.Approximately(
                    _decelerationSmoothingSlider.value,
                    _decelerationSmoothing))
            {
                _decelerationSmoothingSlider.value = _decelerationSmoothing;
            }

            if (_fieldOfViewValue != null)
            {
                _fieldOfViewValue.text =
                    _fieldOfView.ToString("0", CultureInfo.InvariantCulture) + "°";
            }
            if (_accelerationSmoothingValue != null)
            {
                _accelerationSmoothingValue.text =
                    _accelerationSmoothing.ToString("0.00", CultureInfo.InvariantCulture);
            }
            if (_decelerationSmoothingValue != null)
            {
                _decelerationSmoothingValue.text =
                    _decelerationSmoothing.ToString("0.00", CultureInfo.InvariantCulture);
            }
            if (_smoothingButtonText != null)
            {
                _smoothingButtonText.text = _smoothMovementEnabled
                    ? "Smooth movement: ON"
                    : "Smooth movement: OFF";
            }
            if (_thirdPersonCameraButtonText != null)
            {
                _thirdPersonCameraButtonText.text = _thirdPersonCameraEnabled
                    ? "Third Person Camera: ON"
                    : "Third Person Camera: OFF";
            }
            if (_reticleButtonText != null)
                _reticleButtonText.text = _reticleEnabled ? "Reticle: ON" : "Reticle: OFF";
            if (_telemetryButtonText != null)
            {
                _telemetryButtonText.text = _telemetryEnabled
                    ? "Info HUD: ON"
                    : "Info HUD: OFF";
            }
            if (_ghostHandsButtonText != null)
            {
                _ghostHandsButtonText.text = _ghostHandsEnabled
                    ? "Ghost hands: ON"
                    : "Ghost hands: OFF";
            }
            if (_alternateAscendDescendButtonText != null)
            {
                _alternateAscendDescendButtonText.text = _alternateAscendDescend
                    ? "Alternate Ascend/Descend: ON"
                    : "Alternate Ascend/Descend: OFF";
            }
            if (_photoModeButtonText != null)
            {
                _photoModeButtonText.text = _photoModeEnabled
                    ? "Exit photo mode"
                    : "Photo mode: OFF";
            }
            if (_photoModeKeyText != null)
            {
                _photoModeKeyText.text = _photoModeCapturePending
                    ? "Press a key..."
                    : FormatKey(_photoModeKey);
            }
            if (_copyPositionKeyText != null)
            {
                _copyPositionKeyText.text = _copyPositionCapturePending
                    ? "Press a key..."
                    : FormatKey(_copyPositionKey);
            }
            if (_orbitLockKeyText != null)
            {
                _orbitLockKeyText.text = _orbitLockCapturePending
                    ? "Press a key..."
                    : FormatKey(_orbitLockKey);
            }
            if (_recordPathButtonText != null)
            {
                _recordPathButtonText.text = _flightPathRecording
                    ? "Stop recording"
                    : "Record path";
            }
            if (_playPathButtonText != null)
            {
                _playPathButtonText.text = _flightPathPlaying
                    ? "Stop playback"
                    : "Play path";
            }
            if (_flightPathInfoText != null)
            {
                _flightPathInfoText.text =
                    _flightPath.Count.ToString(CultureInfo.InvariantCulture) +
                    " samples  |  saved to UserData\\" + FlightPathFileName;
            }
            UpdateOverlayVisibility();
            RefreshFpvDroneUi();
        }

        private void UpdateExtras()
        {
            EnsureLocalFlyCamPlayer();
            EnsureOverlayUiForActiveFeatures();
            ApplyFieldOfView();
            UpdateFlightPath();
            UpdateFpvDrone();
            UpdateGroundDrone();
            UpdateThirdPersonCamera();
            UpdateFpvAttitudeHud();
            UpdateJetHud();
            UpdateTargetCamera();

            if (_ghostHandsEnabled)
                ApplyGhostHands();

            if (_photoModeEnabled &&
                Time.unscaledTime >= _nextPhotoCanvasSearchTime)
            {
                _nextPhotoCanvasSearchTime = Time.unscaledTime + 0.75f;
                HidePhotoCanvases();
            }

            UpdateTelemetry();
            UpdateOverlayVisibility();
        }

        private void EnsureOverlayUiForActiveFeatures()
        {
            bool needsOverlay = _telemetryEnabled ||
                _reticleEnabled ||
                (_fpvModeEnabled &&
                    (_fpvAttitudeHudEnabled || _fpvJetHudEnabled));
            if (!needsOverlay ||
                _overlayRoot != null ||
                _flyCamPlayerTransform == null ||
                Time.unscaledTime < _nextOverlayUiEnsureTime)
            {
                return;
            }

            _nextOverlayUiEnsureTime = Time.unscaledTime + 1f;
            EnsureUi();
        }

        private void UpdateTelemetry()
        {
            if (_telemetrySpeedText == null ||
                _telemetryFpsText == null ||
                _telemetryPingText == null ||
                _telemetryPlayerCountText == null ||
                !_telemetryEnabled ||
                _photoModeEnabled ||
                _menuOpen)
            {
                return;
            }

            UpdateInfoHudFrameRate();
            UpdateInfoHudNetworkStats();
            if (Time.unscaledTime < _nextTelemetryUpdateTime)
                return;

            _nextTelemetryUpdateTime = Time.unscaledTime + 0.1f;
            if (_flyCamPlayerTransform == null)
            {
                _telemetrySpeedText.text = "Speed: --";
                _telemetryPositionText.text = "Position: unavailable";
                _telemetryChunkText.text = GetCurrentChunkInfo();
                return;
            }

            Vector3 position = _flyCamPlayerTransform.position;
            float deltaTime = _hasLastTelemetryPosition
                ? Time.unscaledTime - _lastTelemetryUpdateTime
                : 0f;
            _telemetrySpeed = _hasLastTelemetryPosition && deltaTime > 0f
                ? Vector3.Distance(position, _lastTelemetryPosition) / deltaTime
                : 0f;
            _lastTelemetryPosition = position;
            _lastTelemetryUpdateTime = Time.unscaledTime;
            _hasLastTelemetryPosition = true;

            _telemetrySpeedText.text =
                "Speed: " + _telemetrySpeed.ToString("0.0", CultureInfo.InvariantCulture) + " m/s";
            _telemetryPositionText.text = "Position: " +
                position.x.ToString("0.0", CultureInfo.InvariantCulture) + ", " +
                position.y.ToString("0.0", CultureInfo.InvariantCulture) + ", " +
                position.z.ToString("0.0", CultureInfo.InvariantCulture);
            _telemetryChunkText.text = GetCurrentChunkInfo();
        }

        private void UpdateInfoHudNetworkStats()
        {
            if (Time.unscaledTime < _nextInfoHudNetworkStatsUpdateTime)
                return;

            _nextInfoHudNetworkStatsUpdateTime =
                Time.unscaledTime + InfoHudNetworkStatsUpdateInterval;
            UpdateInfoHudPlayerCount();
            UpdateInfoHudPing();
        }

        private void UpdateInfoHudPlayerCount()
        {
            if (_telemetryPlayerCountText == null ||
                _playerAllPlayersProperty == null ||
                _playerAllPlayersCountProperty == null)
            {
                if (_telemetryPlayerCountText != null)
                    _telemetryPlayerCountText.text = "Player count: --";
                return;
            }

            object players = _playerAllPlayersProperty.GetValue(null, null);
            if (players == null)
            {
                _telemetryPlayerCountText.text = "Player count: --";
                return;
            }

            int playerCount = (int)_playerAllPlayersCountProperty.GetValue(
                players,
                null);
            _telemetryPlayerCountText.text =
                "Player count: " +
                playerCount.ToString(CultureInfo.InvariantCulture);
        }

        private void UpdateInfoHudPing()
        {
            if (_telemetryPingText == null)
                return;

            object socket = _networkSocketCurrentProperty == null
                ? null
                : _networkSocketCurrentProperty.GetValue(null, null);
            if (socket == null)
            {
                _telemetryPingText.text = "Ping: -- ms";
                return;
            }

            Component displayView = FindLocalLiveDataDisplayView();
            if (displayView != null &&
                displayView.gameObject.activeInHierarchy &&
                _nativePingDisplayType != null &&
                _nativePingDisplayInternalUpdateMethod != null)
            {
                if (_nativePingDisplay == null)
                {
                    _nativePingDisplay =
                        ScriptableObject.CreateInstance(_nativePingDisplayType);
                }

                try
                {
                    _nativePingDisplayInternalUpdateMethod.Invoke(
                        _nativePingDisplay,
                        new object[] { displayView });
                    _infoHudPingWarningLogged = false;
                }
                catch (TargetInvocationException exception)
                {
                    if (!_infoHudPingWarningLogged)
                    {
                        Exception cause = exception.InnerException ?? exception;
                        LoggerInstance.Warning(
                            "Could not refresh the Info HUD ping: " +
                            cause.Message);
                        _infoHudPingWarningLogged = true;
                    }
                }
            }

            float pingSeconds = 0f;
            bool hasPing = false;
            if (_nativePingDisplay != null &&
                _nativePingDisplayGamePingField != null)
            {
                pingSeconds = (float)_nativePingDisplayGamePingField.GetValue(
                    _nativePingDisplay);
                hasPing = pingSeconds > 0f;
            }

            if ((!hasPing || pingSeconds <= 0f) &&
                _pingMessageLastPingInSecondsProperty != null)
            {
                pingSeconds = (float)_pingMessageLastPingInSecondsProperty.GetValue(
                    null,
                    null);
                hasPing = true;
            }

            if (!hasPing ||
                pingSeconds <= 0f ||
                float.IsNaN(pingSeconds) ||
                float.IsInfinity(pingSeconds))
            {
                _telemetryPingText.text = "Ping: -- ms";
                return;
            }

            _telemetryPingText.text =
                "Ping: " +
                Mathf.RoundToInt(pingSeconds * 1000f).ToString(
                    CultureInfo.InvariantCulture) +
                " ms";
        }

        private Component FindLocalLiveDataDisplayView()
        {
            if (_liveDataDisplayViewType == null ||
                _liveDataDisplayViewPlayerControllerField == null ||
                _playerControllerCurrentProperty == null)
            {
                return null;
            }

            object localPlayerController =
                _playerControllerCurrentProperty.GetValue(null, null);
            if (localPlayerController == null)
                return null;

            if (_localLiveDataDisplayView != null &&
                _localLiveDataDisplayView.gameObject.scene.IsValid() &&
                object.ReferenceEquals(
                    _liveDataDisplayViewPlayerControllerField.GetValue(
                        _localLiveDataDisplayView),
                    localPlayerController))
            {
                return _localLiveDataDisplayView;
            }

            _localLiveDataDisplayView = null;
            UnityEngine.Object[] views =
                Resources.FindObjectsOfTypeAll(_liveDataDisplayViewType);
            for (int i = 0; i < views.Length; i++)
            {
                Component view = views[i] as Component;
                if (view == null || !view.gameObject.scene.IsValid())
                    continue;

                object owner =
                    _liveDataDisplayViewPlayerControllerField.GetValue(view);
                if (!object.ReferenceEquals(owner, localPlayerController))
                    continue;

                _localLiveDataDisplayView = view;
                return view;
            }

            return null;
        }

        private void UpdateInfoHudFrameRate()
        {
            float frameTime = Time.unscaledDeltaTime;
            if (frameTime <= 0f || float.IsNaN(frameTime) || float.IsInfinity(frameTime))
                return;

            _infoHudFpsSampleElapsed += frameTime;
            _infoHudFpsSampleFrames++;
            if (_infoHudFpsSampleElapsed < InfoHudFpsSampleWindow)
                return;

            _infoHudFramesPerSecond =
                _infoHudFpsSampleFrames / _infoHudFpsSampleElapsed;
            _infoHudFpsSampleElapsed = 0f;
            _infoHudFpsSampleFrames = 0;
            _telemetryFpsText.text =
                "FPS: " +
                Mathf.RoundToInt(_infoHudFramesPerSecond).ToString(
                    CultureInfo.InvariantCulture);
        }

        private void ResetInfoHudFrameRate()
        {
            _infoHudFpsSampleElapsed = 0f;
            _infoHudFpsSampleFrames = 0;
            _infoHudFramesPerSecond = 0f;
            if (_telemetryFpsText != null)
                _telemetryFpsText.text = "FPS: --";
        }

        private string GetCurrentChunkInfo()
        {
            object previousChunk = null;
            object playerController =
                _playerControllerCurrentProperty.GetValue(null, null);
            if (playerController != null)
            {
                object player =
                    _playerControllerNetworkPlayerProperty.GetValue(
                        playerController,
                        null);
                if (player != null)
                {
                    object chunkManager =
                        _playerChunkManagerProperty.GetValue(player, null);
                    if (chunkManager != null)
                    {
                        previousChunk =
                            _playerChunkProperty.GetValue(chunkManager, null);
                    }
                }
            }

            object chunk = null;
            object chunkLookup = _chunkLookupField.GetValue(null);
            if (chunkLookup != null && _flyCamPlayerTransform != null)
            {
                chunk = _getBestChunkContainingPositionMethod.Invoke(
                    chunkLookup,
                    new object[]
                    {
                        _flyCamPlayerTransform.position,
                        previousChunk
                    });
            }

            if (chunk == null)
                chunk = previousChunk;
            if (chunk == null)
                return "Chunk: unavailable";

            string chunkIdentifier =
                _chunkIdentifierProperty.GetValue(chunk, null) as string;
            string chunkName = string.IsNullOrEmpty(chunkIdentifier)
                ? "Unknown"
                : chunkIdentifier;
            if (chunkName.StartsWith("Chunk ", StringComparison.OrdinalIgnoreCase))
                chunkName = chunkName.Substring("Chunk ".Length);
            uint chunkIndex = (uint)_chunkIndexProperty.GetValue(chunk, null);
            string info = "Chunk: " + chunkName +
                " (#" + chunkIndex.ToString(CultureInfo.InvariantCulture) + ")";

            return info;
        }

        private void ResetExtras()
        {
            StopFlightPath();
            ClearTargetCameraLock();
            ClearThirdPersonCamera();
            if (_photoModeEnabled)
                TogglePhotoMode();

            _fieldOfView = DefaultFieldOfView;
            _smoothMovementEnabled = false;
            _accelerationSmoothing = DefaultAccelerationSmoothing;
            _decelerationSmoothing = DefaultDecelerationSmoothing;
            _reticleEnabled = false;
            _telemetryEnabled = false;
            ResetInfoHudFrameRate();
            _ghostHandsEnabled = false;
            _alternateAscendDescend = false;
            _photoModeKey = Key.F12;
            _copyPositionKey = Key.Z;
            _orbitLockKey = Key.Enter;
            ResetFpvDroneSettings();

            _fieldOfViewEntry.Value = _fieldOfView;
            _smoothMovementEntry.Value = _smoothMovementEnabled;
            _accelerationSmoothingEntry.Value = _accelerationSmoothing;
            _decelerationSmoothingEntry.Value = _decelerationSmoothing;
            _reticleEntry.Value = _reticleEnabled;
            _telemetryEntry.Value = _telemetryEnabled;
            _ghostHandsEntry.Value = _ghostHandsEnabled;
            _alternateAscendDescendEntry.Value = _alternateAscendDescend;
            _photoModeKeyEntry.Value = _photoModeKey.ToString();
            _copyPositionKeyEntry.Value = _copyPositionKey.ToString();
            _orbitLockKeyEntry.Value = _orbitLockKey.ToString();
            RestoreGhostHands();
            ApplyFieldOfView();
            RefreshUi();
            SetStatus("Extras restored to defaults.");
            MarkSettingsDirty();
            SavePreferences();
        }

        private void RestoreExtrasState()
        {
            _flightPathRecording = false;
            _flightPathPlaying = false;
            ClearTargetCameraLock();
            ClearThirdPersonCamera();
            if (_photoModeEnabled)
            {
                _photoModeEnabled = false;
                RestorePhotoCanvases();
                Cursor.lockState = _photoModePreviousCursorLock;
                Cursor.visible = _photoModePreviousCursorVisible;
            }

            RestoreGhostHands();
            RestoreFlyCamCamera();
            if (_nativePingDisplay != null)
            {
                UnityEngine.Object.Destroy(
                    _nativePingDisplay as UnityEngine.Object);
                _nativePingDisplay = null;
            }
            _localLiveDataDisplayView = null;
            if (_overlayRoot != null)
                UnityEngine.Object.Destroy(_overlayRoot);
            RestoreFpvDrone();
        }

        private void BuildScreenOverlays()
        {
            _overlayRoot = new GameObject("BetterFlyCam Extras Overlay", typeof(RectTransform));
            _overlayRoot.transform.SetParent(_canvasObject.transform, false);
            RectTransform root = _overlayRoot.GetComponent<RectTransform>();
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.pivot = new Vector2(0.5f, 0.5f);
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;

            _reticleOverlay = new GameObject("BetterFlyCam Reticle", typeof(RectTransform));
            _reticleOverlay.transform.SetParent(_overlayRoot.transform, false);
            RectTransform reticle = _reticleOverlay.GetComponent<RectTransform>();
            reticle.anchorMin = Vector2.zero;
            reticle.anchorMax = Vector2.one;
            reticle.offsetMin = Vector2.zero;
            reticle.offsetMax = Vector2.zero;
            CreateOverlayLine(
                reticle,
                "Reticle Horizontal",
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(26f, 2f),
                new Color(1f, 1f, 1f, 0.82f));
            CreateOverlayLine(
                reticle,
                "Reticle Vertical",
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(2f, 26f),
                new Color(1f, 1f, 1f, 0.82f));
            CreateOverlayLine(
                reticle,
                "Reticle Center",
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                new Vector2(4f, 4f),
                Color.white);

            _telemetrySpeedText = CreateText(
                _overlayRoot.transform,
                "BetterFlyCam Telemetry Speed",
                "Speed: --",
                18f,
                138f,
                280f,
                24f,
                16,
                TextAnchor.UpperLeft);
            _telemetryPositionText = CreateText(
                _overlayRoot.transform,
                "BetterFlyCam Telemetry Position",
                "Position: --",
                18f,
                18f,
                290f,
                24f,
                16,
                TextAnchor.UpperLeft);
            _telemetryChunkText = CreateText(
                _overlayRoot.transform,
                "BetterFlyCam Info HUD Chunk",
                "Chunk: --",
                18f,
                42f,
                650f,
                24f,
                16,
                TextAnchor.UpperLeft);
            _telemetryFpsText = CreateText(
                _overlayRoot.transform,
                "BetterFlyCam Info HUD FPS",
                "FPS: --",
                18f,
                66f,
                280f,
                24f,
                16,
                TextAnchor.UpperLeft);
            _telemetryPingText = CreateText(
                _overlayRoot.transform,
                "BetterFlyCam Info HUD Ping",
                "Ping: -- ms",
                18f,
                90f,
                280f,
                24f,
                16,
                TextAnchor.UpperLeft);
            _telemetryPlayerCountText = CreateText(
                _overlayRoot.transform,
                "BetterFlyCam Info HUD Player Count",
                "Player count: --",
                18f,
                114f,
                280f,
                24f,
                16,
                TextAnchor.UpperLeft);
            AddTelemetryShadow(_telemetrySpeedText);
            AddTelemetryShadow(_telemetryPositionText);
            AddTelemetryShadow(_telemetryChunkText);
            AddTelemetryShadow(_telemetryFpsText);
            AddTelemetryShadow(_telemetryPingText);
            AddTelemetryShadow(_telemetryPlayerCountText);
            _telemetryCopyButton = CreateButton(
                _overlayRoot.transform,
                "Copy FlyCam Position",
                "Copy",
                315f,
                16f,
                70f,
                26f,
                CopyPositionToClipboard);

            RectTransform attitudePanel = CreateRect(
                _overlayRoot.transform,
                "BetterFlyCam FPV Attitude Panel",
                0f,
                0f,
                248f,
                104f);
            attitudePanel.anchorMin = Vector2.one;
            attitudePanel.anchorMax = Vector2.one;
            attitudePanel.pivot = Vector2.one;
            attitudePanel.anchoredPosition = new Vector2(-18f, -18f);
            _fpvAttitudePanel = attitudePanel.gameObject;
            Image attitudeBackground = _fpvAttitudePanel.AddComponent<Image>();
            attitudeBackground.color = new Color(0.035f, 0.05f, 0.075f, 0.82f);
            attitudeBackground.raycastTarget = false;
            CreateText(
                attitudePanel,
                "FPV Attitude Title",
                "FPV ATTITUDE",
                12f,
                8f,
                224f,
                20f,
                14,
                TextAnchor.MiddleLeft);
            _fpvAttitudeText = CreateText(
                attitudePanel,
                "FPV Attitude Values",
                "YAW   ---\nPITCH ---\nROLL  ---",
                12f,
                29f,
                224f,
                68f,
                18,
                TextAnchor.UpperLeft);
            AddTelemetryShadow(_fpvAttitudeText);
            BuildJetHudOverlay();
            UpdateOverlayVisibility();
        }

        private void BuildJetHudOverlay()
        {
            _fpvJetHudOverlay = new GameObject(
                "BetterFlyCam FPV Jet HUD",
                typeof(RectTransform));
            _fpvJetHudOverlay.transform.SetParent(_overlayRoot.transform, false);
            RectTransform root = _fpvJetHudOverlay.GetComponent<RectTransform>();
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.pivot = new Vector2(0.5f, 0.5f);
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;

            RectTransform headingTape = CreateRect(
                root,
                "FPV HUD Heading Tape",
                0f,
                0f,
                490f,
                34f);
            headingTape.anchorMin = new Vector2(0.5f, 1f);
            headingTape.anchorMax = new Vector2(0.5f, 1f);
            headingTape.pivot = new Vector2(0.5f, 1f);
            headingTape.anchoredPosition = new Vector2(0f, -18f);
            Image headingBackground = headingTape.gameObject.AddComponent<Image>();
            headingBackground.color = new Color(0.025f, 0.08f, 0.11f, 0.42f);
            headingBackground.raycastTarget = false;

            for (int i = 0; i < _fpvJetHudHeadingTicks.Length; i++)
            {
                _fpvJetHudHeadingTicks[i] = CreateJetHudText(
                    headingTape,
                    "Heading Tick " + i.ToString(CultureInfo.InvariantCulture),
                    "000",
                    Vector2.zero,
                    new Vector2(48f, 28f),
                    16,
                    TextAnchor.MiddleCenter);
            }

            CreateJetHudLine(
                headingTape,
                "Heading Pointer",
                new Vector2(0f, -13f),
                new Vector2(3f, 11f),
                new Color(0.38f, 0.95f, 1f, 0.95f));
            _fpvJetHudHeadingText = CreateText(
                root,
                "FPV HUD Heading",
                "HDG 000°",
                760f,
                58f,
                400f,
                26f,
                16,
                TextAnchor.MiddleCenter);
            _fpvJetHudHeadingText.color = new Color(0.38f, 0.95f, 1f, 0.95f);
            AddTelemetryShadow(_fpvJetHudHeadingText);

            _fpvJetHudPitchLadder = CreateRect(
                root,
                "FPV HUD Pitch Ladder",
                0f,
                0f,
                500f,
                500f);
            _fpvJetHudPitchLadder.anchorMin = new Vector2(0.5f, 0.5f);
            _fpvJetHudPitchLadder.anchorMax = new Vector2(0.5f, 0.5f);
            _fpvJetHudPitchLadder.pivot = new Vector2(0.5f, 0.5f);
            _fpvJetHudPitchLadder.anchoredPosition = Vector2.zero;

            for (int pitchTick = -30; pitchTick <= 30; pitchTick += 10)
            {
                if (pitchTick == 0)
                    continue;

                float y = -pitchTick * 5f;
                float segmentWidth = pitchTick % 20 == 0 ? 56f : 42f;
                Color tickColor = new Color(0.38f, 0.95f, 1f, 0.8f);
                CreateJetHudLine(
                    _fpvJetHudPitchLadder,
                    "Pitch Tick Left " + pitchTick.ToString(CultureInfo.InvariantCulture),
                    new Vector2(-48f, y),
                    new Vector2(segmentWidth, 2f),
                    tickColor);
                CreateJetHudLine(
                    _fpvJetHudPitchLadder,
                    "Pitch Tick Right " + pitchTick.ToString(CultureInfo.InvariantCulture),
                    new Vector2(48f, y),
                    new Vector2(segmentWidth, 2f),
                    tickColor);
                string label = Mathf.Abs(pitchTick).ToString(
                    "00",
                    CultureInfo.InvariantCulture);
                CreateJetHudText(
                    _fpvJetHudPitchLadder,
                    "Pitch Label Left " + pitchTick.ToString(CultureInfo.InvariantCulture),
                    label,
                    new Vector2(-98f, y),
                    new Vector2(32f, 22f),
                    13,
                    TextAnchor.MiddleCenter);
                CreateJetHudText(
                    _fpvJetHudPitchLadder,
                    "Pitch Label Right " + pitchTick.ToString(CultureInfo.InvariantCulture),
                    label,
                    new Vector2(98f, y),
                    new Vector2(32f, 22f),
                    13,
                    TextAnchor.MiddleCenter);
            }

            Color markerColor = new Color(0.46f, 1f, 0.74f, 0.95f);
            CreateJetHudLine(
                root,
                "Flight Path Marker Left",
                new Vector2(-62f, 0f),
                new Vector2(42f, 3f),
                markerColor);
            CreateJetHudLine(
                root,
                "Flight Path Marker Right",
                new Vector2(62f, 0f),
                new Vector2(42f, 3f),
                markerColor);
            CreateJetHudLine(
                root,
                "Flight Path Marker Center",
                new Vector2(0f, 0f),
                new Vector2(3f, 3f),
                markerColor);

            _fpvJetHudLeftDataText = CreateText(
                root,
                "FPV HUD Left Data",
                "SPD  --\nALT  --\nV/S  --",
                24f,
                124f,
                240f,
                78f,
                16,
                TextAnchor.UpperLeft);
            _fpvJetHudRightDataText = CreateText(
                root,
                "FPV HUD Right Data",
                "PITCH  --\nROLL   --",
                1656f,
                124f,
                240f,
                56f,
                16,
                TextAnchor.UpperRight);
            _fpvJetHudLeftDataText.color = new Color(0.38f, 0.95f, 1f, 0.95f);
            _fpvJetHudRightDataText.color = new Color(0.38f, 0.95f, 1f, 0.95f);
            AddTelemetryShadow(_fpvJetHudLeftDataText);
            AddTelemetryShadow(_fpvJetHudRightDataText);
        }

        private Text CreateJetHudText(
            Transform parent,
            string name,
            string value,
            Vector2 position,
            Vector2 size,
            int fontSize,
            TextAnchor alignment)
        {
            Text text = CreateText(
                parent,
                name,
                value,
                0f,
                0f,
                size.x,
                size.y,
                fontSize,
                alignment);
            RectTransform rect = text.rectTransform;
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            text.color = new Color(0.38f, 0.95f, 1f, 0.95f);
            AddTelemetryShadow(text);
            return text;
        }

        private static Image CreateJetHudLine(
            Transform parent,
            string name,
            Vector2 position,
            Vector2 size,
            Color color)
        {
            Image line = CreateOverlayLine(
                parent,
                name,
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                size,
                color);
            line.rectTransform.anchoredPosition = position;
            return line;
        }

        private static void AddTelemetryShadow(Text text)
        {
            Shadow shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(1f, -1f);
        }

        private static Image CreateOverlayLine(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 size,
            Color color)
        {
            GameObject lineObject = new GameObject(name, typeof(RectTransform));
            lineObject.transform.SetParent(parent, false);
            RectTransform rect = lineObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            Image image = lineObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private void UpdateOverlayVisibility()
        {
            bool visible = !_photoModeEnabled && !_menuOpen;
            if (_overlayRoot != null)
                _overlayRoot.SetActive(visible);
            if (_reticleOverlay != null)
                _reticleOverlay.SetActive(visible && _reticleEnabled);
            if (_telemetrySpeedText != null)
                _telemetrySpeedText.gameObject.SetActive(visible && _telemetryEnabled);
            if (_telemetryPositionText != null)
                _telemetryPositionText.gameObject.SetActive(visible && _telemetryEnabled);
            if (_telemetryChunkText != null)
                _telemetryChunkText.gameObject.SetActive(visible && _telemetryEnabled);
            if (_telemetryFpsText != null)
                _telemetryFpsText.gameObject.SetActive(visible && _telemetryEnabled);
            if (_telemetryPingText != null)
                _telemetryPingText.gameObject.SetActive(visible && _telemetryEnabled);
            if (_telemetryPlayerCountText != null)
                _telemetryPlayerCountText.gameObject.SetActive(visible && _telemetryEnabled);
            if (_telemetryCopyButton != null)
                _telemetryCopyButton.gameObject.SetActive(visible && _telemetryEnabled);
            if (_fpvAttitudePanel != null)
            {
                _fpvAttitudePanel.SetActive(
                    visible && _fpvAttitudeHudEnabled && _fpvModeEnabled);
            }
            if (_fpvJetHudOverlay != null)
            {
                _fpvJetHudOverlay.SetActive(
                    visible && _fpvJetHudEnabled && _fpvModeEnabled);
            }
        }

        private void UpdateFpvAttitudeHud()
        {
            if (_fpvAttitudeText == null ||
                !_fpvAttitudeHudEnabled ||
                !_fpvModeEnabled)
                return;

            float yaw;
            float pitch;
            float roll;
            if (_fpvModeEnabled && _fpvHasState)
            {
                yaw = _fpvYaw;
                pitch = _fpvPitch;
                roll = _fpvRoll;
            }
            else if (_flyCamPlayerTransform != null)
            {
                Vector3 euler = _flyCamPlayerTransform.rotation.eulerAngles;
                yaw = euler.y;
                pitch = NormalizeFpvAngle(euler.x);
                roll = NormalizeFpvAngle(euler.z);
            }
            else
            {
                _fpvAttitudeText.text = "YAW   ---\nPITCH ---\nROLL  ---";
                return;
            }

            int yawDegrees = Mathf.FloorToInt(Mathf.Repeat(yaw, 360f));
            _fpvAttitudeText.text =
                "YAW   " + yawDegrees.ToString("000", CultureInfo.InvariantCulture) + "°\n" +
                "PITCH " + FormatFpvAttitudeAngle(pitch) + "°\n" +
                "ROLL  " + FormatFpvAttitudeAngle(roll) + "°";
        }

        private void UpdateJetHud()
        {
            if (!_fpvJetHudEnabled ||
                !_fpvModeEnabled ||
                _fpvJetHudOverlay == null)
                return;

            if (_flyCamPlayerTransform == null)
            {
                _fpvJetHudHeadingText.text = "HDG ---";
                _fpvJetHudLeftDataText.text = "SPD  --\nALT  --\nV/S  --";
                _fpvJetHudRightDataText.text = "PITCH  --\nROLL   --";
                return;
            }

            Vector3 position = _flyCamPlayerTransform.position;
            Vector3 euler = _flyCamPlayerTransform.rotation.eulerAngles;
            float yaw = _fpvModeEnabled && _fpvHasState ? _fpvYaw : euler.y;
            float pitch = _fpvModeEnabled && _fpvHasState
                ? _fpvPitch
                : NormalizeFpvAngle(euler.x);
            float roll = _fpvModeEnabled && _fpvHasState
                ? _fpvRoll
                : NormalizeFpvAngle(euler.z);
            float deltaTime = Time.unscaledTime - _jetHudLastUpdateTime;
            if (_fpvModeEnabled && _fpvHasState)
            {
                _jetHudSpeed = _fpvVelocity.magnitude;
                _jetHudVerticalSpeed = _fpvVelocity.y;
            }
            else if (_hasJetHudLastPosition && deltaTime > 0f)
            {
                Vector3 frameVelocity =
                    (position - _jetHudLastPosition) / deltaTime;
                _jetHudSpeed = frameVelocity.magnitude;
                _jetHudVerticalSpeed = frameVelocity.y;
            }

            _jetHudLastPosition = position;
            _jetHudLastUpdateTime = Time.unscaledTime;
            _hasJetHudLastPosition = true;

            float heading = Mathf.Repeat(yaw, 360f);
            int baseHeading = Mathf.FloorToInt(heading / 15f) * 15;
            float headingFraction = (heading - baseHeading) / 15f;
            for (int i = 0; i < _fpvJetHudHeadingTicks.Length; i++)
            {
                int relativeTick = i - 3;
                int tickHeading = (baseHeading + relativeTick * 15) % 360;
                if (tickHeading < 0)
                    tickHeading += 360;

                Text tick = _fpvJetHudHeadingTicks[i];
                tick.text = tickHeading.ToString(
                    "000",
                    CultureInfo.InvariantCulture);
                tick.rectTransform.anchoredPosition = new Vector2(
                    relativeTick * 58f - headingFraction * 58f,
                    0f);
                tick.color = relativeTick == 0
                    ? new Color(0.58f, 1f, 1f, 1f)
                    : new Color(0.38f, 0.95f, 1f, 0.88f);
            }

            _fpvJetHudHeadingText.text =
                "HDG " + Mathf.FloorToInt(heading).ToString(
                    "000",
                    CultureInfo.InvariantCulture) + "°";
            _fpvJetHudPitchLadder.anchoredPosition = new Vector2(
                0f,
                -pitch * 5f);
            _fpvJetHudPitchLadder.localRotation = Quaternion.Euler(
                0f,
                0f,
                -roll);

            _fpvJetHudLeftDataText.text =
                "SPD  " + _jetHudSpeed.ToString("0.0", CultureInfo.InvariantCulture) + " m/s\n" +
                "ALT  " + position.y.ToString("0.0", CultureInfo.InvariantCulture) + " m\n" +
                "V/S  " + FormatJetHudSignedValue(_jetHudVerticalSpeed) + " m/s";
            _fpvJetHudRightDataText.text =
                "PITCH " + FormatFpvAttitudeAngle(pitch) + "°\n" +
                "ROLL  " + FormatFpvAttitudeAngle(roll) + "°";
        }

        private static string FormatJetHudSignedValue(float value)
        {
            string formatted = value.ToString("0.0", CultureInfo.InvariantCulture);
            return value > 0f ? "+" + formatted : formatted;
        }

        private static string FormatFpvAttitudeAngle(float angle)
        {
            int degrees = Mathf.RoundToInt(NormalizeFpvAngle(angle));
            if (degrees > 0)
            {
                return "+" +
                    degrees.ToString("000", CultureInfo.InvariantCulture);
            }

            return degrees.ToString("000", CultureInfo.InvariantCulture);
        }

        private void HidePhotoCanvases()
        {
            Canvas[] canvases = Resources.FindObjectsOfTypeAll<Canvas>();
            for (int i = 0; i < canvases.Length; i++)
            {
                Canvas canvas = canvases[i];
                if (canvas == null ||
                    canvas.renderMode != RenderMode.ScreenSpaceOverlay ||
                    !canvas.gameObject.scene.IsValid() ||
                    (_canvasObject != null &&
                        canvas.transform.IsChildOf(_canvasObject.transform)))
                {
                    continue;
                }

                int id = canvas.GetInstanceID();
                if (!_photoCanvasStates.ContainsKey(id))
                    _photoCanvasStates.Add(id, new PhotoCanvasState(canvas));
                canvas.enabled = false;
            }
        }

        private void RestorePhotoCanvases()
        {
            foreach (KeyValuePair<int, PhotoCanvasState> pair in _photoCanvasStates)
            {
                Canvas canvas = pair.Value.Canvas.Target as Canvas;
                if (canvas != null)
                    canvas.enabled = pair.Value.Enabled;
            }
            _photoCanvasStates.Clear();
        }

        private void ApplyGhostHands()
        {
            object playerController =
                _playerControllerCurrentProperty.GetValue(null, null);
            if (playerController == null)
            {
                SetGhostHandIndicatorActive(_leftGhostHandIndicator, false);
                SetGhostHandIndicatorActive(_rightGhostHandIndicator, false);
                LogMissingGhostHandIndicators();
                return;
            }

            object leftController =
                _playerControllerLeftControllerProperty.GetValue(playerController, null);
            object rightController =
                _playerControllerRightControllerProperty.GetValue(playerController, null);
            object leftHand = leftController == null
                ? null
                : _controllerHandProperty.GetValue(leftController, null);
            object rightHand = rightController == null
                ? null
                : _controllerHandProperty.GetValue(rightController, null);

            bool foundLeft = ApplyGhostHandIndicator(
                ref _leftGhostHandIndicator,
                leftHand,
                true);
            bool foundRight = ApplyGhostHandIndicator(
                ref _rightGhostHandIndicator,
                rightHand,
                false);
            if (foundLeft || foundRight)
                _ghostHandDiscoveryWarningLogged = false;
            else
                LogMissingGhostHandIndicators();
        }

        private bool ApplyGhostHandIndicator(
            ref GameObject indicator,
            object hand,
            bool isLeft)
        {
            if (hand == null)
            {
                SetGhostHandIndicatorActive(indicator, false);
                return false;
            }

            Transform handTransform = _handIKTargetProperty.GetValue(hand, null) as Transform;
            if (handTransform == null)
                handTransform = _handIKWristProperty.GetValue(hand, null) as Transform;
            if (handTransform == null)
            {
                SetGhostHandIndicatorActive(indicator, false);
                return false;
            }

            if (indicator == null)
                indicator = CreateGhostHandIndicator(isLeft);
            if (indicator == null)
                return false;

            indicator.transform.SetPositionAndRotation(
                handTransform.position,
                handTransform.rotation);
            object interactor = _handInteractorProperty.GetValue(hand, null);
            bool visible = interactor == null ||
                !(bool)_interactorIsInteractingProperty.GetValue(interactor, null);
            SetGhostHandIndicatorActive(indicator, visible);
            return true;
        }

        private GameObject CreateGhostHandIndicator(bool isLeft)
        {
            if (_ghostHandIndicatorMaterial == null)
            {
                Shader shader = Shader.Find("Unlit/Transparent");
                if (shader == null)
                    shader = Shader.Find("Sprites/Default");
                if (shader == null)
                    shader = Shader.Find("Standard");
                if (shader == null)
                {
                    if (!_ghostHandShaderWarningLogged)
                    {
                        LoggerInstance.Error(
                            "Could not find a shader for the non-functional ghost-hand indicators.");
                        _ghostHandShaderWarningLogged = true;
                    }
                    return null;
                }

                _ghostHandIndicatorMaterial = CreateGhostHandMaterial(
                    shader,
                    new Color(0.30f, 0.32f, 0.35f, 0.16f));
                _ghostHandInnerMaterial = CreateGhostHandMaterial(
                    shader,
                    new Color(0.38f, 0.40f, 0.43f, 0.34f));
            }

            GameObject indicator = new GameObject(
                "BetterFlyCam Ghost Hand Indicator " + (isLeft ? "Left" : "Right"));
            CreateGhostHandPart(
                indicator.transform,
                "Palm",
                Vector3.zero,
                new Vector3(0.095f, 0.03f, 0.09f),
                Quaternion.identity,
                _ghostHandIndicatorMaterial);

            CreateGhostHandPart(
                indicator.transform,
                "Palm Interior",
                new Vector3(0f, 0.0165f, 0.005f),
                new Vector3(0.07f, 0.002f, 0.06f),
                Quaternion.identity,
                _ghostHandInnerMaterial);

            for (int i = 0; i < 4; i++)
            {
                float fingerX = -0.033f + (i * 0.022f);
                float fingerLength = i == 0 || i == 3 ? 0.055f : 0.075f;
                CreateGhostHandPart(
                    indicator.transform,
                    "Finger " + (i + 1).ToString(CultureInfo.InvariantCulture),
                    new Vector3(fingerX, 0.003f, 0.073f),
                    new Vector3(0.016f, 0.02f, fingerLength),
                    Quaternion.identity,
                    _ghostHandIndicatorMaterial);
            }

            float thumbSide = isLeft ? -1f : 1f;
            CreateGhostHandPart(
                indicator.transform,
                "Thumb",
                new Vector3(thumbSide * 0.065f, 0.002f, 0.012f),
                new Vector3(0.022f, 0.02f, 0.055f),
                Quaternion.Euler(0f, thumbSide * 40f, 0f),
                _ghostHandIndicatorMaterial);
            return indicator;
        }

        private static Material CreateGhostHandMaterial(Shader shader, Color color)
        {
            Material material = new Material(shader);
            material.color = color;
            if (string.Equals(shader.name, "Standard", StringComparison.Ordinal))
            {
                material.SetFloat("_Mode", 3f);
                material.SetInt(
                    "_SrcBlend",
                    (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetInt(
                    "_DstBlend",
                    (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetInt("_ZWrite", 0);
                material.DisableKeyword("_ALPHATEST_ON");
                material.EnableKeyword("_ALPHABLEND_ON");
                material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            return material;
        }

        private void CreateGhostHandPart(
            Transform parent,
            string name,
            Vector3 localPosition,
            Vector3 localScale,
            Quaternion localRotation,
            Material material)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;
            part.transform.localRotation = localRotation;

            Collider collider = part.GetComponent<Collider>();
            if (collider != null)
                collider.enabled = false;
            Renderer renderer = part.GetComponent<Renderer>();
            if (renderer != null)
                renderer.sharedMaterial = material;
        }

        private static void SetGhostHandIndicatorActive(
            GameObject indicator,
            bool active)
        {
            if (indicator != null && indicator.activeSelf != active)
                indicator.SetActive(active);
        }

        private void LogMissingGhostHandIndicators()
        {
            if (_ghostHandDiscoveryWarningLogged)
                return;

            LoggerInstance.Warning(
                "Ghost-hand indicators are enabled, but the local player's hand targets are unavailable.");
            _ghostHandDiscoveryWarningLogged = true;
        }

        private void RestoreGhostHands()
        {
            if (_leftGhostHandIndicator != null)
                UnityEngine.Object.Destroy(_leftGhostHandIndicator);
            if (_rightGhostHandIndicator != null)
                UnityEngine.Object.Destroy(_rightGhostHandIndicator);
            if (_ghostHandIndicatorMaterial != null)
                UnityEngine.Object.Destroy(_ghostHandIndicatorMaterial);
            if (_ghostHandInnerMaterial != null)
                UnityEngine.Object.Destroy(_ghostHandInnerMaterial);

            _leftGhostHandIndicator = null;
            _rightGhostHandIndicator = null;
            _ghostHandIndicatorMaterial = null;
            _ghostHandInnerMaterial = null;
            _ghostHandDiscoveryWarningLogged = false;
            _ghostHandShaderWarningLogged = false;
        }
    }
}
