using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace FPS.Tests
{
    public sealed partial class BalanceBatch1Tests
    {
        [Test]
        public void OwnerAmmoBeforeWeaponStarts_KeepsLatestStateForThatWeapon()
        {
            var player = new GameObject("Owner");
            var odin = new GameObject("Odin");
            try
            {
                odin.transform.SetParent(player.transform);
                odin.SetActive(false);
                var manager = player.AddComponent<WeaponManager>();
                var weapon = odin.AddComponent<Weapon>();
                manager.AddWeapon(odin);

                manager.ApplyAuthoritativeWeaponState(new WeaponOwnerState { magazineAmmo = 100, reserveAmmo = 25 });
                manager.ApplyAuthoritativeWeaponState(new WeaponOwnerState { magazineAmmo = 100, reserveAmmo = 0 });

                var pendingAmmo = typeof(WeaponStateReceiver).GetField("ammoBeforeWeaponStart",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(pendingAmmo.GetValue(manager.Receiver), Is.EqualTo((
                    weapon, new WeaponOwnerState { magazineAmmo = 100, reserveAmmo = 0 })));
                Assert.That(weapon.CurrentAmmo, Is.EqualTo(100));
                Assert.That(weapon.ReservedAmmo, Is.Zero);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(player);
            }
        }

        [TestCase(74, 30, 104)]
        [TestCase(75, 24, 99)]
        [TestCase(12000, 30, 12030)]
        [TestCase(int.MaxValue, 30, int.MaxValue)]
        public void PrimaryCrate_AddsAuthoredPackWithoutRefillThreshold(int before, int pack, int expected)
        {
            var primary = new WeaponServerState();
            primary.Restore(new WeaponRuntimeSnapshot { magazineAmmo = 19, reserveAmmo = before }, 1);
            Assert.That(primary.AddReserveAmmo(pack), Is.EqualTo(expected > before));
            Assert.That(primary.ReserveAmmo, Is.EqualTo(expected));
            Assert.That(primary.MagazineAmmo, Is.EqualTo(19));
        }

        [Test]
        public void ReusablePickup_AcceptsNewRequestsAndReplaysDuplicates()
        {
            var service = new PickupTransactionService(maxRequestsPerSecond: 2);
            // The reusable transaction entry point is internal to FPS.
            MethodInfo execute = typeof(PickupTransactionService).GetMethod(
                nameof(PickupTransactionService.Execute), BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(execute, Is.Not.Null);

            int applied = 0;
            Func<(PickupResultCode, bool)> useRack = () =>
            {
                applied++;
                return (PickupResultCode.Accepted, true);
            };

            PickupResultCode Use(ulong client, uint sequence)
            {
                var result = (PickupTransactionResult)execute.Invoke(service,
                    new object[] { client, sequence, 42UL, 0.0, useRack });
                return result.Code;
            }

            Assert.That(Use(1, 1), Is.EqualTo(PickupResultCode.Accepted));
            Assert.That(Use(2, 1), Is.EqualTo(PickupResultCode.Accepted));
            Assert.That(Use(1, 2), Is.EqualTo(PickupResultCode.Accepted));
            Assert.That(Use(1, 1), Is.EqualTo(PickupResultCode.Accepted));
            Assert.That(applied, Is.EqualTo(3));
            Assert.That(service.IsClaimed(42), Is.False);
        }
    }
}
