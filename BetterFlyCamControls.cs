using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using HarmonyLib;
using MelonLoader;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;
using UnityEngine.XR;

[assembly: MelonInfo(typeof(BetterFlyCamControls.BetterFlyCamControlsMod), "BetterFlyCamExtra", "1.4.70", "Copilot", "")]
[assembly: MelonGame(null, null)]

namespace BetterFlyCamControls
{
    public sealed partial class BetterFlyCamControlsMod : MelonMod
    {
        private const string HarmonyId = "com.township.betterflycamcontrols";
        private const float DefaultMovementSpeed = 10f;
        private const float DefaultSensitivity = 45f;
        private const float MinimumMovementSpeed = 2f;
        private const float MaximumMovementSpeed = 100f;
        private const float MinimumSensitivity = 5f;
        private const float MaximumSensitivity = 1024f;
        private const float SensitivityAdjustmentRate = 40f;
        private const float MouseWheelSpeedStep = 0.1f;
        private const float KeyboardSpeedStep = 1f;
        private const float PreferenceSaveDelay = 0.5f;

        private enum BindAction
        {
            None = 0,
            ToggleMenu = 1,
            ToggleCursorLock = 2,
            ToggleCinematic = 3,
            SensitivityUp = 4,
            SensitivityDown = 5,
            SpeedUp = 6,
            SpeedDown = 7
        }

        private static readonly BindAction[] BindOrder =
        {
            BindAction.ToggleMenu,
            BindAction.ToggleCursorLock,
            BindAction.ToggleCinematic,
            BindAction.SensitivityUp,
            BindAction.SensitivityDown,
            BindAction.SpeedUp,
            BindAction.SpeedDown
        };

        private static readonly string[] BindingLabels =
        {
            null,
            "Settings panel",
            "Cursor lock",
            "Cinematic movement",
            "Sensitivity up",
            "Sensitivity down",
            "Move speed up",
            "Move speed down"
        };

        private static readonly string[] PreferenceBindingNames =
        {
            null,
            "SettingsPanelKey",
            "CursorLockKey",
            "CinematicMovementKey",
            "SensitivityUpKey",
            "SensitivityDownKey",
            "MoveSpeedUpKey",
            "MoveSpeedDownKey"
        };

        private static readonly Key[] DefaultBindings =
        {
            Key.None,
            Key.RightBracket,
            Key.LeftAlt,
            Key.C,
            Key.Equals,
            Key.Minus,
            Key.PageUp,
            Key.PageDown
        };

        private static BetterFlyCamControlsMod _instance;

        private readonly Key[] _bindings = new Key[8];
        private readonly MelonPreferences_Entry<string>[] _bindingEntries =
            new MelonPreferences_Entry<string>[8];
        private readonly Text[] _bindingTexts = new Text[8];

        private HarmonyLib.Harmony _harmony;
        private MelonPreferences_Category _preferences;
        private MelonPreferences_Entry<bool> _movementEnabledEntry;
        private MelonPreferences_Entry<bool> _scrollWheelSpeedControlEntry;
        private MelonPreferences_Entry<float> _movementSpeedEntry;
        private MelonPreferences_Entry<float> _sensitivityEntry;
        private MelonPreferences_Entry<bool> _cinematicMovementEntry;
        private FieldInfo _originalMovementSpeedField;
        private FieldInfo _originalSensitivityField;
        private FieldInfo _originalCinematicMovementField;

        private bool _movementEnabled;
        private bool _scrollWheelSpeedControlEnabled;
        private float _movementSpeed;
        private float _sensitivity;
        private bool _cinematicMovement;
        private bool _hasOriginalBetterFlyCam;
        private bool _disabledForVr;
        private Type _vrPlayerControllerType;
        private PropertyInfo _vrDetectionCurrentPlayerControllerProperty;
        private bool _invalidOriginalSettingsLogged;
        private bool _restoreOriginalMovementSpeedAfterUpdate;
        private float _originalMovementSpeedBeforeUpdate;
        private bool _menuOpen;
        private bool _settingsDirty;
        private float _nextPreferenceSave;
        private BindAction _captureAction;

        private CursorLockMode _cursorLockBeforeMenu;
        private bool _cursorVisibleBeforeMenu;

        private GameObject _canvasObject;
        private GameObject _createdEventSystemObject;
        private StandaloneInputModule _addedInputModule;
        private RectTransform _panel;
        private Text _movementSpeedValue;
        private Text _sensitivityValue;
        private Text _movementButtonText;
        private Text _cinematicButtonText;
        private Text _scrollWheelSpeedControlButtonText;
        private Text _statusText;
        private Button _movementButton;
        private Button _cinematicButton;
        private Slider _movementSlider;
        private Slider _sensitivitySlider;
        private Font _font;

        public override void OnInitializeMelon()
        {
            ConfigureVrDetection();
            if (IsVrSessionActive())
            {
                DisableForVr();
                return;
            }

            LoadPreferences();

            Type flyCamPlayerType = AccessTools.TypeByName("FlyCamPlayer");
            if (flyCamPlayerType == null)
                throw new TypeLoadException("Could not find the game's FlyCamPlayer type.");

            _harmony = new HarmonyLib.Harmony(HarmonyId);
            PatchFlyCamProperty(flyCamPlayerType, "CameraSensitivity", typeof(float), "CameraSensitivityPostfix");
            PatchFlyCamProperty(flyCamPlayerType, "NormalMoveSpeed", typeof(float), "NormalMoveSpeedPostfix");
            PatchFlyCamProperty(flyCamPlayerType, "IsCinematicMovement", typeof(bool), "CinematicMovementPostfix");
            ConfigureOriginalBetterFlyCam();
            ConfigureNativeInputRebinding();
            ConfigureExtras();

            _instance = this;
            LoggerInstance.Msg("BetterFlyCamExtra loaded. Press ] to open its uGUI panel.");
        }

