using Unity.Netcode;
using UnityEngine;

namespace FPS
{
    [DefaultExecutionOrder(-90)]
    public class WeaponInputHandler : NetworkBehaviour
    {
        private WeaponManager _weaponManager;
        private WeaponManager weaponManager => _weaponManager != null ? _weaponManager : (_weaponManager = GetComponent<WeaponManager>());
        private PlayerHealth playerHealth;
        private SurvivalInventory survivalInventory;
        private MouseMovement mouseMovement;
        private InputManager grenadeInput;
        private bool throwQueued;

        internal static Vector3 GrenadeAimDirection(MouseMovement look, Transform player)
            => look != null ? look.AimDirection : player.forward;

        private void Update()
        {
            if (!IsOwner || !IsSpawned || NetworkManager == null || !NetworkManager.IsListening) return;
            var input = InputManager.Instance;
            if (input == null || weaponManager == null || !weaponManager.IsSpawned) return;
            playerHealth ??= GetComponent<PlayerHealth>();
            survivalInventory ??= GetComponent<SurvivalInventory>();

            if (survivalInventory != null)
            {
                grenadeInput = input;
                input.UpdateGrenadeInputRelease();
                survivalInventory.UpdateGrenadeAimOwner();
                bool wasAiming = survivalInventory.IsGrenadeAiming;
                // A click while the grenade is still coming up throws it as soon as it is in the hand.
                throwQueued = wasAiming && (throwQueued || input.GetGrenadeConfirmDown());
                if (input.GetCycleGrenadeInputDown()) survivalInventory.CycleThrowable();
                if (input.GetGrenadeInputDown()) survivalInventory.SetGrenadeAim(!wasAiming);
                else if (wasAiming)
                {
                    if (input.GetGrenadeCancelDown()) survivalInventory.SetGrenadeAim(false);
                    else if (throwQueued && survivalInventory.IsGrenadeRaised)
                    {
                        mouseMovement ??= GetComponent<MouseMovement>();
                        survivalInventory.RequestThrow(GrenadeAimDirection(mouseMovement, transform));
                    }
                }
                input.SetGrenadeCombatInput(survivalInventory.OwnsGrenadeCombatInput);
                if (wasAiming || survivalInventory.OwnsGrenadeCombatInput) return;
                if (input.GetMedkitInputDown()) survivalInventory.RequestUse(ConsumableKind.Medkit);
                else if (input.GetAntidoteInputDown()) survivalInventory.RequestUse(ConsumableKind.Antidote);
            }
            if (playerHealth == null || !playerHealth.CanUseCombat || survivalInventory?.IsBusy == true) return;
            if (InputManager.Instance.GetWeapon1InputDown()) weaponManager.RequestEquipWeaponServerRpc(0);
            else if (InputManager.Instance.GetWeapon2InputDown()) weaponManager.RequestEquipWeaponServerRpc(1);
            else if (InputManager.Instance.GetInspectInputDown()) weaponManager.TryInspectCurrentWeapon();
        }

        private void OnDisable()
        {
            if (IsOwner) survivalInventory?.SetGrenadeAim(false);
            grenadeInput?.SetGrenadeCombatInput(false);
            grenadeInput = null;
        }

        public override void OnNetworkDespawn() => OnDisable();
    }
}
