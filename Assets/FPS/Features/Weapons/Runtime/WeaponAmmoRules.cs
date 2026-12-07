using System;

namespace FPS
{
    public static class WeaponAmmoRules
    {
        public static void CarryOver(
            int oldMagazine, int oldReserve, int oldMagazineSize, int oldReserveCapacity,
            int newMagazineSize, int newReserveCapacity, out int newMagazine, out int newReserve)
        {
            newMagazine = 0;
            newReserve = 0;
            if (oldMagazine < 0 || oldReserve < 0 || oldMagazineSize < 0 || oldReserveCapacity < 0
                || newMagazineSize < 0 || newReserveCapacity < 0)
                return;

            long oldTotal = (long)oldMagazineSize + oldReserveCapacity;
            long newTotal = (long)newMagazineSize + newReserveCapacity;
            if (oldTotal == 0 || newTotal == 0 || oldTotal > int.MaxValue || newTotal > int.MaxValue)
                return;

            long rounds = Math.Min((long)oldMagazine + oldReserve, oldTotal);
            // Integer division rounds down so the carried fraction cannot rise.
            int carried = (int)(rounds * newTotal / oldTotal);
            newMagazine = Math.Min(newMagazineSize, carried);
            newReserve = carried - newMagazine;
        }
    }
}