        public override void OnUpdate()
        {
            if (_disabledForVr)
                return;
            if (IsVrSessionActive())
            {
                DisableForVr();
                return;
            }

            Keyboard keyboard = Keyboard.current;

            if (_captureAction != BindAction.None)
            {
                CaptureBinding(keyboard);
                KeepMenuCursorAvailable();
                SavePreferencesWhenDue();
                return;
            }

            if (_nativeCaptureAction != NativeBinding.None)
            {
                CaptureNativeBinding(keyboard);
                KeepMenuCursorAvailable();
                SavePreferencesWhenDue();
                return;
            }

            if (_photoModeCapturePending)
            {
                CapturePhotoModeKey(keyboard);
                KeepMenuCursorAvailable();
                SavePreferencesWhenDue();
                return;
            }

            if (_copyPositionCapturePending)
            {
                CaptureCopyPositionKey(keyboard);
                KeepMenuCursorAvailable();
                SavePreferencesWhenDue();
                return;
            }

            if (_orbitLockCapturePending)
            {
                CaptureOrbitLockKey(keyboard);
                KeepMenuCursorAvailable();
                SavePreferencesWhenDue();
                return;
            }

            Gamepad gamepad = Gamepad.current;
            if (WasPressed(keyboard, GetBinding(BindAction.ToggleMenu)) ||
                (gamepad != null && gamepad.startButton.wasPressedThisFrame))
            {
                SetMenuOpen(!_menuOpen);
                return;
            }

            if (_menuOpen)
            {
                if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                    SetMenuOpen(false);

                KeepMenuCursorAvailable();
                SavePreferencesWhenDue();
                return;
            }

            if (!_hasOriginalBetterFlyCam)
            {
                if (WasReleased(keyboard, GetBinding(BindAction.ToggleCursorLock)))
                    ToggleCursorLock();

                if (WasReleased(keyboard, GetBinding(BindAction.ToggleCinematic)))
                {
                    _cinematicMovement = !_cinematicMovement;
                    _cinematicMovementEntry.Value = _cinematicMovement;
                    SetStatus(_cinematicMovement
                        ? "Cinematic movement enabled."
                        : "Cinematic movement disabled.");
                    RefreshUi();
                    MarkSettingsDirty();
                }
            }

            if (WasPressed(keyboard, GetBinding(BindAction.SpeedUp)))
                ChangeMovementSpeed(KeyboardSpeedStep);
            if (WasPressed(keyboard, GetBinding(BindAction.SpeedDown)))
                ChangeMovementSpeed(-KeyboardSpeedStep);

            if (!_hasOriginalBetterFlyCam)
            {
                AdjustSensitivityFromKeys(keyboard);
                AdjustMovementSpeedFromWheel();
            }
            HandleExtrasInput(keyboard);
            HandleNativeDeathCloud(keyboard);
            SavePreferencesWhenDue();
        }

        public override void OnLateUpdate()
        {
            if (_disabledForVr)
                return;
            if (IsVrSessionActive())
            {
                DisableForVr();
                return;
            }

            UpdateExtras();
        }

        public override void OnDeinitializeMelon()
        {
            if (_disabledForVr)
                return;

            ShutdownMod();
        }

        private void ConfigureVrDetection()
        {
            Type playerControllerType = AccessTools.TypeByName("PlayerController");
            _vrPlayerControllerType = AccessTools.TypeByName("VRPlayerController");
            _vrDetectionCurrentPlayerControllerProperty =
                playerControllerType == null
                    ? null
                    : AccessTools.Property(playerControllerType, "Current");

            MethodInfo currentGetter =
                _vrDetectionCurrentPlayerControllerProperty == null
                    ? null
                    : _vrDetectionCurrentPlayerControllerProperty.GetGetMethod(true);
            if (_vrPlayerControllerType == null ||
                currentGetter == null ||
                !currentGetter.IsStatic)
            {
                _vrPlayerControllerType = null;
                _vrDetectionCurrentPlayerControllerProperty = null;
                LoggerInstance.Warning(
                    "Could not resolve the VR player controller type; using Unity's active XR-device check.");
            }
        }

        private bool IsVrSessionActive()
        {
            if (XRSettings.isDeviceActive)
                return true;

            if (_vrPlayerControllerType == null ||
                _vrDetectionCurrentPlayerControllerProperty == null)
            {
                return false;
            }

            object currentPlayerController =
                _vrDetectionCurrentPlayerControllerProperty.GetValue(null, null);
            return currentPlayerController != null &&
                _vrPlayerControllerType.IsInstanceOfType(currentPlayerController);
        }

        private void DisableForVr()
        {
            if (_disabledForVr)
                return;

            _disabledForVr = true;
            LoggerInstance.Msg(
                "BetterFlyCamExtra disabled because a VR session is active.");

            if (object.ReferenceEquals(_instance, this))
                ShutdownMod();
        }

        private void ShutdownMod()
        {
            if (_menuOpen)
                SetMenuOpen(false);

            if (_settingsDirty)
                SavePreferences();

            RestoreExtrasState();

            if (_harmony != null)
                _harmony.UnpatchSelf();

            ClearNativeInputState();
            _hasOriginalBetterFlyCam = false;
            if (_canvasObject != null)
                UnityEngine.Object.Destroy(_canvasObject);
            if (_createdEventSystemObject != null)
                UnityEngine.Object.Destroy(_createdEventSystemObject);
            else if (_addedInputModule != null)
                UnityEngine.Object.Destroy(_addedInputModule);

            _instance = null;
            _harmony = null;
        }

        private void LoadPreferences()
        {
            _preferences = MelonPreferences.CreateCategory(
                "BetterFlyCamControls",
                "Better FlyCam Controls");

            _movementEnabledEntry = _preferences.CreateEntry<bool>(
                "MovementEnabled",
                true,
                "Movement enabled",
                "Allow the fly camera to move.",
                false,
                false,
                null,
                null);
            _movementSpeedEntry = _preferences.CreateEntry<float>(
                "MovementSpeed",
                DefaultMovementSpeed,
                "Movement speed",
                "Fly camera movement speed.",
                false,
                false,
                null,
                null);
            _sensitivityEntry = _preferences.CreateEntry<float>(
                "CameraSensitivity",
                DefaultSensitivity,
                "Camera sensitivity",
                "Fly camera mouse sensitivity.",
                false,
                false,
                null,
                null);
            _cinematicMovementEntry = _preferences.CreateEntry<bool>(
                "CinematicMovement",
                false,
                "Cinematic movement",
                "Use the game's cinematic fly camera movement.",
                false,
                false,
                null,
                null);
            _scrollWheelSpeedControlEntry = _preferences.CreateEntry<bool>(
                "ScrollWheelSpeedControlEnabled",
                true,
                "Scroll-wheel speed control",
                "Allow the mouse wheel to change fly camera speed.",
                false,
                false,
                null,
                null);

            _movementEnabled = _movementEnabledEntry.Value;
            _scrollWheelSpeedControlEnabled = _scrollWheelSpeedControlEntry.Value;
            _movementSpeed = ReadFloatPreference(
                _movementSpeedEntry.Value,
                DefaultMovementSpeed,
                MinimumMovementSpeed,
                MaximumMovementSpeed,
                "movement speed");
            _sensitivity = ReadFloatPreference(
                _sensitivityEntry.Value,
                DefaultSensitivity,
                MinimumSensitivity,
                MaximumSensitivity,
                "camera sensitivity");
            _cinematicMovement = _cinematicMovementEntry.Value;

            for (int i = 1; i < DefaultBindings.Length; i++)
            {
                string bindingName = PreferenceBindingNames[i];
                _bindingEntries[i] = _preferences.CreateEntry<string>(
                    bindingName,
                    DefaultBindings[i].ToString(),
                    bindingName,
                    "Key binding for " + BindingLabels[i] + ".",
                    false,
                    false,
                    null,
                    null);
                _bindings[i] = ReadKeyPreference(
                    _bindingEntries[i].Value,
                    DefaultBindings[i],
                    BindingLabels[i]);
            }

            LoadNativePreferences();
            LoadExtrasPreferences();
        }

