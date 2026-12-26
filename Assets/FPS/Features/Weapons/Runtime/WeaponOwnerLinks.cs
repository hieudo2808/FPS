using UnityEngine;

namespace FPS
{
    /// <summary>The components of the player holding a weapon, resolved from the weapon's parents.</summary>
    public sealed class WeaponOwnerLinks
    {
        private readonly Component weapon;
        private WeaponManager manager;
        private PlayerHealth health;
        private SurvivalInventory inventory;

        public WeaponOwnerLinks(Component weapon) => this.weapon = weapon;

        public WeaponFireHandler FireHandler { get; private set; }
        public RecoilController Recoil { get; private set; }
        public PlayerInfectionController Infection { get; private set; }
        public MouseMovement Mouse { get; private set; }
        public Camera WorldCamera { get; private set; }
        public Camera WeaponCamera { get; private set; }

        public WeaponManager Manager
        {
            get
            {
                if (manager == null) manager = weapon.GetComponentInParent<WeaponManager>();
                return manager;
            }
        }

        public WeaponAudio Audio => Manager != null ? Manager.Audio : null;

        public double PresentationTime =>
            GameplayClock.Now(FireHandler != null ? FireHandler.NetworkManager : null);

        public void BindWorldCamera(Camera camera) => WorldCamera = camera;

        public void Refresh()
        {
            Recoil = weapon.GetComponentInParent<RecoilController>();
            FireHandler = weapon.GetComponentInParent<WeaponFireHandler>();
            manager = weapon.GetComponentInParent<WeaponManager>();
            health = weapon.GetComponentInParent<PlayerHealth>();
            inventory = weapon.GetComponentInParent<SurvivalInventory>();
            Infection = weapon.GetComponentInParent<PlayerInfectionController>();
            Mouse = weapon.GetComponentInParent<MouseMovement>();
            if (WorldCamera == null)
                WorldCamera = Mouse != null ? Mouse.BodyCam : null;
            WeaponCamera = Mouse != null ? Mouse.WeaponCam : null;
        }

        public bool CanUseWeapon(WeaponData data)
        {
            if (health == null)
                health = weapon.GetComponentInParent<PlayerHealth>();
            if (inventory == null)
                inventory = weapon.GetComponentInParent<SurvivalInventory>();
            return health != null && health.CanUseWeapon(data)
                && (inventory == null || !inventory.BlocksWeapon);
        }

        public Camera ResolveActiveWorldCamera()
        {
            if (WorldCamera != null && WorldCamera.isActiveAndEnabled)
                return WorldCamera;

            if (Mouse == null)
                Mouse = weapon.GetComponentInParent<MouseMovement>();
            WorldCamera = Mouse != null ? Mouse.BodyCam : null;
            return WorldCamera != null && WorldCamera.isActiveAndEnabled ? WorldCamera : null;
        }
    }
}
