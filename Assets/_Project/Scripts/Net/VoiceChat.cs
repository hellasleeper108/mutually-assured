#if MA_VIVOX
using System;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Vivox;
using UnityEngine;

namespace MutuallyAssured
{
    /// <summary>
    /// Vivox proximity voice for the first playable: everyone joins one positional channel named after
    /// the host's session code, and the channel position follows the local player's head.
    /// Game networking never carries audio. Red phones and wiretaps come later (see design doc).
    /// Requires the project to be linked to a Unity Cloud project with Vivox enabled.
    /// </summary>
    public static class VoiceChat
    {
        private static string _channel;
        private static GameObject _anchor;
        private static bool _joined;

        public static async void Join(PlayerController local)
        {
            try
            {
                if (UnityServices.State != ServicesInitializationState.Initialized)
                    await UnityServices.InitializeAsync();
                if (!AuthenticationService.Instance.IsSignedIn)
                    await AuthenticationService.Instance.SignInAnonymouslyAsync();
                await VivoxService.Instance.InitializeAsync();
                await VivoxService.Instance.LoginAsync(new LoginOptions { DisplayName = PlayerController.PendingName });

                while (GameState.Instance == null || string.IsNullOrEmpty(GameState.Instance.SessionCode.Value))
                    await Task.Delay(250);

                _channel = "sunnyvale-" + GameState.Instance.SessionCode.Value;
                // audible 40 m, full volume within 3 m, natural falloff.
                var props = new Channel3DProperties(40, 3, 1.0f, AudioFadeModel.InverseByDistance);
                await VivoxService.Instance.JoinPositionalChannelAsync(_channel, ChatCapability.AudioOnly, props);
                _anchor = local.Cam != null ? local.Cam.gameObject : local.gameObject;
                _joined = true;
                Debug.Log("[Vivox] Joined " + _channel);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Vivox] Voice unavailable: " + e.Message);
            }
        }

        public static void Tick()
        {
            if (_joined && _anchor != null) VivoxService.Instance.Set3DPosition(_anchor, _channel);
        }

        public static async void Leave()
        {
            if (!_joined) return;
            _joined = false;
            try
            {
                await VivoxService.Instance.LeaveAllChannelsAsync();
                await VivoxService.Instance.LogoutAsync();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Vivox] " + e.Message);
            }
        }
    }

    /// <summary>Pushes the listener/speaker position to Vivox a few times a second.</summary>
    public class VoiceUpdater : MonoBehaviour
    {
        private float _t;

        private void Update()
        {
            _t -= Time.unscaledDeltaTime;
            if (_t > 0f) return;
            _t = 0.25f;
            VoiceChat.Tick();
        }
    }
}
#endif
