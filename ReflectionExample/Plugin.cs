using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx;
using BepInEx.Unity.Mono;
using UnityEngine;

namespace GTIReflectionExample
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid    = "com.gti.reflectionexample";
        public const string PluginName    = "GTI Reflection Example";
        public const string PluginVersion = "1.0.0";

        // ClientOnly: only affects local movement, no sync needed. See README section 6.
        public const string GTICompat = "ClientOnly";

        // Optional. Shown in the main menu Mods screen. One or two plain sentences.
        public const string GTIDescription = "Press F1 to move 4x faster. Only affects you, so it works in any lobby.";

        private const KeyCode ToggleKey      = KeyCode.F1;
        private const float   SpeedMultiplier = 4f;

        private bool _speedEnabled;

        // Resolved via reflection at startup so no hard Assembly-CSharp reference is needed.
        private Type         _playerControllerType;
        private FieldInfo    _walkSpeedField;
        private FieldInfo    _runSpeedField;
        private FieldInfo    _sprintSpeedField;
        private PropertyInfo _isLocalPlayerProp;

        // Original speeds per player instance, used to restore on toggle off.
        private readonly Dictionary<UnityEngine.Object, float[]> _originalSpeeds =
            new Dictionary<UnityEngine.Object, float[]>();

        private void Awake()
        {
            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded. Press {ToggleKey} to toggle speed boost.");
            ResolveReflection();
        }

        private void ResolveReflection()
        {
            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                try { _playerControllerType = asm.GetType("PlayerController", false); }
                catch { continue; }
                if (_playerControllerType != null) break;
            }

            if (_playerControllerType == null)
            {
                Logger.LogWarning("Could not find type 'PlayerController'. Speed boost disabled.");
                return;
            }

            // The speed fields are private ([SerializeField] private float), hence NonPublic.
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            _walkSpeedField    = _playerControllerType.GetField("_walkSpeed",   flags);
            _runSpeedField     = _playerControllerType.GetField("_runSpeed",    flags);
            _sprintSpeedField  = _playerControllerType.GetField("_sprintSpeed", flags);
            // isLocalPlayer is a public Mirror NetworkBehaviour property, found through the base class.
            _isLocalPlayerProp = _playerControllerType.GetProperty("isLocalPlayer",
                BindingFlags.Instance | BindingFlags.Public);

            // With reflection a renamed field is not a compile error, so say so loudly in the log.
            if (_walkSpeedField == null || _runSpeedField == null || _sprintSpeedField == null || _isLocalPlayerProp == null)
            {
                Logger.LogWarning("PlayerController no longer has the expected speed fields or isLocalPlayer. " +
                                  "The game has changed, so this example needs updating. Speed boost disabled.");
                _playerControllerType = null;
            }
        }

        private void Update()
        {
            if (Input.GetKeyDown(ToggleKey))
            {
                _speedEnabled = !_speedEnabled;
                Logger.LogInfo($"Speed boost {(_speedEnabled ? "enabled" : "disabled")}.");

                if (!_speedEnabled)
                    RestoreAllSpeeds();
            }

            // The player object is destroyed and recreated when you move between the garage and a
            // heist, so a boost that is switched on follows the new body instead of silently dropping.
            if (_speedEnabled)
                ApplySpeedBoost();
        }

        private void ApplySpeedBoost()
        {
            if (_playerControllerType == null) return;

            foreach (UnityEngine.Object pc in FindLocalPlayers())
            {
                if (_originalSpeeds.ContainsKey(pc)) continue;   // already boosted

                float walk   = (float)_walkSpeedField.GetValue(pc);
                float run    = (float)_runSpeedField.GetValue(pc);
                float sprint = (float)_sprintSpeedField.GetValue(pc);
                _originalSpeeds[pc] = new[] { walk, run, sprint };

                _walkSpeedField.SetValue(pc,   walk   * SpeedMultiplier);
                _runSpeedField.SetValue(pc,    run    * SpeedMultiplier);
                _sprintSpeedField.SetValue(pc, sprint * SpeedMultiplier);
            }
        }

        private void RestoreAllSpeeds()
        {
            foreach (KeyValuePair<UnityEngine.Object, float[]> kv in _originalSpeeds)
            {
                UnityEngine.Object pc = kv.Key;
                if (pc == null) continue;   // UnityEngine.Object overloads ==, so this catches a destroyed player

                _walkSpeedField.SetValue(pc,   kv.Value[0]);
                _runSpeedField.SetValue(pc,    kv.Value[1]);
                _sprintSpeedField.SetValue(pc, kv.Value[2]);
            }
            _originalSpeeds.Clear();
        }

        private IEnumerable<UnityEngine.Object> FindLocalPlayers()
        {
            UnityEngine.Object[] all =
                UnityEngine.Object.FindObjectsByType(_playerControllerType, FindObjectsSortMode.None);
            foreach (UnityEngine.Object obj in all)
            {
                if ((bool)_isLocalPlayerProp.GetValue(obj, null))
                    yield return obj;
            }
        }

        // Optional. The main menu Mods screen calls this when the player switches the mod off, so it
        // can undo anything it changed. The game already stops Update/OnGUI and removes Harmony
        // patches for you; this is for the rest (here: put the player's speed back).
        public void OnGTIModDisabled()
        {
            _speedEnabled = false;
            RestoreAllSpeeds();
        }

        // Optional. Called when the player switches the mod back on. Nothing to redo here: the
        // boost is toggled by F1, and Update is running again.
        public void OnGTIModEnabled() { }

        private void OnGUI()
        {
            var style = new GUIStyle { fontSize = 22, fontStyle = FontStyle.Bold };
            style.normal.textColor = _speedEnabled ? Color.green : Color.white;

            string status = _speedEnabled ? $"Movement speed: x{SpeedMultiplier}" : "Speed boost: off";
            GUI.Label(new Rect(20, 20, 600, 40), $"[{PluginName}]  {status}  ({ToggleKey})", style);
        }
    }
}
