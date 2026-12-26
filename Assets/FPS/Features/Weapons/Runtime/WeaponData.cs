using UnityEngine.Serialization;
using UnityEngine;

namespace FPS
{
    public enum FireMode { Single, Burst, Auto }

    public enum AmmoType { Pistol, Rifle, HeavyRifle, Sniper, Shell, Belt }

    public enum ReloadMode { Magazine, PerShell }

    [CreateAssetMenu(menuName = "FPS/WeaponData")]
    public class WeaponData : ScriptableObject
    {
        public string weaponName;
        public Sprite weaponIcon;

        [Header("Combat")]
        public float damage = 25f;
        public DamageType damageType = DamageType.Bullet;
        [Tooltip("A downed player can still fire this weapon (the sidearm). The server switches a downed player to it.")]
        public bool usableWhileDowned;
        public LayerMask hitMask = Physics.DefaultRaycastLayers;
        [Min(0.01f)] public float bulletSpeed = 200f;
        [FormerlySerializedAs("fireRate")]
        [SerializeField, Min(0.001f), Tooltip("Seconds between two shots.")] private float bakedFireInterval = 0.1f;
        [Min(0.01f)] public float bulletLiveTime = 5f;
        public FireMode fireMode = FireMode.Single;
        [Min(1)] public int projectileCount = 1;
        [Min(0f)] public float falloffStartDistance = 100f;
        [Min(0f)] public float falloffEndDistance = 100f;
        [Range(0f, 1f)] public float minimumDamageMultiplier = 1f;
        [Tooltip("Per-shot restarts suit recoil clips. Disable for continuous automatic weapon cycles such as Odin feed/ejection.")]
        public bool restartFireAnimationPerShot = true;
        [Min(0)]
        [Tooltip("First source-clip frame of the continuous Fire loop, as shown in Unity's Animation window.")]
        public int fireLoopStartFrame;
        [Min(0)]
        [Tooltip("Frame that rewinds continuous Fire back to Fire Loop Start Frame.")]
        public int fireLoopEndFrame;

        public float FireInterval => Mathf.Max(0.001f, bakedFireInterval);
        public float MaximumTravelDistance => Mathf.Max(0.01f, bulletSpeed) * Mathf.Max(0.01f, bulletLiveTime);

        public float EvaluateDamageMultiplier(float distance)
        {
            float clampedDistance = Mathf.Max(0f, distance);
            float maximumTravelDistance = MaximumTravelDistance;
            float start = Mathf.Clamp(falloffStartDistance, 0f, maximumTravelDistance);
            float end = Mathf.Clamp(falloffEndDistance, start, maximumTravelDistance);
            if (clampedDistance <= start || end <= start)
                return 1f;
            if (clampedDistance >= end)
                return Mathf.Clamp01(minimumDamageMultiplier);

            return Mathf.Lerp(1f, Mathf.Clamp01(minimumDamageMultiplier),
                Mathf.InverseLerp(start, end, clampedDistance));
        }

        public float EvaluateBaseDamage(float distance)
        {
            return Mathf.Max(0f, damage) * EvaluateDamageMultiplier(distance);
        }

