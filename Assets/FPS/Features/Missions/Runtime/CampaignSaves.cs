using System.Collections.Generic;
using System.Collections;
using System.Linq;
using System;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using System.IO;

namespace FPS
{
    /// <summary>Writes chapter checkpoints and restores the squad from the last one, in memory or on disk.</summary>
    public sealed class CampaignSaves
    {
        private readonly CampaignMissionController mission;

        public CampaignSaves(CampaignMissionController mission) => this.mission = mission;

        private static readonly Unity.Profiling.ProfilerMarker SaveSample = new("FPS.Campaign.Checkpoint");

        private CampaignCheckpoint checkpoint, failedSaveCheckpoint;
        private bool diskResumePending;
        private System.Threading.Tasks.Task checkpointWrite;
        private CampaignCheckpoint writingCheckpoint;

        public void Tick()
        {
            if (checkpointWrite != null && checkpointWrite.IsCompleted) FinishWrite();
        }

        public void Save(int index, bool preparing = false, bool preserveContinue = false)
        {
            using var sample = SaveSample.Auto();
            mission.State.checkpoint = index;
            if(index % 2 == 0) mission.State.supplyPartySize = Mathf.Clamp(mission.Players.Count(p=>p.LifeState!=PlayerLifeState.Spectating),1,4);
            var saved = mission.State.Copy(); saved.phase = CampaignPhase.Exploring; saved.partyGate = default;
            if (saved.tankStage == CampaignTankStage.Active) saved.tankStage = CampaignTankStage.Pending;
            if (preparing)
            {
                var last = mission.State.chapter == CampaignChapter.Factory ? CampaignObjectiveId.FactoryRoute : mission.State.chapter == CampaignChapter.Asylum ? CampaignObjectiveId.AsylumLift : CampaignObjectiveId.LabTransmit;
                saved.completed &= ~CampaignState.Bit(last);
                if (mission.State.chapter == CampaignChapter.Laboratory) saved.tankStage = CampaignTankStage.Dormant;
            }
            var connected = mission.Players.Where(p => p.LifeState != PlayerLifeState.Spectating)
                .OrderBy(p => p.OwnerClientId == Unity.Netcode.NetworkManager.ServerClientId ? 0 : 1).ToArray();
            var network = NetworkGameManager.Instance;
            var previousCheckpoint = checkpoint;
            checkpoint = new CampaignCheckpoint { state = saved };
            foreach (var player in connected)
            {
                var snapshot = player.CaptureRuntimeSnapshot();
                mission.Roster.Remember(snapshot);
                checkpoint.players.Add(CampaignPlayerSave.Capture(snapshot, mission.Roster.SaveOwner(network, snapshot.sessionPlayerId, previousCheckpoint)));
            }
            foreach (var retained in mission.Roster.Snapshots.Values.OrderBy(s => s.sessionPlayerId.Value))
            {
                if (checkpoint.players.Count >= 4) break;
                if (checkpoint.players.Any(p => p.playerId == retained.sessionPlayerId.Value)) continue;
                var absent = CampaignPlayerSave.Capture(retained, mission.Roster.SaveOwner(network, retained.sessionPlayerId, previousCheckpoint));
                checkpoint.players.Add(absent);
            }
            checkpoint.labAmmoChosen = mission.LabAmmoChosen;
            foreach (var claim in mission.AmmoClaims)
                checkpoint.players.Find(p => p.playerId == claim.owner)?.ammoClaims.Add(claim.supply.ToString());
            foreach (var id in mission.ClaimedSupplies) checkpoint.claimedSupplies.Add(id.ToString());
            WriteCheckpoint(checkpoint, preserveContinue);
        }

        private void WriteCheckpoint(CampaignCheckpoint toSave, bool preserveContinue = false)
        {
            // Serialize writes to the same .tmp and .previous files. Normally the earlier
            // checkpoint has already completed many seconds before the next one is reached.
            FinishWrite();
            try
            {
                string path = CampaignCheckpoint.SavePath;
                // A new session must leave the existing continue slot available for the host to load.
                if (preserveContinue && (System.IO.File.Exists(path) || System.IO.File.Exists(path + ".previous"))) return;
                checkpointWrite = toSave.SaveAsync(path);
                writingCheckpoint = toSave;
            }
            catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException or System.IO.InvalidDataException)
            {
                ReportWriteFailure(toSave, e);
            }
        }

