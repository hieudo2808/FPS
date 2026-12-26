using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.Collections;
using Unity.Netcode;
using Unity.Services.Authentication;
using Unity.Services.Multiplayer;
using UnityEngine;

namespace FPS
{
    /// <summary>Proves to the host, through the Unity session, which account a client plays with, so a saved campaign finds its owner.</summary>
    public sealed class CampaignOwnerProof
    {
        internal const string CampaignOwnerMessage = "FPS/Campaign/Owner";
        private const string CampaignOwnerProperty = "fpsCampaignOwnerProof";
        private static readonly TimeSpan OwnerProofPollInterval = TimeSpan.FromMilliseconds(500);
        private enum CampaignOwnerStep : byte { Request, Challenge, Published }
        private sealed class CampaignOwnerChallenge
        {
            public readonly string Nonce = Guid.NewGuid().ToString("N");
            public readonly double ExpiresAt = Time.realtimeSinceStartupAsDouble + NetworkGameManager.CampaignOwnerTimeoutSeconds;
            public bool Validating;
        }
        private readonly Dictionary<ulong, CampaignOwnerChallenge> campaignOwnerChallenges = new();
        private int campaignOwnerGeneration;
        private bool receivedCampaignOwnerChallenge;
        private Task campaignOwnerRefresh;
        private double nextCampaignOwnerRefresh;

        private readonly NetworkGameManager game;

        public CampaignOwnerProof(NetworkGameManager game) => this.game = game;

        internal string GetVerifiedCampaignOwner(SessionPlayerId id)
        {
            return game.IsHosting && game.playerRegistry.TryGetByStableId(id, out var record)
                ? record.VerifiedCampaignOwner
                : null;
        }

        internal void VerifyHostCampaignOwner()
        {
            var authentication = AuthenticationService.Instance;
            if (authentication.IsSignedIn && game.playerRegistry.TryGetByClientId(NetworkManager.ServerClientId, out var host))
                game.playerRegistry.TryVerifyCampaignOwner(host, authentication.PlayerId);
        }

        internal async Task RequestCampaignOwnerProofAsync(ISession session)
        {
            int generation = campaignOwnerGeneration;
            receivedCampaignOwnerChallenge = false;
            var manager = NetworkManager.Singleton;
            if (session == null || manager == null || manager.IsServer)
                return;

            try
            {
                double expiresAt = Time.realtimeSinceStartupAsDouble + NetworkGameManager.CampaignOwnerTimeoutSeconds;
                // NGO may already be listening while the host's Unity Session is being created.
                while (IsCampaignOwnerConnectionCurrent(session, generation) && !receivedCampaignOwnerChallenge
                    && Time.realtimeSinceStartupAsDouble < expiresAt)
                {
                    SendCampaignOwnerMessage(manager, NetworkManager.ServerClientId, CampaignOwnerStep.Request);
                    await Task.Delay(TimeSpan.FromSeconds(1), game.lifetimeCancellation.Token);
                }
            }
            catch (OperationCanceledException) { }
        }

        internal void HandleCampaignOwnerMessage(ulong sender, FastBufferReader reader)
        {
            var manager = NetworkManager.Singleton;
            if (manager == null || game.currentSession == null || !reader.TryBeginRead(sizeof(byte)))
                return;

            reader.ReadValue(out byte value);
            switch ((CampaignOwnerStep)value)
            {
                case CampaignOwnerStep.Request when manager.IsServer && sender != NetworkManager.ServerClientId:
                    if (!game.playerRegistry.TryGetByClientId(sender, out var player) || player.VerifiedCampaignOwner != null)
                        return;
                    if (!campaignOwnerChallenges.TryGetValue(sender, out var challenge)
                        || Time.realtimeSinceStartupAsDouble >= challenge.ExpiresAt)
                    {
                        challenge = new CampaignOwnerChallenge();
                        campaignOwnerChallenges[sender] = challenge;
                    }
                    SendCampaignOwnerMessage(manager, sender, CampaignOwnerStep.Challenge, new FixedString64Bytes(challenge.Nonce));
                    break;
                case CampaignOwnerStep.Challenge when !manager.IsServer && sender == NetworkManager.ServerClientId:
                    if (receivedCampaignOwnerChallenge)
                        return;
                    reader.ReadValueSafe(out FixedString64Bytes nonce);
                    receivedCampaignOwnerChallenge = true;
                    _ = PublishCampaignOwnerProofAsync(game.currentSession, campaignOwnerGeneration, nonce.ToString());
                    break;
                case CampaignOwnerStep.Published when manager.IsServer && sender != NetworkManager.ServerClientId:
                    if (campaignOwnerChallenges.TryGetValue(sender, out var pending) && !pending.Validating
                        && game.playerRegistry.TryGetByClientId(sender, out var record))
                    {
                        pending.Validating = true;
                        _ = VerifyCampaignOwnerAsync(game.currentSession, sender, record, pending);
                    }
                    break;
            }
        }

