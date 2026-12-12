using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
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
        private enum NativeBinding
        {
            None = 0,
            MoveForward = 1,
            MoveBackward = 2,
            MoveLeft = 3,
            MoveRight = 4,
            Ascend = 5,
            Descend = 6,
            FastMove = 7,
            SlowMove = 8,
            MetaInformation = 9,
            Invisibility = 10,
            Mute = 11,
            AreaMute = 12,
            LightMode = 13,
            NameToggle = 14,
            Screenshot = 15,
            Spark = 16,
            DeathCloud = 17,
            AggroMode = 18,
            AreaMuteModifier = 19,
            DeathCloudModifier = 20,
            QuitGame = 21,
            QuitGameModifier = 22,
            Count = 23
        }

        private static readonly NativeBinding[] NativeBindingOrder =
        {
            NativeBinding.MoveForward,
            NativeBinding.MoveBackward,
            NativeBinding.MoveLeft,
            NativeBinding.MoveRight,
            NativeBinding.Ascend,
            NativeBinding.Descend,
            NativeBinding.FastMove,
            NativeBinding.SlowMove,
            NativeBinding.MetaInformation,
            NativeBinding.Invisibility,
            NativeBinding.Mute,
            NativeBinding.AreaMute,
            NativeBinding.LightMode,
            NativeBinding.NameToggle,
            NativeBinding.Screenshot,
            NativeBinding.Spark,
            NativeBinding.DeathCloud,
            NativeBinding.AggroMode,
            NativeBinding.QuitGame
        };

        private static readonly string[] NativeBindingLabels =
        {
            null,
            "Move forward",
            "Move backward",
            "Move left",
            "Move right",
            "Ascend",
            "Descend",
            "Super speed modifier",
            "Slow movement modifier",
            "Meta information",
            "Invisibility",
            "Mute",
            "Area mute",
            "Light mode",
            "Name toggle",
            "Screenshot",
            "Spark",
            "Mod death cloud",
            "Aggro mode",
            "Area mute modifier",
            "Death cloud modifier",
            "Quit game",
            "Quit game modifier"
        };

        private static readonly string[] NativePreferenceNames =
        {
            null,
            "NativeMoveForwardKey",
            "NativeMoveBackwardKey",
            "NativeMoveLeftKey",
            "NativeMoveRightKey",
            "NativeAscendKey",
            "NativeDescendKey",
            "NativeFastMoveKey",
            "NativeSlowMoveKey",
            "NativeMetaInformationKey",
            "NativeInvisibilityKey",
            "NativeMuteKey",
            "NativeAreaMuteKey",
            "NativeLightModeKey",
            "NativeNameToggleKey",
            "NativeScreenshotKey",
            "NativeSparkKey",
            "NativeDeathCloudKey",
            "NativeAggroModeKey",
            "NativeAreaMuteModifierKey",
            "NativeDeathCloudModifierKey",
            "NativeQuitGameKey",
            "NativeQuitGameModifierKey"
        };

        private static readonly Key[] NativeDefaultKeys =
        {
            Key.None,
            Key.W,
            Key.S,
            Key.A,
            Key.D,
            Key.E,
            Key.Q,
            Key.LeftShift,
            Key.LeftCtrl,
            Key.F,
            Key.I,
            Key.M,
            Key.M,
            Key.L,
            Key.N,
            Key.P,
            Key.K,
            Key.K,
            Key.Semicolon,
            Key.LeftShift,
            Key.LeftCtrl,
            Key.Q,
            Key.LeftCtrl
        };

        private const int DebugLightAction = 50;
        private const int DisplayFpsAction = 51;
        private const int DebugSparkAction = 54;
        private const int DebugInvisibilityAction = 55;
        private const int MuteMicAction = 58;
        private const int ModMuteMicAction = 59;
        private const int TakeScreenshotAction = 150;

        private sealed class NativeKeyboardSourceBinding
        {
            internal readonly int ActionType;
            internal readonly int Slot;

            internal NativeKeyboardSourceBinding(int actionType, int slot)
            {
                ActionType = actionType;
                Slot = slot;
            }
        }

        private sealed class NonVrControllerBindingOverride
        {
            internal readonly WeakReference Action;
            internal readonly int BindingIndex;
            internal readonly InputBinding OriginalBinding;

            internal NonVrControllerBindingOverride(
                InputAction action,
                int bindingIndex,
                InputBinding originalBinding)
            {
                Action = new WeakReference(action);
                BindingIndex = bindingIndex;
                OriginalBinding = originalBinding;
            }
        }

        private readonly Key[] _nativeKeys = new Key[(int)NativeBinding.Count];
        private readonly MelonPreferences_Entry<string>[] _nativeKeyEntries =
            new MelonPreferences_Entry<string>[(int)NativeBinding.Count];
        private readonly Text[] _nativeKeyTexts = new Text[(int)NativeBinding.Count];
        private readonly Text[] _nativeModifierTexts = new Text[(int)NativeBinding.Count];
        private readonly Button[] _nativeModifierClearButtons = new Button[(int)NativeBinding.Count];
        private readonly List<WeakReference> _nativeInputAssets = new List<WeakReference>();
        private readonly List<NonVrControllerBindingOverride> _nonVrControllerBindingOverrides =
            new List<NonVrControllerBindingOverride>();
        private readonly List<WeakReference> _flyCamHands = new List<WeakReference>();
        private readonly Dictionary<object, NativeKeyboardSourceBinding> _nativeKeyboardSources =
            new Dictionary<object, NativeKeyboardSourceBinding>();

        private RectTransform _betterFlyCamPage;
        private RectTransform _nativeControlsPage;
        private Button _betterFlyCamTabButton;
        private Button _nativeControlsTabButton;
        private Text _nativeStatusText;
        private NativeBinding _nativeCaptureAction;
        private bool _nativeCaptureModifier;
        private bool _nativeTabActive;
        private bool _isRebindingNativeSources;
        private bool _nativeInputBindingErrorLogged;
        private bool _forceNativeDeathCloud;
        private bool _missingLocalFlyCamHandsLogged;

        private PropertyInfo _flyCamInputAssetProperty;
        private PropertyInfo _controllerActionTypeProperty;
        private PropertyInfo _flyCamHandsControllerProperty;
        private PropertyInfo _controllerInteractorProperty;
        private PropertyInfo _flyCamHandsIsLocalProperty;
        private PropertyInfo _flyCamHandsInputProperty;
        private PropertyInfo _playerInputRawInputProperty;
        private PropertyInfo _controllerInputGrabProperty;
        private PropertyInfo _inputSourceStateProperty;
        private Type _flyCamHandsType;
        private Type _keyboardInputSourceType;
        private FieldInfo _inputPairPrimaryInputField;
        private FieldInfo _inputPairSecondaryInputField;
        private FieldInfo _grabAssistControllerInteractorField;
        private MethodInfo _keyboardSourceAddListeners;
        private MethodInfo _keyboardSourceRemoveListeners;
        private MethodInfo _flyCamHandsSparkPressed;

        private void LoadNativePreferences()
        {
            for (int i = 1; i < (int)NativeBinding.Count; i++)
            {
                NativeBinding binding = (NativeBinding)i;
                int index = i;
                string entryName = NativePreferenceNames[index];
                Key defaultKey = NativeDefaultKeys[index];
                if (binding == NativeBinding.AreaMuteModifier)
                    defaultKey = GetNativeKey(NativeBinding.FastMove);
                else if (binding == NativeBinding.DeathCloudModifier)
                    defaultKey = GetNativeKey(NativeBinding.SlowMove);

                _nativeKeyEntries[index] = _preferences.CreateEntry<string>(
                    entryName,
                    defaultKey.ToString(),
                    entryName,
                    "Native flycam key for " + NativeBindingLabels[index] + ".",
                    false,
                    false,
                    null,
                    null);
                _nativeKeys[index] = ReadKeyPreference(
                    _nativeKeyEntries[index].Value,
                    defaultKey,
                    NativeBindingLabels[index],
                    binding == NativeBinding.AreaMuteModifier ||
                        binding == NativeBinding.DeathCloudModifier);
            }
        }

        private void SaveNativePreferences()
        {
            for (int i = 1; i < (int)NativeBinding.Count; i++)
            {
                if (_nativeKeyEntries[i] != null)
                    _nativeKeyEntries[i].Value = _nativeKeys[i].ToString();
            }
        }

        private void ConfigureNativeInputRebinding()
        {
            Type flyCamInputType = AccessTools.TypeByName("FlyCamInput");
            Type controllerActionType = AccessTools.TypeByName("ControllerAction");
            Type keyboardInputSourceType = AccessTools.TypeByName("KeyboardInputSource");
            Type inputSourcePairType = AccessTools.TypeByName("InputSourcePair");
            Type flyCamHandsType = AccessTools.TypeByName("FlyCamHands");
            Type controllerExtensionType = AccessTools.TypeByName("ControllerExtension");
            Type controllerType = AccessTools.TypeByName("Controller");
            Type playerInputType = AccessTools.TypeByName("PlayerInput");
            Type controllerInputType = AccessTools.TypeByName("ControllerInput");
            Type inputSourceType = AccessTools.TypeByName("InputSource");
            Type grabAssistControllerType = AccessTools.TypeByName("GrabAssistController");
            ConstructorInfo flyCamInputConstructor = flyCamInputType == null
                ? null
                : flyCamInputType.GetConstructor(
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null,
                    Type.EmptyTypes,
                    null);
            MethodInfo populateInputSourcePair = controllerActionType == null
                ? null
                : AccessTools.Method(controllerActionType, "PopulateInputSourcePair");
            PropertyInfo keyCodeProperty = keyboardInputSourceType == null
                ? null
                : AccessTools.Property(keyboardInputSourceType, "KeyCode");
            MethodInfo keyCodeGetter = keyCodeProperty == null
                ? null
                : keyCodeProperty.GetGetMethod(true);
            _keyboardSourceAddListeners = keyboardInputSourceType == null
                ? null
                : AccessTools.Method(keyboardInputSourceType, "AddListeners");
            _keyboardSourceRemoveListeners = keyboardInputSourceType == null
                ? null
                : AccessTools.Method(keyboardInputSourceType, "RemoveListeners");
            _flyCamInputAssetProperty = flyCamInputType == null
                ? null
                : AccessTools.Property(flyCamInputType, "asset");
            _controllerActionTypeProperty = controllerActionType == null
                ? null
                : AccessTools.Property(controllerActionType, "Type");
            _flyCamHandsControllerProperty = controllerExtensionType == null
                ? null
                : AccessTools.Property(controllerExtensionType, "Controller");
            _controllerInteractorProperty = controllerType == null
                ? null
                : AccessTools.Property(controllerType, "Interactor");
            _flyCamHandsIsLocalProperty = controllerExtensionType == null
                ? null
                : AccessTools.Property(controllerExtensionType, "IsLocal");
            _flyCamHandsInputProperty = controllerExtensionType == null
                ? null
                : AccessTools.Property(controllerExtensionType, "Input");
            _playerInputRawInputProperty = playerInputType == null
                ? null
                : AccessTools.Property(playerInputType, "RawInput");
            _controllerInputGrabProperty = controllerInputType == null
                ? null
                : AccessTools.Property(controllerInputType, "Grab");
            _inputSourceStateProperty = inputSourceType == null
                ? null
                : AccessTools.Property(inputSourceType, "State");
            _flyCamHandsType = flyCamHandsType;
            _flyCamHandsSparkPressed = flyCamHandsType == null
                ? null
                : AccessTools.Method(flyCamHandsType, "SparkPressed");
            _inputPairPrimaryInputField = inputSourcePairType == null
                ? null
                : AccessTools.Field(inputSourcePairType, "primaryInput");
            _inputPairSecondaryInputField = inputSourcePairType == null
                ? null
                : AccessTools.Field(inputSourcePairType, "secondaryInput");
            _grabAssistControllerInteractorField = grabAssistControllerType == null
                ? null
                : AccessTools.Field(grabAssistControllerType, "interactor");
            _keyboardInputSourceType = keyboardInputSourceType;

            MethodInfo flyCamInputPostfix = GetPatchMethod("FlyCamInputConstructorPostfix");
            MethodInfo populatePostfix = GetPatchMethod("ControllerActionPopulatePostfix");
            MethodInfo keyCodePostfix = GetPatchMethod("NativeKeyboardKeyCodePostfix");
            MethodInfo addListenersPrefix = GetPatchMethod("NativeKeyboardAddListenersPrefix");
            MethodInfo flyCamGetKeyPrefix = GetPatchMethod("NativeFlyCamGetKeyPrefix");
            MethodInfo flyCamHandsAwakePostfix = GetPatchMethod("FlyCamHandsAwakePostfix");
            MethodInfo flyCamSparkPressedPrefix = GetPatchMethod("FlyCamSparkPressedPrefix");
            MethodInfo flyCamExplosionPrefix = GetPatchMethod("FlyCamExplosionPrefix");
            PropertyInfo grabAssistDirectionProperty = grabAssistControllerType == null
                ? null
                : AccessTools.Property(grabAssistControllerType, "GrabAssistDirection");
            MethodInfo grabAssistDirectionGetter = grabAssistDirectionProperty == null
                ? null
                : grabAssistDirectionProperty.GetGetMethod(true);
            MethodInfo grabAssistDirectionPostfix =
                GetPatchMethod("NativeGrabAssistDirectionPostfix");
            Type gameModeManagerType = AccessTools.TypeByName("GameModeManager");
            MethodInfo gameQuitKeyCombination = gameModeManagerType == null
                ? null
                : AccessTools.Method(
                    gameModeManagerType,
                    "IsGameQuitKeyCombinationPressed",
                    Type.EmptyTypes);
            MethodInfo gameQuitKeyPrefix = GetPatchMethod("NativeQuitKeyCombinationPrefix");
            MethodInfo flyCamHandsAwake = flyCamHandsType == null
                ? null
                : AccessTools.Method(flyCamHandsType, "Awake");
            MethodInfo flyCamExplosionCheck = flyCamHandsType == null
                ? null
                : AccessTools.Method(flyCamHandsType, "IsTriggeringExplosionInsteadOfSparks");

            if (flyCamInputConstructor == null ||
                populateInputSourcePair == null ||
                keyCodeGetter == null ||
                _keyboardSourceAddListeners == null ||
                _keyboardSourceRemoveListeners == null ||
                _flyCamInputAssetProperty == null ||
                _controllerActionTypeProperty == null ||
                _inputPairPrimaryInputField == null ||
                _inputPairSecondaryInputField == null ||
                _flyCamHandsIsLocalProperty == null ||
                _flyCamHandsInputProperty == null ||
                _playerInputRawInputProperty == null ||
                _controllerInputGrabProperty == null ||
                _inputSourceStateProperty == null ||
                _flyCamHandsSparkPressed == null ||
                flyCamHandsAwake == null ||
                flyCamExplosionCheck == null ||
                flyCamInputPostfix == null ||
                populatePostfix == null ||
                keyCodePostfix == null ||
                addListenersPrefix == null ||
                flyCamGetKeyPrefix == null ||
                flyCamHandsAwakePostfix == null ||
                flyCamSparkPressedPrefix == null ||
                flyCamExplosionPrefix == null ||
                gameQuitKeyCombination == null ||
                !gameQuitKeyCombination.IsStatic ||
                gameQuitKeyCombination.ReturnType != typeof(bool) ||
                gameQuitKeyPrefix == null)
            {
                throw new MissingMemberException(
                    "Could not resolve the game's native flycam input bindings.");
            }

            _harmony.Patch(
                flyCamInputConstructor,
                null,
                new HarmonyMethod(flyCamInputPostfix),
                null,
                null,
                null);
            _harmony.Patch(
                populateInputSourcePair,
                null,
                new HarmonyMethod(populatePostfix),
                null,
                null,
                null);
            _harmony.Patch(
                keyCodeGetter,
                null,
                new HarmonyMethod(keyCodePostfix),
                null,
                null,
                null);

            HarmonyMethod addPrefix = new HarmonyMethod(addListenersPrefix);
            addPrefix.priority = HarmonyLib.Priority.First;
            _harmony.Patch(
                _keyboardSourceAddListeners,
                addPrefix,
                null,
                null,
                null,
                null);

            Type flyCamControllerType = AccessTools.TypeByName("FlyCamLocomotionController");
            MethodInfo getKey = flyCamControllerType == null
                ? null
                : AccessTools.Method(flyCamControllerType, "GetKey", new Type[] { typeof(Key) });
            MethodInfo getKeyDown = flyCamControllerType == null
                ? null
                : AccessTools.Method(flyCamControllerType, "GetKeyDown", new Type[] { typeof(Key) });
            if (getKey == null || getKeyDown == null)
                throw new MissingMethodException("Could not resolve native flycam key polling.");

            HarmonyMethod keyPrefix = new HarmonyMethod(flyCamGetKeyPrefix);
            keyPrefix.priority = HarmonyLib.Priority.First;
            _harmony.Patch(getKey, keyPrefix, null, null, null, null);
            _harmony.Patch(getKeyDown, keyPrefix, null, null, null, null);

            HarmonyMethod sparkPrefix = new HarmonyMethod(flyCamSparkPressedPrefix);
            sparkPrefix.priority = HarmonyLib.Priority.First;
            _harmony.Patch(
                _flyCamHandsSparkPressed,
                sparkPrefix,
                null,
                null,
                null,
                null);
            HarmonyMethod explosionPrefix = new HarmonyMethod(flyCamExplosionPrefix);
            explosionPrefix.priority = HarmonyLib.Priority.First;
            _harmony.Patch(
                flyCamExplosionCheck,
                explosionPrefix,
                null,
                null,
                null,
                null);
            _harmony.Patch(
                flyCamHandsAwake,
                null,
                new HarmonyMethod(flyCamHandsAwakePostfix),
                null,
                null,
                null);

            HarmonyMethod gameQuitPrefix = new HarmonyMethod(gameQuitKeyPrefix);
            gameQuitPrefix.priority = HarmonyLib.Priority.First;
            _harmony.Patch(
                gameQuitKeyCombination,
                gameQuitPrefix,
                null,
                null,
                null,
                null);

            if (_flyCamHandsControllerProperty == null ||
                _controllerInteractorProperty == null ||
                _grabAssistControllerInteractorField == null ||
                grabAssistDirectionGetter == null ||
                grabAssistDirectionGetter.ReturnType != typeof(Vector3) ||
                grabAssistDirectionPostfix == null)
            {
                LoggerInstance.Warning(
                    "Could not resolve Grab Assist direction; the trail will keep the game's default direction.");
            }
            else
            {
                _harmony.Patch(
                    grabAssistDirectionGetter,
                    null,
                    new HarmonyMethod(grabAssistDirectionPostfix),
                    null,
                    null,
                    null);
            }
        }

        private static void FlyCamInputConstructorPostfix(object __instance)
        {
            if (_instance != null)
                _instance.TrackNativeInputAsset(__instance);
        }

        private static void ControllerActionPopulatePostfix(object __instance, object[] __args)
        {
            if (_instance == null || __instance == null || __args == null || __args.Length < 2)
                return;

            _instance.RegisterNativeKeyboardSources(__instance, __args[1]);
        }

        private static void NativeKeyboardKeyCodePostfix(object __instance, ref Key __result)
        {
            if (_instance == null || __instance == null)
                return;

            NativeKeyboardSourceBinding binding;
            if (!_instance._nativeKeyboardSources.TryGetValue(__instance, out binding))
                return;

            __result = _instance.GetNativeControllerKey(binding.ActionType, binding.Slot);
        }

        private static bool NativeKeyboardAddListenersPrefix(object __instance)
        {
            if (_instance == null)
                return true;

            NativeKeyboardSourceBinding binding;
            if (!_instance._nativeKeyboardSources.TryGetValue(__instance, out binding))
                return true;

            return (_instance._isRebindingNativeSources || !_instance._menuOpen) &&
                _instance.GetNativeControllerKey(binding.ActionType, binding.Slot) != Key.None;
        }

        private static bool NativeFlyCamGetKeyPrefix(ref Key __0, ref bool __result)
        {
            if (_instance == null)
                return true;

            if (_instance._menuOpen)
            {
                __result = false;
                return false;
            }

            switch (__0)
            {
                case Key.Semicolon:
                    __0 = _instance.GetNativeKey(NativeBinding.AggroMode);
                    break;
                case Key.N:
                    __0 = _instance.GetNativeKey(NativeBinding.NameToggle);
                    break;
                case Key.M:
                    __0 = _instance.GetNativeKey(NativeBinding.Mute);
                    break;
                case Key.LeftShift:
                case Key.RightShift:
                    __0 = _instance.GetNativeKey(NativeBinding.FastMove);
                    break;
                case Key.LeftCtrl:
                case Key.RightCtrl:
                    __0 = _instance.GetNativeKey(NativeBinding.SlowMove);
                    break;
            }

            return true;
        }

        private static bool NativeQuitKeyCombinationPrefix(ref bool __result)
        {
            if (_instance == null)
                return true;

            Keyboard keyboard = Keyboard.current;
            Key key = _instance.GetNativeKey(NativeBinding.QuitGame);
            Key modifier = _instance.GetNativeModifier(NativeBinding.QuitGame);
            __result = keyboard != null &&
                key != Key.None &&
                IsPressed(keyboard, key) &&
                (modifier == Key.None || IsPressed(keyboard, modifier));
            return false;
        }

        private static void NativeGrabAssistDirectionPostfix(
            object __instance,
            ref Vector3 __result)
        {
            if (_instance == null || __instance == null)
                return;

            object interactor =
                _instance._grabAssistControllerInteractorField.GetValue(__instance);
            Vector3 direction;
            if (_instance.TryGetLocalFlyCamGrabAssistDirection(
                interactor,
                out direction))
            {
                __result = direction;
            }
        }

        private bool TryGetLocalFlyCamGrabAssistDirection(
            object interactor,
            out Vector3 direction)
        {
            direction = Vector3.zero;
            if (interactor == null)
                return false;

            bool isLocalFlyCamInteractor = false;
            for (int i = _flyCamHands.Count - 1; i >= 0; i--)
            {
                object hands = _flyCamHands[i].Target;
                UnityEngine.Object unityHands = hands as UnityEngine.Object;
                if (unityHands == null)
                {
                    _flyCamHands.RemoveAt(i);
                    continue;
                }

                if (!(bool)_flyCamHandsIsLocalProperty.GetValue(hands, null))
                    continue;

                object controller =
                    _flyCamHandsControllerProperty.GetValue(hands, null);
                if (controller == null)
                    continue;

                object handInteractor =
                    _controllerInteractorProperty.GetValue(controller, null);
                if (object.ReferenceEquals(handInteractor, interactor))
                {
                    isLocalFlyCamInteractor = true;
                    break;
                }
            }

            if (!isLocalFlyCamInteractor)
                return false;

            EnsureLocalFlyCamPlayer();
            Camera camera = _flyCamCamera;
            if (camera == null)
                return false;

            direction = camera.transform.forward.normalized;
            return direction.sqrMagnitude > 0.0001f;
        }

        private static void FlyCamHandsAwakePostfix(object __instance)
        {
            if (_instance != null)
                _instance.TrackFlyCamHands(__instance);
        }

        private static bool FlyCamSparkPressedPrefix(object __instance)
        {
            if (_instance == null || _instance._forceNativeDeathCloud)
                return true;

            return !_instance.IsNativeDeathCloudChordPressed(Keyboard.current);
        }

        private static bool FlyCamExplosionPrefix(object __instance, ref bool __result)
        {
            if (_instance == null)
                return true;

            if (_instance._forceNativeDeathCloud)
            {
                __result = true;
                return false;
            }

            object playerInput = _instance._flyCamHandsInputProperty.GetValue(__instance, null);
            if (playerInput == null)
            {
                __result = false;
                return false;
            }

            object controllerInput =
                _instance._playerInputRawInputProperty.GetValue(playerInput, null);
            if (controllerInput == null)
            {
                __result = false;
                return false;
            }

            object grab = _instance._controllerInputGrabProperty.GetValue(controllerInput, null);
            __result = grab != null &&
                (bool)_instance._inputSourceStateProperty.GetValue(grab, null);
            return false;
        }

        private void TrackNativeInputAsset(object flyCamInput)
        {
            object value = _flyCamInputAssetProperty.GetValue(flyCamInput, null);
            InputActionAsset asset = value as InputActionAsset;
            if (asset == null)
            {
                LoggerInstance.Error("FlyCamInput did not provide its input action asset.");
                return;
            }

            for (int i = _nativeInputAssets.Count - 1; i >= 0; i--)
            {
                object target = _nativeInputAssets[i].Target;
                if (target == null)
                {
                    _nativeInputAssets.RemoveAt(i);
                    continue;
                }

                if (object.ReferenceEquals(target, asset))
                {
                    ApplyNativeInputActionBindings(asset);
                    if (_menuOpen)
                        asset.Disable();
                    return;
                }
            }

            _nativeInputAssets.Add(new WeakReference(asset));
            ApplyNativeInputActionBindings(asset);
            if (_menuOpen)
                asset.Disable();
        }

        private void ApplyNativeInputActionBindings()
        {
            for (int i = _nativeInputAssets.Count - 1; i >= 0; i--)
            {
                InputActionAsset asset = _nativeInputAssets[i].Target as InputActionAsset;
                if (asset == null)
                {
                    _nativeInputAssets.RemoveAt(i);
                    continue;
                }

                ApplyNativeInputActionBindings(asset);
            }
        }

        private void ApplyNativeInputActionBindings(InputActionAsset asset)
        {
            bool success = true;
            success &= ApplyCompositeBinding(asset, "Motion", "up", NativeBinding.MoveForward);
            success &= ApplyCompositeBinding(asset, "Motion", "down", NativeBinding.MoveBackward);
            success &= ApplyCompositeBinding(asset, "Motion", "left", NativeBinding.MoveLeft);
            success &= ApplyCompositeBinding(asset, "Motion", "right", NativeBinding.MoveRight);
            success &= ApplyCompositeBinding(asset, "Elevation", "positive", NativeBinding.Ascend);
            success &= ApplyCompositeBinding(asset, "Elevation", "negative", NativeBinding.Descend);
            success &= ApplyCompositeBinding(asset, "SpeedDirection", "positive", NativeBinding.FastMove);
            success &= ApplyCompositeBinding(asset, "SpeedDirection", "negative", NativeBinding.SlowMove);
            success &= ApplySimpleBinding(asset, "ShowNames", NativeBinding.NameToggle);
            success &= ApplySimpleBinding(asset, "MuteSelfAction", NativeBinding.Mute);
            success &= ApplyCompositeBinding(asset, "ModsMuteAction", "button", NativeBinding.AreaMute);
            success &= ApplyCompositeBinding(
                asset,
                "ModsMuteAction",
                "modifier",
                NativeBinding.AreaMuteModifier);
            success &= ApplySimpleBinding(asset, "ChangeSenses", NativeBinding.LightMode);

            if (!success && !_nativeInputBindingErrorLogged)
            {
                LoggerInstance.Error(
                    "One or more native flycam input actions were not found; available native bindings were still applied.");
                _nativeInputBindingErrorLogged = true;
            }

            SetNonVrControllerBindingsSuppressed(
                asset,
                !_fpvModeEnabled &&
                    !_groundDroneModeEnabled);
        }

        private void SetNonVrControllerBindingsSuppressed(bool suppressed)
        {
            for (int i = _nativeInputAssets.Count - 1; i >= 0; i--)
            {
                InputActionAsset asset = _nativeInputAssets[i].Target as InputActionAsset;
                if (asset == null)
                {
                    _nativeInputAssets.RemoveAt(i);
                    continue;
                }

                SetNonVrControllerBindingsSuppressed(asset, suppressed);
            }
        }

        private void SetNonVrControllerBindingsSuppressed(
            InputActionAsset asset,
            bool suppressed)
        {
            InputActionMap map = asset.FindActionMap("Playing", false);
            if (map == null)
                return;

            for (int actionIndex = 0; actionIndex < map.actions.Count; actionIndex++)
            {
                InputAction action = map.actions[actionIndex];
                var bindings = action.bindings;
                for (int bindingIndex = 0; bindingIndex < bindings.Count; bindingIndex++)
                {
                    NonVrControllerBindingOverride state =
                        FindNonVrControllerBindingOverride(action, bindingIndex);
                    if (suppressed)
                    {
                        if (state != null ||
                            !IsNonVrControllerBinding(bindings[bindingIndex]))
                        {
                            continue;
                        }

                        state = new NonVrControllerBindingOverride(
                            action,
                            bindingIndex,
                            bindings[bindingIndex]);
                        _nonVrControllerBindingOverrides.Add(state);
                        InputActionRebindingExtensions.ApplyBindingOverride(
                            action,
                            bindingIndex,
                            string.Empty);
                        continue;
                    }

                    if (state == null)
                        continue;

                    if (state.OriginalBinding.hasOverrides)
                    {
                        InputActionRebindingExtensions.ApplyBindingOverride(
                            action,
                            bindingIndex,
                            state.OriginalBinding);
                    }
                    else
                    {
                        InputActionRebindingExtensions.RemoveBindingOverride(
                            action,
                            bindingIndex);
                    }
                    _nonVrControllerBindingOverrides.Remove(state);
                }
            }
        }

        private NonVrControllerBindingOverride FindNonVrControllerBindingOverride(
            InputAction action,
            int bindingIndex)
        {
            for (int i = _nonVrControllerBindingOverrides.Count - 1; i >= 0; i--)
            {
                NonVrControllerBindingOverride state =
                    _nonVrControllerBindingOverrides[i];
                InputAction target = state.Action.Target as InputAction;
                if (target == null)
                {
                    _nonVrControllerBindingOverrides.RemoveAt(i);
                    continue;
                }

                if (object.ReferenceEquals(target, action) &&
                    state.BindingIndex == bindingIndex)
                {
                    return state;
                }
            }

            return null;
        }

        private static bool IsNonVrControllerBinding(InputBinding binding)
        {
            string path = binding.effectivePath;
            if (string.IsNullOrEmpty(path))
                return false;

            return path.StartsWith("<Gamepad", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("<Joystick", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("<XInput", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("<DualShock", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("<DualSense", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("<SwitchPro", StringComparison.OrdinalIgnoreCase);
        }

        private bool ApplyCompositeBinding(
            InputActionAsset asset,
            string actionName,
            string partName,
            NativeBinding binding)
        {
            InputAction action = asset.FindAction("Playing/" + actionName, false);
            if (action == null)
                return false;

            var bindings = action.bindings;
            for (int i = 0; i < bindings.Count; i++)
            {
                InputBinding inputBinding = bindings[i];
                if (!inputBinding.isPartOfComposite ||
                    !string.Equals(inputBinding.name, partName, StringComparison.OrdinalIgnoreCase) ||
                    string.IsNullOrEmpty(inputBinding.path) ||
                    !inputBinding.path.StartsWith("<Keyboard>/", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                InputActionRebindingExtensions.ApplyBindingOverride(
                    action,
                    i,
                    GetKeyboardControlPath(GetNativeKey(binding)));
                return true;
            }

            return false;
        }

        private bool ApplySimpleBinding(
            InputActionAsset asset,
            string actionName,
            NativeBinding binding)
        {
            InputAction action = asset.FindAction("Playing/" + actionName, false);
            if (action == null)
                return false;

            var bindings = action.bindings;
            for (int i = 0; i < bindings.Count; i++)
            {
                InputBinding inputBinding = bindings[i];
                if (inputBinding.isComposite ||
                    inputBinding.isPartOfComposite ||
                    string.IsNullOrEmpty(inputBinding.path) ||
                    !inputBinding.path.StartsWith("<Keyboard>/", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                InputActionRebindingExtensions.ApplyBindingOverride(
                    action,
                    i,
                    GetKeyboardControlPath(GetNativeKey(binding)));
                return true;
            }

            return false;
        }

        private static string GetKeyboardControlPath(Key key)
        {
            if (key == Key.None)
                return string.Empty;

            string name = key.ToString();
            return "<Keyboard>/" + char.ToLowerInvariant(name[0]) + name.Substring(1);
        }

        private void RegisterNativeKeyboardSources(object controllerAction, object pair)
        {
            object actionType = _controllerActionTypeProperty.GetValue(controllerAction, null);
            int actionTypeValue = Convert.ToInt32(actionType, CultureInfo.InvariantCulture);

            RegisterNativeKeyboardSource(
                _inputPairPrimaryInputField.GetValue(pair),
                actionTypeValue,
                0);
            RegisterNativeKeyboardSource(
                _inputPairSecondaryInputField.GetValue(pair),
                actionTypeValue,
                1);
        }

        private void RegisterNativeKeyboardSource(object source, int actionType, int slot)
        {
            if (source == null ||
                _keyboardInputSourceType == null ||
                !_keyboardInputSourceType.IsInstanceOfType(source) ||
                !IsNativeControllerBinding(actionType, slot))
                return;

            _nativeKeyboardSources[source] = new NativeKeyboardSourceBinding(actionType, slot);
        }

        private static bool IsNativeControllerBinding(int actionType, int slot)
        {
            if (slot == 0)
            {
                return actionType == DebugLightAction ||
                    actionType == DisplayFpsAction ||
                    actionType == DebugSparkAction ||
                    actionType == DebugInvisibilityAction ||
                    actionType == MuteMicAction ||
                    actionType == ModMuteMicAction ||
                    actionType == TakeScreenshotAction;
            }

            return actionType == ModMuteMicAction && slot == 1;
        }

        private Key GetNativeControllerKey(int actionType, int slot)
        {
            switch (actionType)
            {
                case DebugLightAction:
                    return GetNativeKey(NativeBinding.LightMode);
                case DisplayFpsAction:
                    return GetNativeKey(NativeBinding.MetaInformation);
                case DebugSparkAction:
                    return GetNativeKey(NativeBinding.Spark);
                case DebugInvisibilityAction:
                    return GetNativeKey(NativeBinding.Invisibility);
                case MuteMicAction:
                    return GetNativeKey(NativeBinding.Mute);
                case ModMuteMicAction:
                    if (slot == 0)
                    {
                        Key modifier = GetNativeModifier(NativeBinding.AreaMute);
                        return modifier == Key.None
                            ? GetNativeKey(NativeBinding.AreaMute)
                            : modifier;
                    }
                    return GetNativeKey(NativeBinding.AreaMute);
                case TakeScreenshotAction:
                    return GetNativeKey(NativeBinding.Screenshot);
                default:
                    return Key.None;
            }
        }

        private int GetControllerActionType(NativeBinding binding)
        {
            switch (binding)
            {
                case NativeBinding.MetaInformation:
                    return DisplayFpsAction;
                case NativeBinding.Invisibility:
                    return DebugInvisibilityAction;
                case NativeBinding.Mute:
                    return MuteMicAction;
                case NativeBinding.AreaMute:
                    return ModMuteMicAction;
                case NativeBinding.AreaMuteModifier:
                    return ModMuteMicAction;
                case NativeBinding.LightMode:
                    return DebugLightAction;
                case NativeBinding.Screenshot:
                    return TakeScreenshotAction;
                case NativeBinding.Spark:
                    return DebugSparkAction;
                default:
                    return -1;
            }
        }

        private List<object> GetNativeKeyboardSources(NativeBinding binding)
        {
            List<object> sources = new List<object>();
            int actionType = GetControllerActionType(binding);
            if (actionType < 0)
                return sources;

            foreach (KeyValuePair<object, NativeKeyboardSourceBinding> pair in _nativeKeyboardSources)
            {
                bool matchesSlot = binding == NativeBinding.AreaMute
                    ? pair.Value.Slot == 0 || pair.Value.Slot == 1
                    : binding == NativeBinding.AreaMuteModifier
                        ? pair.Value.Slot == 0
                        : pair.Value.Slot == 0;
                if (pair.Value.ActionType == actionType && matchesSlot)
                    sources.Add(pair.Key);
            }

            return sources;
        }

        private List<object> GetAllNativeKeyboardSources()
        {
            List<object> sources = new List<object>();
            foreach (object source in _nativeKeyboardSources.Keys)
                sources.Add(source);
            return sources;
        }

        private void RebindNativeKeyboardSources(List<object> sources, bool addListeners)
        {
            if (addListeners && _menuOpen)
                return;

            _isRebindingNativeSources = true;
            try
            {
                MethodInfo method = addListeners
                    ? _keyboardSourceAddListeners
                    : _keyboardSourceRemoveListeners;
                foreach (object source in sources)
                    method.Invoke(source, null);
            }
            finally
            {
                _isRebindingNativeSources = false;
            }
        }

        private void SetNativeBinding(NativeBinding binding, Key key)
        {
            List<object> sources = GetNativeKeyboardSources(binding);
            RebindNativeKeyboardSources(sources, false);

            int index = (int)binding;
            _nativeKeys[index] = key;
            _nativeKeyEntries[index].Value = key.ToString();

            RebindNativeKeyboardSources(sources, true);
            ApplyNativeInputActionBindings();
            RefreshNativeControlsUi();
            SetStatus(key == Key.None
                ? NativeBindingLabels[index] + " cleared."
                : NativeBindingLabels[index] + " bound to " + FormatKey(key) + ".");
            MarkSettingsDirty();
        }

        private void ResetNativeBindings()
        {
            List<object> sources = GetAllNativeKeyboardSources();
            RebindNativeKeyboardSources(sources, false);

            for (int i = 1; i < (int)NativeBinding.Count; i++)
            {
                NativeBinding binding = (NativeBinding)i;
                Key defaultKey = NativeDefaultKeys[i];
                if (binding == NativeBinding.AreaMuteModifier)
                    defaultKey = _nativeKeys[(int)NativeBinding.FastMove];
                else if (binding == NativeBinding.DeathCloudModifier)
                    defaultKey = _nativeKeys[(int)NativeBinding.SlowMove];

                _nativeKeys[i] = defaultKey;
                _nativeKeyEntries[i].Value = defaultKey.ToString();
            }

            RebindNativeKeyboardSources(sources, true);
            ApplyNativeInputActionBindings();
            CancelNativeBindingCapture();
            RefreshNativeControlsUi();
            SetStatus("Native flycam keys restored to defaults.");
            MarkSettingsDirty();
            SavePreferences();
        }

        private void BeginNativeBinding(NativeBinding binding)
        {
            _nativeCaptureAction = binding;
            _nativeCaptureModifier = false;
            SetStatus("Press a key for " + NativeBindingLabels[(int)binding] + ". Escape cancels.");
            RefreshNativeControlsUi();
        }

        private void BeginNativeModifierBinding(NativeBinding binding)
        {
            _nativeCaptureAction = GetNativeModifierBinding(binding);
            _nativeCaptureModifier = true;
            SetStatus("Press a key for " + NativeBindingLabels[(int)_nativeCaptureAction] + ". Escape cancels.");
            RefreshNativeControlsUi();
        }

        private void ClearNativeModifier(NativeBinding binding)
        {
            NativeBinding modifierBinding = GetNativeModifierBinding(binding);
            if (_nativeCaptureAction == modifierBinding)
                CancelNativeBindingCapture();

            SetNativeBinding(modifierBinding, Key.None);
        }

        private void CaptureNativeBinding(Keyboard keyboard)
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
                    CancelNativeBindingCapture();
                    SetStatus("Native key rebind cancelled.");
                    return;
                }

                NativeBinding action = _nativeCaptureAction;
                _nativeCaptureAction = NativeBinding.None;
                _nativeCaptureModifier = false;
                SetNativeBinding(action, key);
                return;
            }
        }

        private void CancelNativeBindingCapture()
        {
            _nativeCaptureAction = NativeBinding.None;
            _nativeCaptureModifier = false;
            RefreshNativeControlsUi();
        }

        private void BuildNativeControlsUi(Transform parent)
        {
            RectTransform viewport = CreateRect(parent, "Native Controls Viewport", 0f, 0f, 636f, 588f);
            Image viewportImage = viewport.gameObject.AddComponent<Image>();
            viewportImage.color = new Color(0.08f, 0.095f, 0.12f, 0.7f);
            Mask mask = viewport.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            RectTransform content = CreateRect(
                viewport,
                "Native Controls Content",
                0f,
                0f,
                636f,
                12f + (NativeBindingOrder.Length * 36f));
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, 12f + (NativeBindingOrder.Length * 36f));

            ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 28f;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.verticalNormalizedPosition = 1f;

            for (int i = 0; i < NativeBindingOrder.Length; i++)
            {
                NativeBinding binding = NativeBindingOrder[i];
                int index = (int)binding;
                float top = 6f + (i * 36f);
                CreateText(
                    content,
                    "Native Label " + NativeBindingLabels[index],
                    NativeBindingLabels[index],
                    8f,
                    top,
                    178f,
                    32f,
                    15,
                    TextAnchor.MiddleLeft);

                Button keyButton = CreateButton(
                    content,
                    "Native Key " + NativeBindingLabels[index],
                    FormatKey(_nativeKeys[index]),
                    190f,
                    top,
                    158f,
                    32f,
                    delegate { BeginNativeBinding(binding); });
                _nativeKeyTexts[index] = keyButton.GetComponentInChildren<Text>();

                if (HasNativeModifier(binding))
                {
                    NativeBinding modifierBinding = GetNativeModifierBinding(binding);
                    Button modifierButton = CreateButton(
                        content,
                        "Native Modifier " + NativeBindingLabels[index],
                        FormatKey(GetNativeModifier(binding)),
                        354f,
                        top,
                        145f,
                        32f,
                        delegate { BeginNativeModifierBinding(binding); });
                    _nativeModifierTexts[index] = modifierButton.GetComponentInChildren<Text>();
                    _nativeModifierClearButtons[index] = CreateButton(
                        content,
                        "Clear Native Modifier " + NativeBindingLabels[index],
                        "Clear",
                        510f,
                        top,
                        90f,
                        32f,
                        delegate { ClearNativeModifier(binding); });
                }
            }

            _nativeStatusText = CreateText(
                parent,
                "Native Status",
                string.Empty,
                12f,
                598f,
                612f,
                28f,
                14,
                TextAnchor.MiddleCenter);
            CreateButton(
                parent,
                "Reset Native Controls",
                "Reset native binds",
                138f,
                646f,
                170f,
                40f,
                ResetNativeBindings);
            CreateButton(
                parent,
                "Close Native Controls",
                "Close",
                328f,
                646f,
                170f,
                40f,
                delegate { SetMenuOpen(false); });
        }

        private void SetNativeControlsTab(bool showNative)
        {
            SetControlsTab(showNative ? 1 : 0);
        }

        private static void StyleTab(Button button, bool selected)
        {
            if (button == null)
                return;

            ColorBlock colors = button.colors;
            colors.normalColor = selected
                ? new Color(0.25f, 0.39f, 0.56f, 1f)
                : new Color(0.17f, 0.22f, 0.31f, 1f);
            colors.highlightedColor = selected
                ? new Color(0.31f, 0.47f, 0.66f, 1f)
                : new Color(0.24f, 0.34f, 0.47f, 1f);
            button.colors = colors;
        }

        private void RefreshNativeControlsUi()
        {
            for (int i = 0; i < NativeBindingOrder.Length; i++)
            {
                int index = (int)NativeBindingOrder[i];
                NativeBinding binding = NativeBindingOrder[i];
                if (_nativeKeyTexts[index] != null)
                {
                    _nativeKeyTexts[index].text =
                        !_nativeCaptureModifier && _nativeCaptureAction == binding
                        ? "Press a key..."
                        : FormatKey(_nativeKeys[index]);
                }

                if (_nativeModifierTexts[index] != null)
                {
                    NativeBinding modifierBinding = GetNativeModifierBinding(binding);
                    _nativeModifierTexts[index].text =
                        _nativeCaptureModifier && _nativeCaptureAction == modifierBinding
                            ? "Press a key..."
                            : FormatKey(GetNativeModifier(binding));
                    _nativeModifierClearButtons[index].interactable =
                        !_nativeCaptureModifier && GetNativeModifier(binding) != Key.None;
                }
            }
        }

        private Key GetNativeKey(NativeBinding binding)
        {
            return _nativeKeys[(int)binding];
        }

        private Key GetNativeModifier(NativeBinding binding)
        {
            if (binding == NativeBinding.AreaMute)
                return GetNativeKey(NativeBinding.AreaMuteModifier);
            if (binding == NativeBinding.DeathCloud)
                return GetNativeKey(NativeBinding.DeathCloudModifier);
            if (binding == NativeBinding.QuitGame)
                return GetNativeKey(NativeBinding.QuitGameModifier);
            return Key.None;
        }

        private NativeBinding GetNativeModifierBinding(NativeBinding binding)
        {
            if (binding == NativeBinding.AreaMute)
                return NativeBinding.AreaMuteModifier;
            if (binding == NativeBinding.DeathCloud)
                return NativeBinding.DeathCloudModifier;
            if (binding == NativeBinding.QuitGame)
                return NativeBinding.QuitGameModifier;

            throw new ArgumentOutOfRangeException("binding", "This native flycam action has no modifier.");
        }

        private static bool HasNativeModifier(NativeBinding binding)
        {
            return binding == NativeBinding.AreaMute ||
                binding == NativeBinding.DeathCloud ||
                binding == NativeBinding.QuitGame;
        }

        private void TrackFlyCamHands(object hands)
        {
            if (hands == null ||
                _flyCamHandsType == null ||
                !_flyCamHandsType.IsInstanceOfType(hands))
            {
                return;
            }

            for (int i = _flyCamHands.Count - 1; i >= 0; i--)
            {
                object target = _flyCamHands[i].Target;
                if (target == null)
                {
                    _flyCamHands.RemoveAt(i);
                    continue;
                }

                if (object.ReferenceEquals(target, hands))
                    return;
            }

            _flyCamHands.Add(new WeakReference(hands));
        }

        private void HandleNativeDeathCloud(Keyboard keyboard)
        {
            Key key = GetNativeKey(NativeBinding.DeathCloud);
            if (key == Key.None ||
                !WasPressed(keyboard, key) ||
                !IsNativeDeathCloudChordPressed(keyboard))
            {
                return;
            }

            UnityEngine.Object[] discoveredHands =
                Resources.FindObjectsOfTypeAll(_flyCamHandsType);
            for (int i = 0; i < discoveredHands.Length; i++)
                TrackFlyCamHands(discoveredHands[i]);

            for (int i = _flyCamHands.Count - 1; i >= 0; i--)
            {
                object hands = _flyCamHands[i].Target;
                UnityEngine.Object unityHands = hands as UnityEngine.Object;
                if (unityHands == null)
                {
                    _flyCamHands.RemoveAt(i);
                    continue;
                }

                if (!(bool)_flyCamHandsIsLocalProperty.GetValue(hands, null))
                    continue;

                object input = _flyCamHandsInputProperty.GetValue(hands, null);
                if (input == null)
                    continue;

                _forceNativeDeathCloud = true;
                try
                {
                    _flyCamHandsSparkPressed.Invoke(hands, new object[] { input });
                }
                finally
                {
                    _forceNativeDeathCloud = false;
                }

                _missingLocalFlyCamHandsLogged = false;
                SetStatus("Mod death cloud triggered.");
                return;
            }

            if (!_missingLocalFlyCamHandsLogged)
            {
                LoggerInstance.Warning(
                    "The Mod death cloud key was pressed, but no local FlyCamHands instance is available.");
                _missingLocalFlyCamHandsLogged = true;
            }
        }

        private bool IsNativeDeathCloudChordPressed(Keyboard keyboard)
        {
            Key key = GetNativeKey(NativeBinding.DeathCloud);
            Key modifier = GetNativeModifier(NativeBinding.DeathCloud);
            return key != Key.None &&
                IsPressed(keyboard, key) &&
                (modifier == Key.None || IsPressed(keyboard, modifier));
        }

        private void SetNativeInputEnabled(bool enabled)
        {
            for (int i = _nativeInputAssets.Count - 1; i >= 0; i--)
            {
                InputActionAsset asset = _nativeInputAssets[i].Target as InputActionAsset;
                if (asset == null)
                {
                    _nativeInputAssets.RemoveAt(i);
                    continue;
                }

                if (enabled)
                    asset.Enable();
                else
                    asset.Disable();
            }

            if (enabled)
                RebindNativeKeyboardSources(GetAllNativeKeyboardSources(), true);
            else
                RebindNativeKeyboardSources(GetAllNativeKeyboardSources(), false);
        }

        private void ClearNativeInputState()
        {
            SetNonVrControllerBindingsSuppressed(false);
            _nonVrControllerBindingOverrides.Clear();
            _nativeKeyboardSources.Clear();
            _nativeInputAssets.Clear();
            _flyCamHands.Clear();
        }
    }
}