        public void FinishWrite()
        {
            if (checkpointWrite == null) return;
            var task = checkpointWrite;
            var saved = writingCheckpoint;
            checkpointWrite = null;
            writingCheckpoint = null;
            try { task.GetAwaiter().GetResult(); }
            catch (Exception e)
            {
                ReportWriteFailure(saved, e);
                return;
            }
            failedSaveCheckpoint = null;
            CampaignSaveNotice.ReportSaved(saved.state.checkpoint);
        }

        private void ReportWriteFailure(CampaignCheckpoint save, Exception error)
        {
            failedSaveCheckpoint = save;
            Debug.LogError("Campaign save failed: " + error.Message);
            CampaignSaveNotice.ReportSaveFailed(RetrySaveCheckpoint);
        }

        private void RetrySaveCheckpoint()
        {
            if (!mission.IsSpawned || !mission.IsServer || failedSaveCheckpoint == null || checkpointWrite != null) return;
            WriteCheckpoint(failedSaveCheckpoint);
        }

        /// <summary>A finished campaign can no longer be continued.</summary>
        public void Retire()
        {
            FinishWrite();
            failedSaveCheckpoint = null;
            try { CampaignCheckpoint.Retire(); }
            catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
            { Debug.LogWarning($"Campaign checkpoint could not be retired: {ex.Message}"); }
        }

        public void Retry(bool fromDisk)
        {
            if (fromDisk)
            {
                if (!mission.CanResumeSavedCampaign || diskResumePending) return;
                FinishWrite();
                if (!CampaignCheckpoint.TryLoad(out var loaded, out var error))
                {
                    ReportResumeFailure(error);
                    return;
                }
                if (!loaded.needsLegacyPlayerDefaults && HasPendingCampaignOwners())
                    mission.StartCoroutine(WaitForCampaignOwners(loaded));
                else
                    ResumeCheckpoint(loaded);
                return;
            }
            if (checkpoint != null) ApplyCheckpoint(null);
        }

        private bool HasPendingCampaignOwners()
        {
            var network = NetworkGameManager.Instance;
            return network != null && network.HasCampaignOwnerVerification
                && mission.Players.Any(player => IsCampaignOwnerPending(player.LifeState, network.GetVerifiedCampaignOwner(player.StablePlayerId)));
        }

        public static bool IsCampaignOwnerPending(PlayerLifeState lifeState, string verifiedOwner)
            => lifeState != PlayerLifeState.Spectating && string.IsNullOrEmpty(verifiedOwner);

        private IEnumerator WaitForCampaignOwners(CampaignCheckpoint loaded)
        {
            diskResumePending = true;
            double expiresAt = Time.realtimeSinceStartupAsDouble + NetworkGameManager.CampaignOwnerTimeoutSeconds;
            var originalCheckpoint = checkpoint;
            uint revision = mission.State.revision;
            try
            {
                while (mission.IsSpawned && mission.CanResumeSavedCampaign && mission.State.revision == revision && checkpoint == originalCheckpoint)
                {
                    if (!HasPendingCampaignOwners())
                    {
                        ResumeCheckpoint(loaded);
                        yield break;
                    }
                    if (Time.realtimeSinceStartupAsDouble >= expiresAt)
                    {
                        ReportResumeFailure("Could not verify the connected players in time.");
                        yield break;
                    }
                    yield return new WaitForSecondsRealtime(0.25f);
                }
                if (mission.IsSpawned) ReportResumeFailure("The current attempt changed while checking player identities.");
            }
            finally
            {
                diskResumePending = false;
            }
        }