        [Header("Ammo")]
        public AmmoType ammoType;
        public int magazineSize = 30;
        public int totalAmmo = 120;
        [Min(0), Tooltip("Reserve capacity. Zero uses the starting reserve (Total Ammo minus Magazine Size). Never lower than the starting reserve.")]
        public int maxReserveAmmo;
        public int ReserveCapacity => Mathf.Max(maxReserveAmmo, Mathf.Max(0, totalAmmo - Mathf.Max(0, magazineSize)));
        /// <summary>Pack size that fills a whole reserve; a 30 pack is 15% of the reserve of whatever weapon takes it.</summary>
        public const int FullReservePackSize = 200;
        public int PackRounds(int packSize) => packSize <= 0 ? 0 : Mathf.Max(1, Mathf.CeilToInt(ReserveCapacity * packSize / (float)FullReservePackSize));
        public string AmmoLabel => ammoType switch
        {
            AmmoType.Pistol => "Pistol",
            AmmoType.Rifle => "Rifle",
            AmmoType.HeavyRifle => "Heavy rifle",
            AmmoType.Sniper => "Sniper",
            AmmoType.Shell => "Shotgun",
            _ => "Machine gun"
        };
        /// <summary>The reserve after a swap to another weapon: the same share of its capacity, never more.</summary>
        public int ConvertReserve(int reserve, WeaponData from) => from == null || from == this || from.ReserveCapacity <= 0
            ? reserve : (int)((long)reserve * ReserveCapacity / from.ReserveCapacity);
        [Tooltip("Magazine fills at once; PerShell inserts one round and repeats Reload until full.")]
        public ReloadMode reloadMode = ReloadMode.Magazine;
        [Tooltip("Normalized start/end of the insert cycle in the third-person Reload clips. Authored separately from the first-person clip.")]
        public Vector2 thirdPersonReloadInsertRange = new Vector2(0.1f, 0.32f);

        [FormerlySerializedAs("reloadTime")]
        [SerializeField, Min(0f), Tooltip("Seconds the weapon is locked while reloading.")] private float bakedReloadDuration = 1.5f;
        [SerializeField, Min(0f), Tooltip("Magazine reload only: seconds until the new magazine counts. Match it to the frame where the magazine is seated.")] private float bakedReloadAmmoCommitDuration = 1.5f;
        [SerializeField, Min(0f), Tooltip("Per-shell reload only: seconds before the first insert.")] private float bakedPerShellOpeningDuration;
        [SerializeField, Min(0f), Tooltip("Per-shell reload only: seconds for each inserted round.")] private float bakedPerShellInterval = 0.25f;
        [SerializeField, Min(0f), Tooltip("Per-shell reload only: seconds after the last insert.")] private float bakedPerShellClosingDuration;

        public float ReloadDuration => Mathf.Max(0f, bakedReloadDuration);
        public float ReloadAmmoCommitDuration => Mathf.Clamp(
            bakedReloadAmmoCommitDuration, 0f, ReloadDuration);
        public float PerShellOpeningDuration => reloadMode == ReloadMode.PerShell
            ? Mathf.Max(0f, bakedPerShellOpeningDuration)
            : 0f;
        public float PerShellInterval => reloadMode == ReloadMode.PerShell
            ? Mathf.Max(0f, bakedPerShellInterval)
            : 0f;
        public float PerShellClosingDuration => reloadMode == ReloadMode.PerShell
            ? Mathf.Max(0f, bakedPerShellClosingDuration)
            : 0f;

        public int GetPerShellRoundsToLoad(int currentMagazineAmmo, int currentReserveAmmo)
        {
            if (reloadMode != ReloadMode.PerShell)
                return 0;

            int missingRounds = Mathf.Max(0, magazineSize - currentMagazineAmmo);
            return Mathf.Min(missingRounds, Mathf.Max(0, currentReserveAmmo));
        }

        [Header("First-Person Presentation")]
        [Tooltip("Animator layer name used by the shared first-person arms controller.")]
        public string firstPersonAnimatorLayer;
        [FormerlySerializedAs("equipTime")]
        [SerializeField, Min(0f), Tooltip("Seconds the weapon is locked while it is drawn.")] private float bakedEquipDuration = 0.75f;

        public float EquipDuration => Mathf.Max(0f, bakedEquipDuration);

        [Min(0f), Tooltip("Full Equip clip duration. Zero falls back to the gameplay equip lock.")]
        [SerializeField] private float equipAnimationDuration;
        [Min(0f), Tooltip("Full Reload clip duration, including one insert for per-shell weapons. Zero falls back to the gameplay reload lock.")]
        [SerializeField] private float reloadAnimationDuration;

        public float EquipAnimationDuration => equipAnimationDuration > 0f
            ? equipAnimationDuration : EquipDuration;
        public float ReloadAnimationDuration => reloadAnimationDuration > 0f
            ? reloadAnimationDuration : ReloadDuration;

