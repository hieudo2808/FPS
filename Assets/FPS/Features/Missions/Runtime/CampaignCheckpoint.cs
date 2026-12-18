using System;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using UnityEngine;

namespace FPS
{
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
        public static CampaignPlayerSave Capture(PlayerHealth p)
        {
            return Capture(p.CaptureRuntimeSnapshot());
        }
        public static CampaignPlayerSave Capture(PlayerRuntimeSnapshot s) => Capture(s, null);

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