        private void ResumeCheckpoint(CampaignCheckpoint loaded)
        {
            var network = NetworkGameManager.Instance;
            int chapter = (int)loaded.state.chapter;
            var destination = mission.chapters != null && chapter < mission.chapters.Length ? mission.chapters[chapter] : null;
            if (destination == null || destination.arrivals == null || destination.arrivals.Length == 0
                || destination.arrivals.Any(arrival => arrival == null))
            {
                ReportResumeFailure("The checkpoint chapter has no valid arrivals.");
                return;
            }

            var prepared = new Dictionary<ulong, PlayerRuntimeSnapshot>();
            var rebased = new CampaignCheckpoint { state = loaded.state, claimedSupplies = loaded.claimedSupplies, labAmmoChosen = loaded.labAmmoChosen };
            foreach (var player in mission.Players)
            {
                var id = player.StablePlayerId;
                if (!id.IsValid) continue;
                string owner = network?.GetVerifiedCampaignOwner(id);
                PlayerRuntimeSnapshot restored;
                if (loaded.needsLegacyPlayerDefaults)
                {
                    var arrival = destination.arrivals[(int)(player.OwnerClientId % (ulong)destination.arrivals.Length)];
                    restored = player.CreateDefaultCampaignSnapshot(arrival.position, arrival.rotation, loaded.state.chapter);
                }
                else
                {
                    var saved = loaded.FindPlayerByOwner(owner);
                    if (saved == null) continue;
                    restored = mission.Roster.PlaceRestored(saved.Restore(id), player.OwnerClientId, loaded.state.chapter, destination);
                }
                prepared.Add(id.Value, restored);
                var slot = CampaignPlayerSave.Capture(restored, owner);
                if (!loaded.needsLegacyPlayerDefaults) slot.ammoClaims.AddRange(loaded.FindPlayerByOwner(owner).ammoClaims);
                rebased.players.Add(slot);
            }
            if (!loaded.needsLegacyPlayerDefaults)
            {
                int unmatched = loaded.players.Count(saved => !rebased.players.Any(r => !string.IsNullOrEmpty(r.unityPlayerId) && r.unityPlayerId == saved.unityPlayerId));
                if (unmatched > 0)
                {
                    Debug.LogWarning($"Campaign Resume: {unmatched} saved slot(s) matched no connected player and were not restored.");
                    CampaignSaveNotice.ReportUnrestoredSlots(unmatched);
                }
            }
            if (prepared.Count == 0)
            {
                ReportResumeFailure("No connected player matches the saved checkpoint.");
                return;
            }

            checkpoint = rebased;
            ApplyCheckpoint(prepared);
        }

        private static void ReportResumeFailure(string error)
        {
            Debug.LogWarning("Campaign Resume failed: " + error);
            CampaignHUD.Instance?.ShowMessage("Could not resume the saved checkpoint.");
        }