        [Header("Aim / Scope")]
        public bool supportsAim;
        [Range(1f, 179f)] public float aimedWorldFov = 25f;
        [Min(0.01f)] public float aimTransitionDuration = 0.12f;
        [Range(0.01f, 1f)] public float aimedSensitivityMultiplier = 0.65f;
        [Tooltip("Show the full-screen sniper scope HUD when physical ADS finishes.")]
        public bool showScopeOverlay;
        [Tooltip("Transparent scope housing and reticle shown after physical ADS aligns with the camera.")]
        public Sprite scopeOverlaySprite;
        [Tooltip("Show a small HUD dot while aimed. Leave off for iron sights: the front post is the aim point.")]
        public bool showAdsReticle;
        [Tooltip("Lower the weapon immediately after a shot so the authored Fire/bolt animation remains visible.")]
        public bool exitAimAfterShot;

        private void OnValidate()
        {
            projectileCount = Mathf.Max(1, projectileCount);
            bulletSpeed = Mathf.Max(0.01f, bulletSpeed);
            bulletLiveTime = Mathf.Max(0.01f, bulletLiveTime);
            float maximumTravelDistance = MaximumTravelDistance;
            falloffStartDistance = Mathf.Clamp(falloffStartDistance, 0f, maximumTravelDistance);
            falloffEndDistance = Mathf.Clamp(falloffEndDistance, falloffStartDistance, maximumTravelDistance);
            minimumDamageMultiplier = Mathf.Clamp01(minimumDamageMultiplier);
            aimTransitionDuration = Mathf.Max(0.01f, aimTransitionDuration);
            aimedSensitivityMultiplier = Mathf.Clamp(aimedSensitivityMultiplier, 0.01f, 1f);
            maxConcurrentSurfaceImpacts = Mathf.Max(1, maxConcurrentSurfaceImpacts);
        }

        [Header("Assets")]
        public GameObject bulletPrefab;
        public RecoilPattern recoilPattern;

        [Header("Audio")]
        [Tooltip("Gunshot takes; distant takes are used by listeners far from the shooter.")]
        public SoundEvent fireSound;
        [Tooltip("Foley placed on the Equip animation (seconds into the clip at normal speed).")]
        public WeaponSoundCue[] equipCues = System.Array.Empty<WeaponSoundCue>();
        [Tooltip("Foley after each shot, such as a pump or bolt worked by the Fire animation (Bucky, Operator).")]
        public WeaponSoundCue[] fireCues = System.Array.Empty<WeaponSoundCue>();
        [Tooltip("Magazine reloads: foley placed on the Reload animation. Replaces the start/insert/end sounds when set.")]
        public WeaponSoundCue[] reloadCues = System.Array.Empty<WeaponSoundCue>();
        [Tooltip("Reload start: magazine out / action opened.")]
        public SoundEvent reloadStartSound;
        [Tooltip("Magazine in, or one shell pushed in for per-shell reloads.")]
        public SoundEvent reloadInsertSound;
        [Tooltip("Reload end: slide released / action closed.")]
        public SoundEvent reloadEndSound;
        [Tooltip("Trigger pulled on an empty magazine (owner only).")]
        public SoundEvent dryFireSound;

        [Header("Shot Feedback")]
        [Tooltip("Cosmetic world-surface impact containing particles and a temporary bullet-hole decal.")]
        public GameObject surfaceImpactPrefab;
        public SoundEvent surfaceImpactSound;
        [Min(1), Tooltip("Per weapon/client cap. Oldest cosmetic impacts are removed first.")]
        public int maxConcurrentSurfaceImpacts = 64;
    }

    /// <summary>One foley sound placed on a weapon animation: the clip starts this many seconds into it.</summary>
    [System.Serializable]
    public struct WeaponSoundCue
    {
        [Min(0f)] public float time;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume;
        [Tooltip("Play this insert cue for the local owner when the reload credits ammo.")]
        public bool atAmmoCommit;
    }
}
