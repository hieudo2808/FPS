using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using UnityEngine;

namespace FPS
{
    /// <summary>Signs this machine in to Unity Services and names the local player.</summary>
    public sealed class OnlineSignIn
    {
        private const string AuthenticationProfilePref = "OnlineAuthenticationProfile";
        private const string DefaultAuthenticationProfile = "default";

        private readonly NetworkGameManager game;

        public OnlineSignIn(NetworkGameManager game) => this.game = game;

        internal async Task InitializeUnityServicesAsync(CancellationToken cancellationToken)
        {
            try
            {
                Task initializationTask = UnityServices.InitializeAsync();
                await TaskCancellation.AwaitWithCancellation(initializationTask, cancellationToken);
                var authentication = AuthenticationService.Instance;
                if (!authentication.IsSignedIn)
                {
                    string profile = SelectAuthenticationProfile(
                        PlayerPrefs.GetString(AuthenticationProfilePref),
                        PlayerPrefs.GetString("PlayerName"),
                        candidate =>
                        {
                            SwitchAuthenticationProfile(authentication, candidate);
                            return authentication.SessionTokenExists;
                        });
                    SwitchAuthenticationProfile(authentication, profile);
                    await TaskCancellation.AwaitWithCancellation(authentication.SignInAnonymouslyAsync(), cancellationToken);
                }

                PlayerPrefs.SetString(AuthenticationProfilePref, authentication.Profile);
                PlayerPrefs.Save();
                game.IsServicesInitialized = true;
            }
            catch (OperationCanceledException)
            {
                // Object lifetime ended while services were initializing.
            }
            catch (Exception exception)
            {
                game.IsServicesInitialized = false;
                game.sessionCoordinator.Transition(SessionState.Failed);
                GameLog.Error($"[Services] Initialization failed: {exception.Message}");
                game.RaiseConnectionFailed("Online services could not be initialized.");
            }
        }

        private static void SwitchAuthenticationProfile(IAuthenticationService authentication, string profile)
        {
            if (!string.Equals(authentication.Profile, profile, StringComparison.Ordinal))
                authentication.SwitchProfile(profile);
        }

        internal static string SelectAuthenticationProfile(string savedProfile, string callsign, Func<string, bool> hasCachedSession)
        {
            const string profilePattern = @"\A[a-zA-Z0-9_-]{1,30}\z";
            if (Regex.IsMatch(savedProfile ?? string.Empty, profilePattern))
                return savedProfile;

            string legacyProfile = (callsign ?? string.Empty).Trim().Split(' ')[0];
            if (legacyProfile.Length > 30)
                legacyProfile = legacyProfile.Substring(0, 30);
            return Regex.IsMatch(legacyProfile, profilePattern) && hasCachedSession(legacyProfile)
                ? legacyProfile
                : DefaultAuthenticationProfile;
        }

        internal static string GetLocalUnityPlayerId()
        {
            try
            {
                string playerId = AuthenticationService.Instance.PlayerId;
                return string.IsNullOrWhiteSpace(playerId) ? $"local-{SystemInfo.deviceUniqueIdentifier}" : playerId;
            }
            catch (Exception)
            {
                return $"local-{SystemInfo.deviceUniqueIdentifier}";
            }
        }

        internal static string GetLocalPlayerName()
        {
            string fallback = $"Player{UnityEngine.Random.Range(1000, 9999)}";
            string value = PlayerPrefs.GetString("PlayerName", fallback).Trim();
            if (string.IsNullOrEmpty(value))
                value = fallback;

            while (value.Length > 1 && System.Text.Encoding.UTF8.GetByteCount(value) > 63)
                value = value.Substring(0, value.Length - 1);
            return value;
        }
    }
}
