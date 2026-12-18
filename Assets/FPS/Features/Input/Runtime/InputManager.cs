using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FPS
{
    /// <summary>
    /// Single owner for the project's Input System actions. Gameplay code should query
    /// this facade instead of reading devices directly so rebinding and menu blocking
    /// have one consistent implementation.
    /// </summary>
    [ExecuteAlways]
    public sealed class InputManager : MonoBehaviour
    {
        private const string BindingOverridesKey = "InputBindings";

        public static InputManager Instance { get; private set; }
        private static bool menuInputBlocked;

        private static bool matchInputBlocked, cinematicInputBlocked, campaignInputBlocked;
        public static event Action InputStateChanged;
        public static bool MatchInputBlocked { get => matchInputBlocked; set => SetBlock(ref matchInputBlocked, value); }
        public static bool CinematicInputBlocked { get => cinematicInputBlocked; set => SetBlock(ref cinematicInputBlocked, value); }
        public static bool CampaignInputBlocked { get => campaignInputBlocked; set => SetBlock(ref campaignInputBlocked, value); }
        private static void SetBlock(ref bool target, bool value)
        {
            if (target == value) return;
            target = value; InputStateChanged?.Invoke();
        }

        public static bool GameplayInputBlocked
        {
            get => menuInputBlocked || MatchInputBlocked || CinematicInputBlocked || CampaignInputBlocked;
            set => SetBlock(ref menuInputBlocked, value);
        }

        [SerializeField] private InputActionAsset inputActionsAsset;

        private InputActionAsset actionAsset;
        private InputActionMap gameplayMap;
        private readonly Dictionary<string, InputAction> actions = new(StringComparer.Ordinal);
        private InputActionRebindingExtensions.RebindingOperation activeRebind;
        private bool promptUsesGamepad;
        private bool grenadeOwnsCombatInput;
        private bool fireBlockedUntilRelease, aimBlockedUntilRelease;
        private int grenadeInputReleasedFrame = -1;

        public event Action PromptBindingsChanged;
        public bool PromptUsesGamepad => promptUsesGamepad;

        public InputActionAsset ActionsAsset => actionAsset;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                // Keep the runtime singleton strict, but allow isolated editor
                // tests to create a fresh facade without receiving a destroyed
                // component whose action map was never initialized.
                if (Application.isPlaying)
                {
                    Destroy(gameObject);
                    return;
                }
            }

            if (Instance == null)
            {
                Instance = this;
                if (Application.isPlaying)
                    DontDestroyOnLoad(gameObject);
            }
            InitializeActions();
            HudSignals.NotifySourcesChanged();
        }

        private void OnEnable()
        {
            if (gameplayMap == null || actionAsset == null)
                InitializeActions();
            EnableGameplayMapSafely();
            InputSystem.onActionChange -= OnPromptActionChange;
            InputSystem.onActionChange += OnPromptActionChange;
        }

        private void OnDisable()
        {
            InputSystem.onActionChange -= OnPromptActionChange;
            CancelInteractiveRebind();
            DisableGameplayMapSafely();
        }

        private void OnDestroy()
        {
            CancelInteractiveRebind();
            DisableGameplayMapSafely();
            if (actionAsset != null)
            {
                if (Application.isPlaying)
                    Destroy(actionAsset);
                else
                    DestroyImmediate(actionAsset);
            }

            if (Instance == this)
            {
                Instance = null;
                HudSignals.NotifySourcesChanged();
            }
        }

        private void InitializeActions()
        {
            if (inputActionsAsset == null)
            {
                Debug.LogError("[InputManager] Assign FPSInputActions.inputactions on InputManager.", this);
                return;
            }
            actionAsset = Instantiate(inputActionsAsset);
            gameplayMap = actionAsset.FindActionMap("Gameplay", throwIfNotFound: false);
            if (gameplayMap == null)
                return;

            actions.Clear();
            foreach (InputAction action in gameplayMap.actions)
                actions[action.name] = action;

            LoadBindingOverrides();
            EnableGameplayMapSafely();
        }

        private void EnableGameplayMapSafely()
        {
            // A map cloned from an input-actions asset must belong to the
            // current asset state before Enable() is called. During domain
            // reload/ExecuteAlways, Unity can briefly expose the old map and
            // produce "Map must be contained in state" / out-of-range errors.
            if (actionAsset == null || gameplayMap == null || gameplayMap.asset != actionAsset)
                return;
            try { actionAsset.Enable(); }
            catch (InvalidOperationException)
            {
                // The next enable/domain-reload pass will recreate the map.
                gameplayMap = null;
            }
        }

        private void DisableGameplayMapSafely()
        {
            if (actionAsset == null || gameplayMap == null || gameplayMap.asset != actionAsset)
                return;
            try { actionAsset.Disable(); }
            catch (InvalidOperationException) { }
        }

        private InputAction GetAction(string actionName)
        {
            if (string.IsNullOrEmpty(actionName))
                return null;

            if (actions.TryGetValue(actionName, out InputAction action))
                return action;

            action = gameplayMap?.FindAction(actionName, throwIfNotFound: false);
            if (action != null)
                actions[actionName] = action;
            return action;
        }

        private bool IsPressed(string actionName)
        {
            return GetAction(actionName)?.IsPressed() == true;
        }

        private bool WasPressedThisFrame(string actionName)
        {
            return GetAction(actionName)?.WasPressedThisFrame() == true;
        }

        private bool WasReleasedThisFrame(string actionName)
        {
            return GetAction(actionName)?.WasReleasedThisFrame() == true;
        }

        public Vector2 GetMove()
        {
            return GameplayInputBlocked
                ? Vector2.zero
                : GetAction("Move")?.ReadValue<Vector2>() ?? Vector2.zero;
        }

        public Vector2 GetLookDelta() => GetLookDelta(out _);

        public Vector2 GetLookDelta(out bool fromStick)
        {
            fromStick = false;
            if (GameplayInputBlocked)
                return Vector2.zero;

            InputAction look = GetAction("Look");
            fromStick = look?.activeControl?.device is Gamepad or Joystick;
            return look?.ReadValue<Vector2>() ?? Vector2.zero;
        }

        internal bool GetGrenadeConfirmDown() => !GameplayInputBlocked && WasPressedThisFrame("Fire");
        internal bool GetGrenadeCancelDown() => !GameplayInputBlocked && WasPressedThisFrame("Aim");

        internal void SetGrenadeCombatInput(bool value)
        {
            if (grenadeOwnsCombatInput && !value)
            {
                grenadeInputReleasedFrame = Time.frameCount;
                fireBlockedUntilRelease = IsPressed("Fire");
                aimBlockedUntilRelease = IsPressed("Aim");
            }
            grenadeOwnsCombatInput = value;
        }

        internal void UpdateGrenadeInputRelease()
        {
            if (WasReleasedThisFrame("Fire") || !IsPressed("Fire")) fireBlockedUntilRelease = false;
            if (WasReleasedThisFrame("Aim") || !IsPressed("Aim")) aimBlockedUntilRelease = false;
        }

        private int readerClosedFrame = -1;
        internal void SuppressReaderClick()
        {
            readerClosedFrame = Time.frameCount;
            fireBlockedUntilRelease |= IsPressed("Fire");
        }

        private bool GrenadeBlocksWeapon => grenadeOwnsCombatInput || grenadeInputReleasedFrame == Time.frameCount;
        public bool GetFireInput() => !GameplayInputBlocked && readerClosedFrame != Time.frameCount && !GrenadeBlocksWeapon && !fireBlockedUntilRelease && IsPressed("Fire");
        public bool GetFireInputDown() => !GameplayInputBlocked && readerClosedFrame != Time.frameCount && !GrenadeBlocksWeapon && !fireBlockedUntilRelease && WasPressedThisFrame("Fire");
        public bool GetReloadInputDown() => !GameplayInputBlocked && !GrenadeBlocksWeapon && WasPressedThisFrame("Reload");
        public bool GetReloadInput() => !GameplayInputBlocked && !GrenadeBlocksWeapon && IsPressed("Reload");
        public bool GetInspectInputDown() => !GameplayInputBlocked && WasPressedThisFrame("Inspect");
        // Raw held state is intentional: Weapon owns the gameplay-block check
        // but still needs to track the physical release edge while a menu or
        // match-state block is active, otherwise holding RMB through unblock
        // would create a synthetic new toggle.
        public bool GetAimInput() => !GrenadeBlocksWeapon && !aimBlockedUntilRelease && IsPressed("Aim");
        public bool GetAimInputDown() => !GameplayInputBlocked && !GrenadeBlocksWeapon && !aimBlockedUntilRelease && WasPressedThisFrame("Aim");
        public bool GetWeapon1InputDown() => !GameplayInputBlocked && WasPressedThisFrame("Weapon1");
        public bool GetWeapon2InputDown() => !GameplayInputBlocked && WasPressedThisFrame("Weapon2");
        public bool GetInteractInputDown() => !GameplayInputBlocked && WasPressedThisFrame("Interact");
        public bool GetInteractInput() => !GameplayInputBlocked && IsPressed("Interact");
        public bool GetInteractInputUp() => WasReleasedThisFrame("Interact");
        public bool GetTrackInputDown() => !GameplayInputBlocked && WasPressedThisFrame("Track");
        public bool GetTrackInput() => !GameplayInputBlocked && IsPressed("Track");
        public bool GetJumpInputDown() => !GameplayInputBlocked && WasPressedThisFrame("Jump");
        public bool GetGrenadeInputDown() => !GameplayInputBlocked && WasPressedThisFrame("Grenade");
        public bool GetCycleGrenadeInputDown() => !GameplayInputBlocked && WasPressedThisFrame("CycleGrenade");
        public bool GetMedkitInputDown() => !GameplayInputBlocked && WasPressedThisFrame("Medkit");
        public bool GetAntidoteInputDown() => !GameplayInputBlocked && WasPressedThisFrame("Antidote");
        public bool GetSprintInput() => !GameplayInputBlocked && IsPressed("Sprint");
        public bool GetTesterGodModeInputDown() => !GameplayInputBlocked && WasPressedThisFrame("TesterGodMode");
        public bool GetTesterSpeedInputDown() => !GameplayInputBlocked && WasPressedThisFrame("TesterSpeed");
        public bool GetPauseInputDown() => WasPressedThisFrame("Pause");
        // Escape stays available for menus in scenes opened without the gameplay action map.
        internal static bool MenuBackPressed => Keyboard.current?.escapeKey.wasPressedThisFrame == true
            || Instance?.GetPauseInputDown() == true;

        public bool GetReadKeyDataInputDown() => WasPressedThisFrame("ReadKeyData");

        public string GetBindingDisplayName(string actionName, string partName = null)
        {
            InputAction action = GetAction(actionName);
            int index = FindRebindableBinding(action, partName);
            return index < 0 ? "--" : action.GetBindingDisplayString(index, InputBinding.DisplayStringOptions.DontIncludeInteractions);
        }

        /// <summary>HUD-only binding label. Never substitutes a keyboard key for an unbound gamepad action.</summary>
        public string GetPromptDisplayName(string actionName)
        {
            var action = GetAction(actionName);
            int index = GetPromptBindingIndex(action);
            return index < 0 ? "--" : action.GetBindingDisplayString(index, InputBinding.DisplayStringOptions.DontIncludeInteractions);
        }

        public string GetPromptBindingPath(string actionName)
        {
            var action = GetAction(actionName);
            int index = GetPromptBindingIndex(action);
            return index < 0 ? string.Empty : action.bindings[index].effectivePath;
        }

        private int GetPromptBindingIndex(InputAction action)
        {
            if (action == null) return -1;
            for (int i = 0; i < action.bindings.Count; i++)
            {
                var binding = action.bindings[i];
                if (binding.isComposite || binding.isPartOfComposite) continue;
                string path = binding.effectivePath;
                if (string.IsNullOrEmpty(path)) continue;
                string layout = InputControlPath.TryGetDeviceLayout(path);
                bool gamepad = layout != null && (InputSystem.IsFirstLayoutBasedOnSecond(layout, "Gamepad")
                    || InputSystem.IsFirstLayoutBasedOnSecond(layout, "Joystick"));
                if (gamepad != promptUsesGamepad) continue;
                return i;
            }
            return -1;
        }

        private void OnPromptActionChange(object source, InputActionChange change)
        {
            if (change == InputActionChange.BoundControlsChanged && ReferenceEquals(source, actionAsset))
            { PromptBindingsChanged?.Invoke(); return; }
            if (change != InputActionChange.ActionPerformed || source is not InputAction action
                || action.actionMap?.asset != actionAsset || activeRebind != null) return;
            var control = action.activeControl;
            if (control == null) return;
            // Mouse jitter and analog noise must not switch the prompt scheme.
            if (action.name == "Look" && control.device is Mouse && action.ReadValue<Vector2>().sqrMagnitude < 4f) return;
            if ((action.name == "Move" || action.name == "Look") && action.ReadValue<Vector2>().sqrMagnitude < .04f) return;
            PlayerDiagnostics.InputPerformed();
            bool gamepad = control.device is Gamepad || control.device is Joystick;
            if (gamepad == promptUsesGamepad) return;
            promptUsesGamepad = gamepad;
            PromptBindingsChanged?.Invoke();
        }

        public bool StartInteractiveRebind(string actionName, Action<bool> completed) =>
            StartInteractiveRebind(actionName, null, completed);

        public bool StartInteractiveRebind(string actionName, string partName, Action<bool> completed,
            Action<string> conflict = null)
        {
            CancelInteractiveRebind();
            InputAction action = GetAction(actionName);
            int bindingIndex = FindRebindableBinding(action, partName);
            if (bindingIndex < 0)
            {
                completed?.Invoke(false);
                return false;
            }

            bool enabled = action.enabled;
            action.Disable();
            string conflictingAction = null;
            activeRebind = action.PerformInteractiveRebinding(bindingIndex)
                .WithControlsHavingToMatchPath("<Keyboard>")
                .WithControlsHavingToMatchPath("<Mouse>")
                .WithControlsExcluding("<Mouse>/position")
                .WithControlsExcluding("<Mouse>/delta")
                .WithControlsExcluding("<Mouse>/scroll")
                .WithExpectedControlType<UnityEngine.InputSystem.Controls.ButtonControl>()
                .WithCancelingThrough("<Keyboard>/escape")
                .OnApplyBinding((operation, path) =>
                {
                    conflictingAction = FindBindingConflict(gameplayMap, action, bindingIndex, path);
                    if (conflictingAction == null)
                        action.ApplyBindingOverride(bindingIndex, path);
                })
                .OnCancel(operation => Finish(operation, false))
                .OnComplete(operation => Finish(operation, conflictingAction == null));
            activeRebind.Start();
            return true;

            void Finish(InputActionRebindingExtensions.RebindingOperation operation, bool accepted)
            {
                operation.Dispose();
                activeRebind = null;
                if (enabled) action.Enable();
                if (accepted)
                    SaveBindingOverrides();
                completed?.Invoke(accepted);
                if (conflictingAction != null) conflict?.Invoke(conflictingAction);
            }
        }

        internal static string FindBindingConflict(InputActionMap map, InputAction target, int index, string path)
        {
            foreach (InputAction action in map.actions)
            {
                if ((target.name == "ReadKeyData" && action.name == "Jump") ||
                    (target.name == "Jump" && action.name == "ReadKeyData")) continue;
                for (int i = 0; i < action.bindings.Count; i++)
                {
                    if ((action == target && i == index) || action.bindings[i].isComposite) continue;
                    if (string.Equals(action.bindings[i].effectivePath, path, StringComparison.OrdinalIgnoreCase))
                        return action.name == "Move" ? $"Move {action.bindings[i].name}" : action.name;
                }
            }
            return null;
        }

        public void CancelInteractiveRebind()
        {
            if (activeRebind == null)
                return;

            // Cancel invokes the operation callback synchronously. The callback
            // disposes and clears activeRebind; do not dereference it again.
            activeRebind.Cancel();
        }

        public void ResetBindingsToDefault()
        {
            CancelInteractiveRebind();
            actionAsset.RemoveAllBindingOverrides();
            SaveBindingOverrides();
        }

        internal static int FindRebindableBinding(InputAction action, string partName = null)
        {
            if (action == null) return -1;
            for (int i = 0; i < action.bindings.Count; i++)
            {
                InputBinding binding = action.bindings[i];
                if (partName != null)
                {
                    if (binding.isPartOfComposite && string.Equals(partName, binding.name, StringComparison.OrdinalIgnoreCase))
                        return i;
                }
                else if (!binding.isComposite && !binding.isPartOfComposite)
                {
                    string layout = InputControlPath.TryGetDeviceLayout(binding.path);
                    if (layout is "Keyboard" or "Mouse" || layout == null)
                        return i;
                }
            }

            return -1;
        }

        private void SaveBindingOverrides()
        {
            if (actionAsset == null)
                return;

            PlayerPrefs.SetString(BindingOverridesKey, actionAsset.SaveBindingOverridesAsJson());
            PlayerPrefs.Save();
            PromptBindingsChanged?.Invoke();
        }

        private void LoadBindingOverrides()
        {
            if (actionAsset == null || !PlayerPrefs.HasKey(BindingOverridesKey))
                return;

            string json = PlayerPrefs.GetString(BindingOverridesKey, string.Empty);
            if (!string.IsNullOrEmpty(json))
                actionAsset.LoadBindingOverridesFromJson(json);
        }
    }
}