        private float ReadFloatPreference(
            float value,
            float defaultValue,
            float minimum,
            float maximum,
            string label)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                LoggerInstance.Warning(
                    "Saved " + label + " is not a finite number; using " +
                    defaultValue.ToString("0.0", CultureInfo.InvariantCulture) + ".");
                return defaultValue;
            }

            float clamped = Mathf.Clamp(value, minimum, maximum);
            if (!Mathf.Approximately(value, clamped))
            {
                LoggerInstance.Warning(
                    "Saved " + label + " was outside the supported range and has been clamped.");
            }

            return clamped;
        }

        private Key ReadKeyPreference(string value, Key defaultValue, string label)
        {
            return ReadKeyPreference(value, defaultValue, label, false);
        }

        private Key ReadKeyPreference(
            string value,
            Key defaultValue,
            string label,
            bool allowNone)
        {
            Key parsed;
            if (!string.IsNullOrEmpty(value) &&
                Enum.TryParse<Key>(value, true, out parsed) &&
                (allowNone || parsed != Key.None) &&
                Enum.IsDefined(typeof(Key), parsed))
            {
                return parsed;
            }

            LoggerInstance.Warning(
                "Saved key for " + label + " is invalid; using " +
                FormatKey(defaultValue) + ".");
            return defaultValue;
        }

        private void PatchFlyCamProperty(
            Type flyCamPlayerType,
            string propertyName,
            Type returnType,
            string postfixName)
        {
            PropertyInfo property = AccessTools.Property(flyCamPlayerType, propertyName);
            MethodInfo getter = property == null ? null : property.GetGetMethod(true);
            MethodInfo postfix = GetPatchMethod(postfixName);

            if (getter == null ||
                getter.ReturnType != returnType ||
                postfix == null)
            {
                throw new MissingMemberException(
                    "Could not resolve FlyCamPlayer." + propertyName + " for BetterFlyCamExtra.");
            }

            HarmonyMethod harmonyPostfix = new HarmonyMethod(postfix);
            _harmony.Patch(getter, null, harmonyPostfix, null, null, null);
        }

        private void ConfigureOriginalBetterFlyCam()
        {
            Type originalType = AccessTools.TypeByName("BetterFlyCam.Core");
            if (originalType == null)
            {
                LoggerInstance.Msg("Original BetterFlyCam was not found; using built-in flycam controls.");
                return;
            }

            Type inputHelperType = AccessTools.TypeByName("InputHelper");
            FieldInfo movementSpeedField = AccessTools.Field(originalType, "camSpeed");
            FieldInfo sensitivityField = AccessTools.Field(originalType, "sensitivity");
            FieldInfo cinematicMovementField = AccessTools.Field(originalType, "cinematicCamera");
            MethodInfo getKey = inputHelperType == null
                ? null
                : AccessTools.Method(inputHelperType, "GetKey", new Type[] { typeof(Key) });
            MethodInfo getKeyUp = inputHelperType == null
                ? null
                : AccessTools.Method(inputHelperType, "GetKeyUp", new Type[] { typeof(Key) });
            MethodInfo originalUpdate = AccessTools.Method(originalType, "OnUpdate", Type.EmptyTypes);
            MethodInfo getKeyPrefix = GetPatchMethod("OriginalGetKeyPrefix");
            MethodInfo getKeyUpPrefix = GetPatchMethod("OriginalGetKeyUpPrefix");
            MethodInfo updatePrefix = GetPatchMethod("OriginalUpdatePrefix");
            MethodInfo updatePostfix = GetPatchMethod("OriginalUpdatePostfix");

            if (movementSpeedField == null ||
                movementSpeedField.FieldType != typeof(float) ||
                !movementSpeedField.IsStatic ||
                sensitivityField == null ||
                sensitivityField.FieldType != typeof(float) ||
                !sensitivityField.IsStatic ||
                cinematicMovementField == null ||
                cinematicMovementField.FieldType != typeof(bool) ||
                !cinematicMovementField.IsStatic ||
                getKey == null ||
                getKey.ReturnType != typeof(bool) ||
                getKeyUp == null ||
                getKeyUp.ReturnType != typeof(bool) ||
                originalUpdate == null ||
                getKeyPrefix == null ||
                getKeyUpPrefix == null ||
                updatePrefix == null ||
                updatePostfix == null)
            {
                throw new MissingMemberException(
                    "Could not connect to the installed BetterFlyCam input handler.");
            }

            _originalMovementSpeedField = movementSpeedField;
            _originalSensitivityField = sensitivityField;
            _originalCinematicMovementField = cinematicMovementField;
            _hasOriginalBetterFlyCam = true;

            HarmonyMethod getKeyHarmonyPrefix = new HarmonyMethod(getKeyPrefix);
            getKeyHarmonyPrefix.priority = HarmonyLib.Priority.First;
            _harmony.Patch(getKey, getKeyHarmonyPrefix, null, null, null, null);

            HarmonyMethod getKeyUpHarmonyPrefix = new HarmonyMethod(getKeyUpPrefix);
            getKeyUpHarmonyPrefix.priority = HarmonyLib.Priority.First;
            _harmony.Patch(getKeyUp, getKeyUpHarmonyPrefix, null, null, null, null);

            HarmonyMethod updateHarmonyPrefix = new HarmonyMethod(updatePrefix);
            updateHarmonyPrefix.priority = HarmonyLib.Priority.First;
            HarmonyMethod updateHarmonyPostfix = new HarmonyMethod(updatePostfix);
            _harmony.Patch(
                originalUpdate,
                updateHarmonyPrefix,
                updateHarmonyPostfix,
                null,
                null,
                null);

            ApplySettingsToOriginal();
            LoggerInstance.Msg("Original BetterFlyCam controls are active and remapped.");
        }

        private static MethodInfo GetPatchMethod(string methodName)
        {
            return typeof(BetterFlyCamControlsMod).GetMethod(
                methodName,
                BindingFlags.NonPublic | BindingFlags.Static);
        }

        private void ApplySettingsToOriginal()
        {
            if (!_hasOriginalBetterFlyCam)
                return;

            _originalMovementSpeedField.SetValue(null, _movementSpeed);
            _originalSensitivityField.SetValue(null, _sensitivity);
            _originalCinematicMovementField.SetValue(null, _cinematicMovement);
        }

        private void SyncSettingsFromOriginal()
        {
            float movementSpeed = (float)_originalMovementSpeedField.GetValue(null);
            float sensitivity = (float)_originalSensitivityField.GetValue(null);
            bool cinematicMovement = (bool)_originalCinematicMovementField.GetValue(null);
            if (float.IsNaN(movementSpeed) ||
                float.IsInfinity(movementSpeed) ||
                float.IsNaN(sensitivity) ||
                float.IsInfinity(sensitivity))
            {
                if (!_invalidOriginalSettingsLogged)
                {
                    LoggerInstance.Error(
                        "The original BetterFlyCam produced invalid movement settings; ignoring them.");
                    _invalidOriginalSettingsLogged = true;
                }

                return;
            }

            _invalidOriginalSettingsLogged = false;
            movementSpeed = Mathf.Clamp(
                movementSpeed,
                MinimumMovementSpeed,
                MaximumMovementSpeed);
            sensitivity = Mathf.Clamp(
                sensitivity,
                MinimumSensitivity,
                MaximumSensitivity);

            if (Mathf.Approximately(_movementSpeed, movementSpeed) &&
                Mathf.Approximately(_sensitivity, sensitivity) &&
                _cinematicMovement == cinematicMovement)
                return;

            _movementSpeed = movementSpeed;
            _sensitivity = sensitivity;
            _cinematicMovement = cinematicMovement;
            RefreshUi();
            MarkSettingsDirty();
        }

        private static void CameraSensitivityPostfix(
            object __instance,
            ref float __result)
        {
            if (_instance == null ||
                !_instance.IsLocalFlyCamComponent(__instance))
                return;

            __result = Cursor.lockState == CursorLockMode.Locked
                ? (_instance._thirdPersonCameraEnabled ? 0f : _instance._sensitivity)
                : 0f;
        }

        private static void NormalMoveSpeedPostfix(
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

        private static void CinematicMovementPostfix(ref bool __result)
        {
            if (_instance == null)
                return;

            __result = _instance._cinematicMovement || _instance._smoothMovementEnabled;
        }

        private static bool OriginalGetKeyPrefix(Key __0, ref bool __result)
        {
            if (_instance == null || !_instance._hasOriginalBetterFlyCam)
                return true;

            if (__0 == Key.Equals)
            {
                __result = IsPressed(
                    Keyboard.current,
                    _instance.GetBinding(BindAction.SensitivityUp));
                return false;
            }

            if (__0 == Key.Minus)
            {
                __result = IsPressed(
                    Keyboard.current,
                    _instance.GetBinding(BindAction.SensitivityDown));
                return false;
            }

            return true;
        }

        private static bool OriginalGetKeyUpPrefix(Key __0, ref bool __result)
        {
            if (_instance == null || !_instance._hasOriginalBetterFlyCam)
                return true;

            if (__0 == Key.LeftAlt)
            {
                __result = WasReleased(
                    Keyboard.current,
                    _instance.GetBinding(BindAction.ToggleCursorLock));
                return false;
            }

            if (__0 == Key.C)
            {
                __result = WasReleased(
                    Keyboard.current,
                    _instance.GetBinding(BindAction.ToggleCinematic));
                return false;
            }

            return true;
        }

        private static bool OriginalUpdatePrefix()
        {
            if (_instance == null)
                return true;

            _instance._restoreOriginalMovementSpeedAfterUpdate = false;
            bool runOriginal = !_instance._menuOpen &&
                !_instance._groundDroneModeEnabled &&
                _instance._targetCameraMode == TargetCameraMode.Off;
            Mouse mouse = Mouse.current;
            if (runOriginal &&
                _instance._hasOriginalBetterFlyCam &&
                !_instance._scrollWheelSpeedControlEnabled &&
                mouse != null &&
                !Mathf.Approximately(mouse.scroll.ReadValue().y, 0f))
            {
                _instance._originalMovementSpeedBeforeUpdate =
                    (float)_instance._originalMovementSpeedField.GetValue(null);
                _instance._restoreOriginalMovementSpeedAfterUpdate = true;
            }

            return runOriginal;
        }

        private static void OriginalUpdatePostfix()
        {
            if (_instance == null)
                return;

            if (_instance._restoreOriginalMovementSpeedAfterUpdate)
            {
                _instance._originalMovementSpeedField.SetValue(
                    null,
                    _instance._originalMovementSpeedBeforeUpdate);
                _instance._restoreOriginalMovementSpeedAfterUpdate = false;
            }

            if (_instance._hasOriginalBetterFlyCam)
                _instance.SyncSettingsFromOriginal();
        }

        private void SetMenuOpen(bool open)
        {
            if (open == _menuOpen)
                return;

            if (open)
            {
                if (!EnsureUi())
                    return;

                _cursorLockBeforeMenu = Cursor.lockState;
                _cursorVisibleBeforeMenu = Cursor.visible;
                _menuOpen = true;
                _panel.gameObject.SetActive(true);
                SetNativeInputEnabled(false);
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                FocusFirstSelectableControl();
                SetStatus("Use your controller to navigate; the selected control is highlighted. Escape closes this panel.");
                RefreshUi();
                return;
            }

            _menuOpen = false;
            if (_captureAction != BindAction.None)
            {
                _captureAction = BindAction.None;
                RefreshBindingTexts();
            }
            CancelPhotoModeBindingCapture();
            CancelCopyPositionKeyBinding();
            CancelOrbitLockKeyBinding();
            CancelNativeBindingCapture();
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem != null)
                eventSystem.SetSelectedGameObject(null);
            if (_panel != null)
                _panel.gameObject.SetActive(false);
            Cursor.lockState = _cursorLockBeforeMenu;
            Cursor.visible = _cursorVisibleBeforeMenu;
            SetNativeInputEnabled(true);
            RefreshExtrasUi();
            if (_settingsDirty)
                SavePreferences();
        }

        private bool EnsureUi()
        {
            if (_canvasObject != null)
                return true;

            _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (_font == null)
            {
                Font[] loadedFonts = Resources.FindObjectsOfTypeAll<Font>();
                if (loadedFonts.Length > 0)
                    _font = loadedFonts[0];
            }

            if (_font == null)
            {
                LoggerInstance.Error("Could not find a Unity font; the BetterFlyCam settings panel cannot be created.");
                return false;
            }

            EnsureEventSystem();

            _canvasObject = new GameObject(
                "BetterFlyCam Controls Canvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            UnityEngine.Object.DontDestroyOnLoad(_canvasObject);

            Canvas canvas = _canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30000;

            CanvasScaler scaler = _canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _panel = CreateRect(_canvasObject.transform, "Settings Panel", 0f, 0f, 660f, 860f);
            _panel.anchorMin = new Vector2(0.5f, 0.5f);
            _panel.anchorMax = new Vector2(0.5f, 0.5f);
            _panel.pivot = new Vector2(0.5f, 0.5f);
            _panel.anchoredPosition = Vector2.zero;
            Image panelImage = _panel.gameObject.AddComponent<Image>();
            panelImage.color = new Color(0.075f, 0.085f, 0.11f, 0.97f);

            CreateText(_panel, "Title", "FLYCAM CONTROLS", 24f, 14f, 612f, 34f, 22, TextAnchor.MiddleCenter);
            _betterFlyCamPage = CreateRect(_panel, "BetterFlyCam Page", 12f, 100f, 636f, 740f);
            _nativeControlsPage = CreateRect(_panel, "Native Controls Page", 12f, 100f, 636f, 740f);
            int visibleTabCount = _hasOriginalBetterFlyCam ? 5 : 4;
            float tabGap = 4f;
            float tabWidth = (632f - ((visibleTabCount - 1) * tabGap)) /
                visibleTabCount;
            float tabStep = tabWidth + tabGap;
            int nativeTabIndex = _hasOriginalBetterFlyCam ? 1 : 0;
            _betterFlyCamTabButton = CreateButton(
                _panel,
                "BetterFlyCam Tab",
                "BetterFlyCam",
                14f,
                56f,
                tabWidth,
                34f,
                delegate { SetNativeControlsTab(false); });
            _nativeControlsTabButton = CreateButton(
                _panel,
                "Native Controls Tab",
                "Native Controls",
                14f + nativeTabIndex * tabStep,
                56f,
                tabWidth,
                34f,
                delegate { SetNativeControlsTab(true); });
            _extrasTabButton = CreateButton(
                _panel,
                "Extras Tab",
                "Extras",
                14f + (nativeTabIndex + 1) * tabStep,
                56f,
                tabWidth,
                34f,
                SetExtrasControlsTab);
            _fpvTabButton = CreateButton(
                _panel,
                "FPV Drone Tab",
                "FPV Drone",
                14f + (nativeTabIndex + 2) * tabStep,
                56f,
                tabWidth,
                34f,
                SetFpvDroneTab);
            _groundDroneTabButton = CreateButton(
                _panel,
                "Ground Drone Tab",
                "Ground Drone",
                14f + (nativeTabIndex + 3) * tabStep,
                56f,
                tabWidth,
                34f,
                SetGroundDroneTab);
            _betterFlyCamTabButton.gameObject.SetActive(_hasOriginalBetterFlyCam);
            if (_hasOriginalBetterFlyCam)
            {
                _betterFlyCamTabButton.GetComponentInChildren<Text>().fontSize = 12;
                _nativeControlsTabButton.GetComponentInChildren<Text>().fontSize = 12;
                _extrasTabButton.GetComponentInChildren<Text>().fontSize = 12;
                _fpvTabButton.GetComponentInChildren<Text>().fontSize = 12;
                _groundDroneTabButton.GetComponentInChildren<Text>().fontSize = 12;
            }

            CreateText(
                _betterFlyCamPage,
                "Instructions",
                "Adjust fly speed and sensitivity, toggle movement, and rebind controls.",
                12f,
                0f,
                612f,
                28f,
                15,
                TextAnchor.MiddleCenter);

            CreateText(_betterFlyCamPage, "Movement Speed Label", "Movement speed", 12f, 40f, 250f, 24f, 17, TextAnchor.MiddleLeft);
            _movementSpeedValue = CreateText(
                _betterFlyCamPage,
                "Movement Speed Value",
                string.Empty,
                492f,
                40f,
                132f,
                24f,
                17,
                TextAnchor.MiddleRight);
            _movementSlider = CreateSlider(
                _betterFlyCamPage,
                "Movement Speed Slider",
                12f,
                64f,
                612f,
                30f,
                MinimumMovementSpeed,
                MaximumMovementSpeed,
                _movementSpeed,
                OnMovementSpeedChanged);

            CreateText(_betterFlyCamPage, "Sensitivity Label", "Camera sensitivity", 12f, 103f, 250f, 24f, 17, TextAnchor.MiddleLeft);
            _sensitivityValue = CreateText(
                _betterFlyCamPage,
                "Sensitivity Value",
                string.Empty,
                492f,
                103f,
                132f,
                24f,
                17,
                TextAnchor.MiddleRight);
            _sensitivitySlider = CreateSlider(
                _betterFlyCamPage,
                "Sensitivity Slider",
                12f,
                127f,
                612f,
                30f,
                MinimumSensitivity,
                MaximumSensitivity,
                _sensitivity,
                OnSensitivityChanged);

            _movementButton = CreateButton(
                _betterFlyCamPage,
                "Movement Toggle",
                "Movement",
                12f,
                166f,
                612f,
                38f,
                ToggleMovement);
            _movementButtonText = _movementButton.GetComponentInChildren<Text>();
            _cinematicButton = CreateButton(
                _betterFlyCamPage,
                "Cinematic Toggle",
                "Cinematic movement",
                12f,
                210f,
                300f,
                38f,
                ToggleCinematicMovement);
            _cinematicButtonText = _cinematicButton.GetComponentInChildren<Text>();
            _scrollWheelSpeedControlButtonText = CreateButton(
                _betterFlyCamPage,
                "Scroll Wheel Speed Control Toggle",
                string.Empty,
                324f,
                210f,
                300f,
                38f,
                ToggleScrollWheelSpeedControl).GetComponentInChildren<Text>();
            _scrollWheelSpeedControlButtonText.fontSize = 14;

            CreateText(_betterFlyCamPage, "Bindings Heading", "KEY BINDINGS  (click a row, then press a key)", 12f, 258f, 612f, 25f, 16, TextAnchor.MiddleLeft);
            for (int i = 0; i < BindOrder.Length; i++)
            {
                BindAction action = BindOrder[i];
                int bindingIndex = (int)action;
                Button button = CreateButton(
                    _betterFlyCamPage,
                    "Binding " + BindingLabels[bindingIndex],
                    GetBindingText(action),
                    12f,
                    286f + (i * 38f),
                    612f,
                    32f,
                    delegate { BeginBinding(action); });
                _bindingTexts[bindingIndex] = button.GetComponentInChildren<Text>();
            }

            _statusText = CreateText(
                _betterFlyCamPage,
                "Status",
                string.Empty,
                12f,
                563f,
                612f,
                30f,
                14,
                TextAnchor.MiddleCenter);

            CreateButton(_betterFlyCamPage, "Reset Defaults", "Reset defaults", 138f, 615f, 170f, 40f, ResetDefaults);
            CreateButton(_betterFlyCamPage, "Close Panel", "Close", 328f, 615f, 170f, 40f, delegate { SetMenuOpen(false); });

            BuildNativeControlsUi(_nativeControlsPage);
            _extrasPage = CreateRect(_panel, "Extras Page", 12f, 100f, 636f, 740f);
            BuildExtrasControlsUi(_extrasPage);
            _fpvPage = CreateRect(_panel, "FPV Drone Page", 12f, 100f, 636f, 740f);
            BuildFpvDroneUi(_fpvPage);
            _groundDronePage = CreateRect(_panel, "Ground Drone Page", 12f, 100f, 636f, 740f);
            BuildGroundDroneUi(_groundDronePage);
            SetControlsTab(_hasOriginalBetterFlyCam ? 0 : 1);
            _panel.gameObject.SetActive(false);
            RefreshUi();
            return true;
        }

        private void SetControlsTab(int tab)
        {
            if (tab < 0 || tab > 4)
                throw new ArgumentOutOfRangeException("tab");
            if (tab == 0 && !_hasOriginalBetterFlyCam)
                tab = 1;

            if (_captureAction != BindAction.None)
            {
                _captureAction = BindAction.None;
                RefreshBindingTexts();
            }
            if (_nativeCaptureAction != NativeBinding.None)
                CancelNativeBindingCapture();
            if (_photoModeCapturePending)
                CancelPhotoModeBindingCapture();
            if (_copyPositionCapturePending)
                CancelCopyPositionKeyBinding();
            if (_orbitLockCapturePending)
                CancelOrbitLockKeyBinding();

            _nativeTabActive = tab == 1;
            _extrasTabActive = tab == 2;
            _fpvTabActive = tab == 3;
            _groundDroneTabActive = tab == 4;
            _betterFlyCamPage.gameObject.SetActive(tab == 0);
            _nativeControlsPage.gameObject.SetActive(tab == 1);
            _extrasPage.gameObject.SetActive(tab == 2);
            _fpvPage.gameObject.SetActive(tab == 3);
            _groundDronePage.gameObject.SetActive(tab == 4);
            StyleTab(_betterFlyCamTabButton, tab == 0);
            StyleTab(_nativeControlsTabButton, tab == 1);
            StyleTab(_extrasTabButton, tab == 2);
            StyleTab(_fpvTabButton, tab == 3);
            StyleTab(_groundDroneTabButton, tab == 4);
            FocusFirstSelectableControl();
            RefreshNativeControlsUi();
            RefreshExtrasUi();
            RefreshFpvDroneUi();
            RefreshGroundDroneUi();
        }

        private void FocusFirstSelectableControl()
        {
            if (!_menuOpen || _panel == null)
                return;

            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
                return;

            Selectable[] selectables = _panel.GetComponentsInChildren<Selectable>(false);
            for (int i = 0; i < selectables.Length; i++)
            {
                Selectable selectable = selectables[i];
                if (selectable == null ||
                    !selectable.isActiveAndEnabled ||
                    !selectable.IsInteractable())
                {
                    continue;
                }

                eventSystem.SetSelectedGameObject(selectable.gameObject);
                return;
            }

            eventSystem.SetSelectedGameObject(null);
        }

        private void EnsureEventSystem()
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null)
            {
                _createdEventSystemObject = new GameObject(
                    "BetterFlyCam Controls EventSystem",
                    typeof(EventSystem),
                    typeof(StandaloneInputModule));
                UnityEngine.Object.DontDestroyOnLoad(_createdEventSystemObject);
                return;
            }

            if (eventSystem.GetComponent<BaseInputModule>() == null)
                _addedInputModule = eventSystem.gameObject.AddComponent<StandaloneInputModule>();
        }

        private Slider CreateSlider(
            Transform parent,
            string name,
            float x,
            float top,
            float width,
            float height,
            float minimum,
            float maximum,
            float initialValue,
            Action<float> onValueChanged)
        {
            RectTransform root = CreateRect(parent, name, x, top, width, height);
            Slider slider = root.gameObject.AddComponent<Slider>();
            slider.transition = Selectable.Transition.ColorTint;
            ColorBlock sliderColors = slider.colors;
            sliderColors.normalColor = Color.white;
            sliderColors.highlightedColor = new Color(0.72f, 0.88f, 1f, 1f);
            sliderColors.selectedColor = new Color(0.35f, 0.88f, 1f, 1f);
            sliderColors.pressedColor = new Color(0.65f, 0.82f, 0.94f, 1f);
            slider.colors = sliderColors;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = minimum;
            slider.maxValue = maximum;
            slider.wholeNumbers = false;

            RectTransform backgroundRect = CreateStretchRect(
                root,
                "Background",
                new Vector2(0f, 0.3f),
                new Vector2(1f, 0.7f),
                new Vector2(8f, 0f),
                new Vector2(-8f, 0f));
            Image background = backgroundRect.gameObject.AddComponent<Image>();
            background.color = new Color(0.19f, 0.21f, 0.26f, 1f);

            RectTransform fillArea = CreateStretchRect(
                root,
                "Fill Area",
                new Vector2(0f, 0.3f),
                new Vector2(1f, 0.7f),
                new Vector2(8f, 0f),
                new Vector2(-8f, 0f));
            RectTransform fillRect = CreateStretchRect(
                fillArea,
                "Fill",
                Vector2.zero,
                Vector2.one,
                Vector2.zero,
                Vector2.zero);
            Image fill = fillRect.gameObject.AddComponent<Image>();
            fill.color = new Color(0.27f, 0.62f, 0.9f, 1f);

            RectTransform handleArea = CreateStretchRect(
                root,
                "Handle Slide Area",
                Vector2.zero,
                Vector2.one,
                new Vector2(8f, 0f),
                new Vector2(-8f, 0f));
            RectTransform handleRect = CreateStretchRect(
                handleArea,
                "Handle",
                new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f),
                Vector2.zero,
                Vector2.zero);
            handleRect.sizeDelta = new Vector2(20f, 20f);
            Image handle = handleRect.gameObject.AddComponent<Image>();
            handle.color = Color.white;

            slider.targetGraphic = handle;
            slider.fillRect = fillRect;
            slider.handleRect = handleRect;
            slider.value = initialValue;
            slider.onValueChanged.AddListener(delegate(float value) { onValueChanged(value); });
            return slider;
        }

        private Button CreateButton(
            Transform parent,
            string name,
            string label,
            float x,
            float top,
            float width,
            float height,
            Action onClick)
        {
            RectTransform rect = CreateRect(parent, name, x, top, width, height);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(0.17f, 0.22f, 0.31f, 1f);

            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.17f, 0.22f, 0.31f, 1f);
            colors.highlightedColor = new Color(0.24f, 0.40f, 0.55f, 1f);
            colors.selectedColor = new Color(0.05f, 0.48f, 0.72f, 1f);
            colors.pressedColor = new Color(0.12f, 0.18f, 0.27f, 1f);
            button.colors = colors;
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.Automatic;
            button.navigation = navigation;

            CreateText(rect, "Label", label, 10f, 2f, width - 20f, height - 4f, 16, TextAnchor.MiddleCenter);
            button.onClick.AddListener(delegate { onClick(); });
            return button;
        }

        private Text CreateText(
            Transform parent,
            string name,
            string value,
            float x,
            float top,
            float width,
            float height,
            int fontSize,
            TextAnchor alignment)
        {
            RectTransform rect = CreateRect(parent, name, x, top, width, height);
            Text text = rect.gameObject.AddComponent<Text>();
            text.font = _font;
            text.text = value;
            text.fontSize = fontSize;
            text.color = new Color(0.92f, 0.94f, 0.98f, 1f);
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private static RectTransform CreateRect(
            Transform parent,
            string name,
            float x,
            float top,
            float width,
            float height)
        {
            GameObject gameObject = new GameObject(name, typeof(RectTransform));
            gameObject.transform.SetParent(parent, false);

            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -top);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        private static RectTransform CreateStretchRect(
            Transform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax)
        {
            GameObject gameObject = new GameObject(name, typeof(RectTransform));
            gameObject.transform.SetParent(parent, false);

            RectTransform rect = gameObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            return rect;
        }

        private void CaptureBinding(Keyboard keyboard)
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
                    BindAction cancelledAction = _captureAction;
                    _captureAction = BindAction.None;
                    SetStatus("Rebinding " + BindingLabels[(int)cancelledAction] + " cancelled.");
                    RefreshBindingTexts();
                    return;
                }

                if (IsAssignedElsewhere(_captureAction, key))
                {
                    SetStatus(FormatKey(key) + " is already assigned. Choose another key.");
                    return;
                }

                BindAction action = _captureAction;
                _bindings[(int)action] = key;
                _bindingEntries[(int)action].Value = key.ToString();
                _captureAction = BindAction.None;
                SetStatus(BindingLabels[(int)action] + " bound to " + FormatKey(key) + ".");
                RefreshBindingTexts();
                MarkSettingsDirty();
                return;
            }
        }

        private bool IsAssignedElsewhere(BindAction action, Key key)
        {
            for (int i = 0; i < BindOrder.Length; i++)
            {
                BindAction otherAction = BindOrder[i];
                if (otherAction != action && GetBinding(otherAction) == key)
                    return true;
            }

            return false;
        }

        private void BeginBinding(BindAction action)
        {
            _captureAction = action;
            SetStatus("Press a key for " + BindingLabels[(int)action] + ". Escape cancels.");
            RefreshBindingTexts();
        }

        private void ToggleMovement()
        {
            _movementEnabled = !_movementEnabled;
            _movementEnabledEntry.Value = _movementEnabled;
            SetStatus(_movementEnabled ? "Fly camera movement enabled." : "Fly camera movement disabled.");
            RefreshUi();
            MarkSettingsDirty();
        }

        private void ToggleCinematicMovement()
        {
            _cinematicMovement = !_cinematicMovement;
            _cinematicMovementEntry.Value = _cinematicMovement;
            SetStatus(_cinematicMovement
                ? "Cinematic movement enabled."
                : "Cinematic movement disabled.");
            RefreshUi();
            MarkSettingsDirty();
        }

        private void ToggleScrollWheelSpeedControl()
        {
            _scrollWheelSpeedControlEnabled = !_scrollWheelSpeedControlEnabled;
            _scrollWheelSpeedControlEntry.Value = _scrollWheelSpeedControlEnabled;
            SetStatus(_scrollWheelSpeedControlEnabled
                ? "Scroll-wheel speed control enabled."
                : "Scroll-wheel speed control disabled.");
            RefreshUi();
            MarkSettingsDirty();
        }

        private void ToggleCursorLock()
        {
            if (_targetCameraMode != TargetCameraMode.Off)
                return;

            bool lockCursor = Cursor.lockState != CursorLockMode.Locked;
            Cursor.lockState = lockCursor ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !lockCursor;
        }

        private void AdjustSensitivityFromKeys(Keyboard keyboard)
        {
            if (keyboard == null)
                return;

            float adjustment = SensitivityAdjustmentRate * Time.unscaledDeltaTime;
            float nextSensitivity = _sensitivity;
            if (IsPressed(keyboard, GetBinding(BindAction.SensitivityUp)))
                nextSensitivity += adjustment;
            if (IsPressed(keyboard, GetBinding(BindAction.SensitivityDown)))
                nextSensitivity -= adjustment;

            SetSensitivity(nextSensitivity);
        }

        private void AdjustMovementSpeedFromWheel()
        {
            if (!_scrollWheelSpeedControlEnabled ||
                _targetCameraMode != TargetCameraMode.Off ||
                _thirdPersonCameraEnabled)
                return;

            Mouse mouse = Mouse.current;
            if (mouse == null)
                return;

            float scroll = mouse.scroll.ReadValue().y;
            if (!Mathf.Approximately(scroll, 0f))
                ChangeMovementSpeed(scroll * MouseWheelSpeedStep);
        }

        private void ChangeMovementSpeed(float amount)
        {
            float nextSpeed = Mathf.Clamp(
                _movementSpeed + amount,
                MinimumMovementSpeed,
                MaximumMovementSpeed);
            if (Mathf.Approximately(nextSpeed, _movementSpeed))
                return;

            _movementSpeed = nextSpeed;
            if (_movementSlider != null)
                _movementSlider.value = _movementSpeed;
            UpdateValueLabels();
            MarkSettingsDirty();
        }

        private void OnMovementSpeedChanged(float value)
        {
            _movementSpeed = Mathf.Clamp(value, MinimumMovementSpeed, MaximumMovementSpeed);
            UpdateValueLabels();
            MarkSettingsDirty();
        }

        private void OnSensitivityChanged(float value)
        {
            _sensitivity = Mathf.Clamp(value, MinimumSensitivity, MaximumSensitivity);
            UpdateValueLabels();
            MarkSettingsDirty();
        }

        private void SetSensitivity(float value)
        {
            float nextSensitivity = Mathf.Clamp(value, MinimumSensitivity, MaximumSensitivity);
            if (Mathf.Approximately(nextSensitivity, _sensitivity))
                return;

            _sensitivity = nextSensitivity;
            if (_sensitivitySlider != null)
                _sensitivitySlider.value = _sensitivity;
            UpdateValueLabels();
            MarkSettingsDirty();
        }

        private void ResetDefaults()
        {
            _movementEnabled = true;
            _scrollWheelSpeedControlEnabled = true;
            _movementSpeed = DefaultMovementSpeed;
            _sensitivity = DefaultSensitivity;
            _cinematicMovement = false;
            _captureAction = BindAction.None;

            _movementEnabledEntry.Value = _movementEnabled;
            _scrollWheelSpeedControlEntry.Value = _scrollWheelSpeedControlEnabled;
            _movementSpeedEntry.Value = _movementSpeed;
            _sensitivityEntry.Value = _sensitivity;
            _cinematicMovementEntry.Value = _cinematicMovement;

            for (int i = 1; i < DefaultBindings.Length; i++)
            {
                _bindings[i] = DefaultBindings[i];
                _bindingEntries[i].Value = DefaultBindings[i].ToString();
            }

            if (_movementSlider != null)
                _movementSlider.value = _movementSpeed;
            if (_sensitivitySlider != null)
                _sensitivitySlider.value = _sensitivity;

            SetStatus("Settings and key bindings restored to defaults.");
            RefreshUi();
            MarkSettingsDirty();
            SavePreferences();
        }

        private void RefreshUi()
        {
            if (_movementSlider != null &&
                !Mathf.Approximately(_movementSlider.value, _movementSpeed))
            {
                _movementSlider.value = _movementSpeed;
            }

            if (_sensitivitySlider != null &&
                !Mathf.Approximately(_sensitivitySlider.value, _sensitivity))
            {
                _sensitivitySlider.value = _sensitivity;
            }

            if (_movementButtonText != null)
            {
                _movementButtonText.text = _movementEnabled
                    ? "Movement: ENABLED"
                    : "Movement: DISABLED";
            }

            if (_cinematicButtonText != null)
            {
                _cinematicButtonText.text = _cinematicMovement
                    ? "Cinematic movement: ON"
                    : "Cinematic movement: OFF";
            }

            if (_scrollWheelSpeedControlButtonText != null)
            {
                _scrollWheelSpeedControlButtonText.text =
                    _scrollWheelSpeedControlEnabled
                        ? "Scroll-wheel speed: ENABLED"
                        : "Scroll-wheel speed: DISABLED";
            }

            UpdateValueLabels();
            RefreshBindingTexts();
            RefreshNativeControlsUi();
            RefreshExtrasUi();
        }

        private void UpdateValueLabels()
        {
            if (_movementSpeedValue != null)
            {
                _movementSpeedValue.text =
                    _movementSpeed.ToString("0.0", CultureInfo.InvariantCulture);
            }

            if (_sensitivityValue != null)
            {
                _sensitivityValue.text =
                    _sensitivity.ToString("0.0", CultureInfo.InvariantCulture);
            }
        }

        private void RefreshBindingTexts()
        {
            for (int i = 0; i < BindOrder.Length; i++)
            {
                BindAction action = BindOrder[i];
                int index = (int)action;
                if (_bindingTexts[index] == null)
                    continue;

                _bindingTexts[index].text = _captureAction == action
                    ? BindingLabels[index] + ": press a key (Esc to cancel)"
                    : BindingLabels[index] + ": " + FormatKey(GetBinding(action));
            }
        }

        private string GetBindingText(BindAction action)
        {
            return BindingLabels[(int)action] + ": " + FormatKey(GetBinding(action));
        }

        private void SetStatus(string message)
        {
            if (_nativeTabActive && _nativeStatusText != null)
                _nativeStatusText.text = message;
            else if (_extrasTabActive && _extrasStatusText != null)
                _extrasStatusText.text = message;
            else if (_fpvTabActive && _fpvStatusText != null)
                _fpvStatusText.text = message;
            else if (_groundDroneTabActive && _groundDroneStatusText != null)
                _groundDroneStatusText.text = message;
            else if (_statusText != null)
                _statusText.text = message;
        }

        private void MarkSettingsDirty()
        {
            ApplySettingsToOriginal();
            _settingsDirty = true;
            _nextPreferenceSave = Time.unscaledTime + PreferenceSaveDelay;
        }

        private void SavePreferencesWhenDue()
        {
            if (_settingsDirty && Time.unscaledTime >= _nextPreferenceSave)
                SavePreferences();
        }

        private void SavePreferences()
        {
            _movementEnabledEntry.Value = _movementEnabled;
            _scrollWheelSpeedControlEntry.Value = _scrollWheelSpeedControlEnabled;
            _movementSpeedEntry.Value = _movementSpeed;
            _sensitivityEntry.Value = _sensitivity;
            _cinematicMovementEntry.Value = _cinematicMovement;
            for (int i = 1; i < DefaultBindings.Length; i++)
                _bindingEntries[i].Value = _bindings[i].ToString();
            SaveNativePreferences();
            SaveExtrasPreferences();

            MelonPreferences.Save();
            _settingsDirty = false;
        }

        private void KeepMenuCursorAvailable()
        {
            if (!_menuOpen)
                return;

            if (Cursor.lockState != CursorLockMode.None)
                Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible)
                Cursor.visible = true;
        }

        private Key GetBinding(BindAction action)
        {
            return _bindings[(int)action];
        }

        private static bool WasPressed(Keyboard keyboard, Key key)
        {
            KeyControl control = GetKeyControl(keyboard, key);
            return control != null && control.wasPressedThisFrame;
        }

        private static bool WasReleased(Keyboard keyboard, Key key)
        {
            KeyControl control = GetKeyControl(keyboard, key);
            return control != null && control.wasReleasedThisFrame;
        }

        private static bool IsPressed(Keyboard keyboard, Key key)
        {
            KeyControl control = GetKeyControl(keyboard, key);
            return control != null && control.isPressed;
        }

        private static KeyControl GetKeyControl(Keyboard keyboard, Key key)
        {
            if (keyboard == null || key == Key.None)
                return null;

            foreach (KeyControl control in keyboard.allKeys)
            {
                if (control != null && control.keyCode == key)
                    return control;
            }

            return null;
        }

        private static string FormatKey(Key key)
        {
            switch (key)
            {
                case Key.RightBracket:
                    return "]";
                case Key.LeftBracket:
                    return "[";
                case Key.Semicolon:
                    return ";";
                case Key.Equals:
                    return "=";
                case Key.Minus:
                    return "-";
                case Key.LeftAlt:
                    return "Left Alt";
                case Key.RightAlt:
                    return "Right Alt";
                case Key.LeftShift:
                    return "Left Shift";
                case Key.RightShift:
                    return "Right Shift";
                case Key.LeftCtrl:
                    return "Left Ctrl";
                case Key.RightCtrl:
                    return "Right Ctrl";
                case Key.PageUp:
                    return "Page Up";
                case Key.PageDown:
                    return "Page Down";
                default:
                    return key.ToString();
            }
        }
    }
}