        private void ApplyCheckpoint(Dictionary<ulong, PlayerRuntimeSnapshot> prepared)
        {
            mission.ClearEnemies(); mission.Holds.Reset();
            mission.RestoreState(checkpoint.state); mission.ClaimedSupplies.Clear();
            if (mission.State.tankStage == CampaignTankStage.Active) mission.State.tankStage = CampaignTankStage.Pending;
            mission.Transfer.Cancel();
            mission.Roster.Snapshots.Clear();
            mission.AmmoClaims.Clear();
            mission.LabAmmoChosen = checkpoint.labAmmoChosen;
            foreach (var savedPlayer in checkpoint.players)
            {
                mission.Roster.Snapshots[savedPlayer.playerId] = savedPlayer.Restore(new SessionPlayerId(savedPlayer.playerId));
                foreach (var id in savedPlayer.ammoClaims)
                    mission.AmmoClaims.Add(new CampaignAmmoClaim { owner = savedPlayer.playerId, supply = new FixedString64Bytes(id) });
            }
            foreach (string id in checkpoint.claimedSupplies) mission.ClaimedSupplies.Add(new FixedString64Bytes(id));
            foreach (var p in mission.Players)
            {
                if (prepared != null && prepared.TryGetValue(p.StablePlayerId.Value, out var restored))
                {
                    mission.Roster.TrackRestored(restored, p.OwnerClientId);
                    p.RestoreCampaignSnapshot(restored);
                }
                else if (prepared == null && mission.Roster.Snapshots.TryGetValue(p.StablePlayerId.Value, out var saved))
                    p.RestoreCampaignSnapshot(mission.Roster.PrepareReconnect(saved, p.OwnerClientId));
                else p.SetCampaignSpectating();
            }
            mission.Transfer.Cancel(); mission.Roster.ClearDisconnectGrace();
            mission.BeginAttempt();
            mission.PhaseStarted = mission.Now; mission.ReadingUntil = mission.Now + mission.settings.readingGraceSeconds; mission.Publish();
            mission.CheckpointRestoredRpc(mission.State.revision);
        }
    }

    [Serializable]
    public sealed class CampaignPlayerSave
    {
        public ulong playerId;
        public List<string> ammoClaims = new();
        public string unityPlayerId;
        public Vector3 position;
        public Quaternion rotation;
        public float health;
        public float infection;
        public PlayerLifeState lifeState;
        public byte equipped;
        public int medicine;
        public byte survivalInventoryVersion;
        public int fragCount, incendiaryCount, medkitCount, antidoteCount;
        public ThrowableKind selectedThrowable;
        public byte chapter;
        public double lifeStateDeadline;
        public PrimaryWeaponId primary;
        public CampaignWeaponSave first;
        public CampaignWeaponSave second;
        internal static CampaignPlayerSave Capture(PlayerRuntimeSnapshot s, string verifiedOwner)
        {
            // Checkpoints cannot resume a live revive deadline after a party timeout.
            if (s.lifeState == PlayerLifeState.Downed) { s.lifeState = PlayerLifeState.Dead; s.lifeStateDeadline = 0; }
            return new() { playerId = s.sessionPlayerId.Value, unityPlayerId = verifiedOwner, position = s.position, rotation = s.rotation,
                health = s.health, infection = s.infection, lifeState = s.lifeState, equipped = s.equippedWeaponSlot,
                lifeStateDeadline = s.lifeStateDeadline,
                survivalInventoryVersion = s.survivalInventoryVersion, fragCount = s.fragCount,
                incendiaryCount = s.incendiaryCount, medkitCount = s.medkitCount, antidoteCount = s.antidoteCount,
                selectedThrowable = s.selectedThrowable,
                primary = s.primaryWeaponId, medicine = s.medicineCount, chapter = s.campaignChapter, first = CampaignWeaponSave.Capture(s.weaponSlot0), second = CampaignWeaponSave.Capture(s.weaponSlot1) };
        }
        public PlayerRuntimeSnapshot Restore(SessionPlayerId id)
        {
            var s = PlayerRuntimeSnapshot.CreateDefault(id, position, rotation);
            s.sceneName = new FixedString64Bytes("GameScene"); s.health = health; s.infection = infection;
            s.lifeState = lifeState; s.primaryWeaponId = primary; s.equippedWeaponSlot = equipped;
            s.weaponSlot0 = first.Restore(); s.weaponSlot1 = second.Restore(); s.medicineCount = medicine;
            s.campaignChapter = chapter;
            s.medkitCount = medicine;
            if (survivalInventoryVersion > 0)
            {
                s.fragCount = fragCount; s.incendiaryCount = incendiaryCount;
                s.medkitCount = medkitCount; s.antidoteCount = antidoteCount;
                s.selectedThrowable = selectedThrowable;
            }
            s.lifeStateDeadline = lifeStateDeadline;
            return s;
        }
    }

    [Serializable]
    public sealed class CampaignWeaponSave
    {
        public byte slot;
        public string definition;
        public int magazine;
        public int reserve;
        public static CampaignWeaponSave Capture(WeaponRuntimeSnapshot s) => new() { slot = s.slotIndex, definition = s.definitionId.ToString(), magazine = s.magazineAmmo, reserve = s.reserveAmmo };
        public WeaponRuntimeSnapshot Restore() => new() { slotIndex = slot, definitionId = new FixedString64Bytes(definition ?? ""), magazineAmmo = magazine, reserveAmmo = reserve, nextAllowedFireTime = -1, reloadAmmoCommitTime = -1, reloadCompleteTime = -1, equipCompleteTime = -1 };
    }

    /// <summary>Records that one operator already took the ammo from one supply.</summary>
    internal struct CampaignAmmoClaim : INetworkSerializable, IEquatable<CampaignAmmoClaim>
    {
        public ulong owner;
        public FixedString64Bytes supply;
        public bool Equals(CampaignAmmoClaim other) => owner == other.owner && supply.Equals(other.supply);
        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref owner);
            serializer.SerializeValue(ref supply);
        }
    }

    [Serializable]
    public sealed class CampaignCheckpoint
    {
        private const int CurrentVersion = 7;
        // Three chapters with up to 64 supply slots each in the reveal mask.
        private const int MaxClaimedSupplies = 3 * 64;
        public int version = CurrentVersion;
        public CampaignState state;
        public List<CampaignPlayerSave> players = new();
        public List<string> claimedSupplies = new();
        public bool labAmmoChosen;
        public string savedUtc;
        [NonSerialized] internal bool needsLegacyPlayerDefaults;

        internal CampaignPlayerSave FindPlayerByOwner(string verifiedOwner) => string.IsNullOrEmpty(verifiedOwner)
            ? null
            : players.Find(player => string.Equals(player.unityPlayerId, verifiedOwner, StringComparison.Ordinal));

        public static string SavePath
        {
            get
            {
                string directory=Application.persistentDataPath;
                return Path.Combine(directory,"cold-ledger-campaign-v1.json");
            }
        }

        public void Save(string path = null)
        {
            Validate();
            savedUtc = DateTime.UtcNow.ToString("O");
            WriteFile(path ?? SavePath, JsonUtility.ToJson(this, true));
        }

        // Snapshot Unity data on the main thread. Only immutable strings cross to the writer.
        internal System.Threading.Tasks.Task SaveAsync(string path)
        {
            Validate();
            savedUtc = DateTime.UtcNow.ToString("O");
            string json = JsonUtility.ToJson(this, true);
            return System.Threading.Tasks.Task.Run(() => WriteFile(path, json));
        }

        private static void WriteFile(string path, string json)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            File.WriteAllText(temp, json);
            // Replace is atomic on the local filesystem; keep one previous valid checkpoint.
            if (File.Exists(path)) File.Replace(temp, path, path + ".previous");
            else File.Move(temp, path);
        }
        public static void Retire(string path = null)
        {
            path ??= SavePath;
            foreach (string active in new[] { path + ".previous", path })
            {
                if (!File.Exists(active)) continue;
                string completed = active + ".completed";
                if (File.Exists(completed)) File.Replace(active, completed, null);
                else File.Move(active, completed);
            }
        }

        public static bool TryLoad(out CampaignCheckpoint checkpoint, out string error) => TryLoad(SavePath, out checkpoint, out error);
        public static bool TryLoad(string savePath, out CampaignCheckpoint checkpoint, out string error)
        {
            checkpoint = null; error = "";
            foreach (string path in new[] { savePath, savePath + ".previous" })
            {
                if (!File.Exists(path)) continue;
                try
                {
                    checkpoint = JsonUtility.FromJson<CampaignCheckpoint>(File.ReadAllText(path));
                    if (checkpoint == null) throw new InvalidDataException("Checkpoint file is empty.");
                    checkpoint.Migrate();
                    checkpoint.Validate();
                    error = "";
                    return true;
                }
                catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException or UnauthorizedAccessException)
                { error = e.Message; checkpoint = null; }
            }
            if (string.IsNullOrEmpty(error)) error = "No saved checkpoint found.";
            return false;
        }

        private void Migrate()
        {
            if (version is < 1 or > CurrentVersion || state == null || state.version is < 1 or > 3)
                throw new InvalidDataException("Unsupported checkpoint version.");
            if (version == 1) version = 2;
            if (version == 2)
            {
                state.lastFactoryBranch = CampaignFactoryBranch.None;
                if (state.chapter == CampaignChapter.Factory && !state.Has(CampaignObjectiveId.FactoryCase))
                { state.factoryTankDefeated = false; state.tankStage = CampaignTankStage.Dormant; }
                state.version = 2;
                version = 3;
            }
            if (version == 3)
            {
                // Branch schema v2 still allowed the old timeout-as-kill path.
                CampaignRules.ResetUnverifiedFactoryTank(state);
                state.version = 3;
                version = 4;
            }
            if (version == 4)
            {
                needsLegacyPlayerDefaults = true;
                if (players != null)
                    foreach (var player in players)
                        if (player != null) player.unityPlayerId = null;
                version = 5;
            }
            if (version == 5)
            {
                // Old JSON numbers widen without changing their field names. Pre-inventory saves
                // only stored medicine. Keep grenade defaults for those saves.
                if (players != null)
                    foreach (var p in players)
                        if (p != null && p.survivalInventoryVersion == 1) p.survivalInventoryVersion = 2;
                version = 6;
            }
            if (version == 6)
            {
                // Legacy claims already consumed the entire crate for this squad.
                if (players != null)
                    foreach (var p in players)
                        if (p != null) p.ammoClaims = new();
                labAmmoChosen = false;
                version = CurrentVersion;
            }
        }

        public void Validate()
        {
            if (version != CurrentVersion || state == null || state.version != 3 || players == null || players.Count is < 1 or > 4
                || !Enum.IsDefined(typeof(CampaignChapter), state.chapter) || state.phase != CampaignPhase.Exploring
                || !Enum.IsDefined(typeof(CampaignTankStage), state.tankStage)
                || !Enum.IsDefined(typeof(CampaignTankWaitReason), state.tankWaitReason)
                || !float.IsFinite(state.tankSpawnRemaining) || state.tankSpawnRemaining < 0
                || !Enum.IsDefined(typeof(CampaignFactoryBranch), state.lastFactoryBranch)
                || state.checkpoint < 0 || state.checkpoint > 5 || state.checkpoint / 2 != (int)state.chapter
                || claimedSupplies == null || claimedSupplies.Count > MaxClaimedSupplies)
                throw new InvalidDataException("Incompatible or incomplete checkpoint.");
            var ids = new HashSet<ulong>();
            var owners = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in players)
            {
                if (p == null || p.ammoClaims == null || p.ammoClaims.Count > MaxClaimedSupplies
                    || p.ammoClaims.Exists(id => string.IsNullOrWhiteSpace(id) || System.Text.Encoding.UTF8.GetByteCount(id) > 61)
                    || !ids.Add(p.playerId) || p.first == null || p.second == null
                    || (!string.IsNullOrEmpty(p.unityPlayerId) && (p.unityPlayerId.Length > 64
                        || string.IsNullOrWhiteSpace(p.unityPlayerId) || !owners.Add(p.unityPlayerId)))
                    || !float.IsFinite(p.health) || p.health < 0 || !float.IsFinite(p.infection)
                    || !Finite(p.position) || !Finite(new Vector3(p.rotation.x, p.rotation.y, p.rotation.z)) || !float.IsFinite(p.rotation.w)
                    || !Enum.IsDefined(typeof(PlayerLifeState), p.lifeState) || p.lifeState == PlayerLifeState.Downed
                    || p.fragCount < 0 || p.incendiaryCount < 0 || p.medkitCount < 0 || p.antidoteCount < 0
                    || (byte)p.selectedThrowable > 1 || p.survivalInventoryVersion > 2
                    || p.medicine < 0 || p.equipped > 1 || !ValidWeapon(p.first) || !ValidWeapon(p.second))
                    throw new InvalidDataException("Invalid player snapshot.");
            }
            foreach (string id in claimedSupplies)
                if (string.IsNullOrWhiteSpace(id) || System.Text.Encoding.UTF8.GetByteCount(id) > 61)
                    throw new InvalidDataException("Invalid supply ID.");
        }
        private static bool Finite(Vector3 p) => float.IsFinite(p.x) && float.IsFinite(p.y) && float.IsFinite(p.z);
        private static bool ValidWeapon(CampaignWeaponSave w) => w.magazine >= 0 && w.reserve >= 0
            && w.slot <= 1 && System.Text.Encoding.UTF8.GetByteCount(w.definition ?? "") <= 61;
    }
}
