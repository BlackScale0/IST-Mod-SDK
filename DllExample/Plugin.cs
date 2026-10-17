using BepInEx;
using BepInEx.Unity.Mono;
using Mirror;
using UnityEngine;

namespace GTIDllExample
{
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid    = "com.gti.dllexample";
        public const string PluginName    = "GTI DLL Example";
        public const string PluginVersion = "1.0.0";

        // ClientOnly: only affects local movement, no sync needed. See README section 6.
        public const string GTICompat = "ClientOnly";

        // Optional. Shown in the main menu Mods screen. One or two plain sentences.
        public const string GTIDescription = "Press F1 to move 4x faster. Only affects you, so it works in any lobby.";

        private const KeyCode ToggleKey       = KeyCode.F1;
        private const float   SpeedMultiplier = 4f;

        private bool             _speedEnabled;
        private PlayerController _boosted;   // the player instance currently carrying the boost

        // Original speeds stored when the boost is applied so we can put them back.
        private float _origWalk;
        private float _origRun;
        private float _origSprint;

        private void Awake()
        {
            Logger.LogInfo($"{PluginName} v{PluginVersion} loaded. Press {ToggleKey} to toggle speed boost.");
        }

        private void Update()
        {
            if (Input.GetKeyDown(ToggleKey))
            {
                _speedEnabled = !_speedEnabled;
                Logger.LogInfo($"Speed boost {(_speedEnabled ? "enabled" : "disabled")}.");

                if (!_speedEnabled)
                    RestoreSpeeds();
            }

            // The player object is destroyed and recreated when you move between the garage and a
            // heist, so a boost that is switched on follows the new body instead of silently dropping.
            if (_speedEnabled)
                ApplySpeedBoost();
        }

        // The local player is the one this client owns. Mirror exposes it directly, no scene search.
        private static PlayerController GetLocalPlayer()
        {
            NetworkIdentity local = NetworkClient.localPlayer;
            return local != null ? local.GetComponent<PlayerController>() : null;
        }

        private void ApplySpeedBoost()
        {
            PlayerController player = GetLocalPlayer();
            if (player == null || player == _boosted) return;

            // _walkSpeed and friends are private in the game. This compiles because the csproj
            // publicizes Assembly-CSharp (see Publicize="true" there), so private members are
            // reachable like any public field. A previous body that is already gone needs no
            // restoring; we just take the new one's untouched values.
            _origWalk   = player._walkSpeed;
            _origRun    = player._runSpeed;
            _origSprint = player._sprintSpeed;

            player._walkSpeed   = _origWalk   * SpeedMultiplier;
            player._runSpeed    = _origRun    * SpeedMultiplier;
            player._sprintSpeed = _origSprint * SpeedMultiplier;

            _boosted = player;
        }

        private void RestoreSpeeds()
        {
            // UnityEngine.Object overloads ==, so this is also false for a destroyed player.
            if (_boosted != null)
            {
                _boosted._walkSpeed   = _origWalk;
                _boosted._runSpeed    = _origRun;
                _boosted._sprintSpeed = _origSprint;
            }
            _boosted = null;
        }

        // Optional. The main menu Mods screen calls this when the player switches the mod off, so it
        // can undo anything it changed. The game already stops Update/OnGUI and removes Harmony
        // patches for you; this is for the rest (here: put the player's speed back).
        public void OnGTIModDisabled()
        {
            _speedEnabled = false;
            RestoreSpeeds();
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
