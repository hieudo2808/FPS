using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace FPS.Tests
{
    public sealed partial class BalanceBatch1Tests
    {
        [Test]
        public void CarryOver_HalfVandalToOdin_Gives100Of200()
        {
            WeaponAmmoRules.CarryOver(25, 25, 25, 75, 100, 100, out int magazine, out int reserve);

            Assert.That(magazine, Is.EqualTo(100));
            Assert.That(reserve, Is.Zero);
        }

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

                var pendingAmmo = typeof(WeaponManager).GetField("ammoBeforeWeaponStart",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.That(pendingAmmo.GetValue(manager), Is.EqualTo((
                    weapon, new WeaponOwnerState { magazineAmmo = 100, reserveAmmo = 0 })));
                Assert.That(weapon.CurrentAmmo, Is.EqualTo(100));
                Assert.That(weapon.ReservedAmmo, Is.Zero);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(player);
            }
        }

        [Test]
        public void CarryOver_FullLoadIsFullLoad()
        {
            var capacities = new (int Magazine, int Reserve)[]
            {
                (25, 75), (5, 15), (100, 100), (5, 25), (15, 45)
            };
            foreach (var from in capacities)
            {
                foreach (var to in capacities)
                {
                    WeaponAmmoRules.CarryOver(from.Magazine, from.Reserve, from.Magazine, from.Reserve,
                        to.Magazine, to.Reserve, out int magazine, out int reserve);

                    Assert.That(magazine, Is.EqualTo(to.Magazine), $"{from} to {to}");
                    Assert.That(reserve, Is.EqualTo(to.Reserve), $"{from} to {to}");
                }
            }
        }

        [Test]
        public void CarryOver_SwapLoopNeverRises()
        {
            for (int rounds = 0; rounds <= 100; rounds++)
            {
                int magazine = Math.Min(25, rounds);
                int reserve = rounds - magazine;

                WeaponAmmoRules.CarryOver(magazine, reserve, 25, 75, 5, 25, out int buckyMag, out int buckyReserve);
                WeaponAmmoRules.CarryOver(buckyMag, buckyReserve, 5, 25, 25, 75, out int finalMag, out int finalReserve);
                Assert.That(finalMag + finalReserve, Is.LessThanOrEqualTo(rounds), $"Bucky loop from {rounds}");

                WeaponAmmoRules.CarryOver(magazine, reserve, 25, 75, 5, 15, out int operatorMag, out int operatorReserve);
                WeaponAmmoRules.CarryOver(operatorMag, operatorReserve, 5, 15, 100, 100, out int odinMag, out int odinReserve);
                WeaponAmmoRules.CarryOver(odinMag, odinReserve, 100, 100, 25, 75, out finalMag, out finalReserve);
                Assert.That(finalMag + finalReserve, Is.LessThanOrEqualTo(rounds), $"Operator and Odin loop from {rounds}");
            }
        }

        [Test]
        public void CarryOver_EmptyStaysEmpty()
        {
            WeaponAmmoRules.CarryOver(0, 0, 25, 75, 100, 100, out int magazine, out int reserve);

            Assert.That(magazine, Is.Zero);
            Assert.That(reserve, Is.Zero);
        }

        [TestCase(-1, 25, 25, 75, 100, 100)]
        [TestCase(25, -1, 25, 75, 100, 100)]
        [TestCase(25, 25, -1, 75, 100, 100)]
        [TestCase(25, 25, 25, -1, 100, 100)]
        [TestCase(25, 25, 25, 75, -1, 100)]
        [TestCase(25, 25, 25, 75, 100, -1)]
        [TestCase(25, 25, 0, 0, 100, 100)]
        [TestCase(25, 25, 25, 75, 0, 0)]
        public void CarryOver_InvalidInputsGiveZero(
            int oldMagazine, int oldReserve, int oldMagazineSize, int oldReserveCapacity,
            int newMagazineSize, int newReserveCapacity)
        {
            WeaponAmmoRules.CarryOver(oldMagazine, oldReserve, oldMagazineSize, oldReserveCapacity,
                newMagazineSize, newReserveCapacity, out int magazine, out int reserve);

            Assert.That(magazine, Is.Zero);
            Assert.That(reserve, Is.Zero);
        }

        [Test]
        public void CarryOver_ClampsOverfullLoad()
        {
            WeaponAmmoRules.CarryOver(int.MaxValue, int.MaxValue, 25, 75, 5, 15, out int magazine, out int reserve);

            Assert.That(magazine, Is.EqualTo(5));
            Assert.That(reserve, Is.EqualTo(15));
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