        private static void SendCampaignOwnerMessage(NetworkManager manager, ulong recipient, CampaignOwnerStep step,
            FixedString64Bytes nonce = default)
        {
            using var writer = new FastBufferWriter(80, Allocator.Temp);
            writer.WriteValueSafe((byte)step);
            if (step == CampaignOwnerStep.Challenge)
                writer.WriteValueSafe(nonce);
            manager.CustomMessagingManager.SendNamedMessage(CampaignOwnerMessage, recipient, writer, NetworkDelivery.ReliableSequenced);
        }

        private async Task PublishCampaignOwnerProofAsync(ISession session, int generation, string nonce)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(game.lifetimeCancellation.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(NetworkGameManager.CampaignOwnerTimeoutSeconds));
            try
            {
                for (int attempt = 0; attempt < 3 && IsCampaignOwnerConnectionCurrent(session, generation); attempt++)
                {
                    var player = session.CurrentPlayer;
                    if (player == null) return;
                    player.SetProperty(CampaignOwnerProperty, new PlayerProperty(nonce, VisibilityPropertyOptions.Member));
                    try
                    {
                        await TaskCancellation.AwaitWithCancellation(session.SaveCurrentPlayerDataAsync(), timeout.Token);
                        if (IsCampaignOwnerConnectionCurrent(session, generation))
                            SendCampaignOwnerMessage(NetworkManager.Singleton, NetworkManager.ServerClientId, CampaignOwnerStep.Published);
                        return;
                    }
                    catch (SessionException) when (attempt < 2)
                    {
                        await Task.Delay(TimeSpan.FromSeconds(1), timeout.Token);
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (SessionException exception)
            {
                GameLog.Warning(() => $"[Campaign] Could not publish player identity ({exception.Error}).");
            }
        }

        private async Task VerifyCampaignOwnerAsync(ISession session, ulong sender, PlayerSessionRecord record, CampaignOwnerChallenge challenge)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(game.lifetimeCancellation.Token);
            timeout.CancelAfter(TimeSpan.FromSeconds(NetworkGameManager.CampaignOwnerTimeoutSeconds));
            try
            {
                while (IsCurrentCampaignOwnerChallenge(session, sender, challenge))
                {
                    var member = session.GetPlayer(record.UnityPlayerId);
                    if (CampaignOwnerProofMatches(challenge.Nonce, member?.Properties, CampaignOwnerProperty))
                    {
                        game.playerRegistry.TryVerifyCampaignOwner(record, member.Id);
                        break;
                    }

                    try
                    {
                        await TaskCancellation.AwaitWithCancellation(RefreshCampaignOwnerRoster(session), timeout.Token);
                    }
                    catch (SessionException) { /* A retry also allows lobby events time to arrive. */ }
                    await Task.Delay(OwnerProofPollInterval, timeout.Token);
                }
            }
            catch (OperationCanceledException) { }
            finally
            {
                if (campaignOwnerChallenges.TryGetValue(sender, out var pending) && pending == challenge)
                    campaignOwnerChallenges.Remove(sender);
            }
        }

        internal static bool CampaignOwnerProofMatches(string expected, IReadOnlyDictionary<string, PlayerProperty> properties, string key)
            => !string.IsNullOrEmpty(expected) && properties != null && properties.TryGetValue(key, out var property)
                && property != null && property.Visibility == VisibilityPropertyOptions.Member
                && string.Equals(expected, property.Value, StringComparison.Ordinal);

        private Task RefreshCampaignOwnerRoster(ISession session)
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (campaignOwnerRefresh != null && !campaignOwnerRefresh.IsCompleted)
                return campaignOwnerRefresh;
            if (now < nextCampaignOwnerRefresh)
                return Task.CompletedTask;

            nextCampaignOwnerRefresh = now + 2;
            return campaignOwnerRefresh = session.RefreshAsync();
        }

        private bool IsCurrentCampaignOwnerChallenge(ISession session, ulong sender, CampaignOwnerChallenge challenge)
            => game.currentSession == session && Time.realtimeSinceStartupAsDouble < challenge.ExpiresAt
                && campaignOwnerChallenges.TryGetValue(sender, out var pending) && pending == challenge;

        private bool IsCampaignOwnerConnectionCurrent(ISession session, int generation)
            => game.currentSession == session && generation == campaignOwnerGeneration && game.IsConnected;

        internal void ResetCampaignOwnerProofs()
        {
            campaignOwnerGeneration++;
            receivedCampaignOwnerChallenge = false;
            campaignOwnerChallenges.Clear();
            campaignOwnerRefresh = null;
            nextCampaignOwnerRefresh = 0;
        }

        internal void Forget(ulong clientId) => campaignOwnerChallenges.Remove(clientId);
    }
}
