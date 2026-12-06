using System;

namespace Core.Rewards
{
    public static class CorruptionTierCalculator
    {
        public static int GetTier(double corruptionValue)
        {
            var clampedFloor = Math.Max(0, corruptionValue);
            if (clampedFloor <= 32)
            {
                return 0;
            }
            if (clampedFloor <= 65)
            {
                return 1;
            }
            if (clampedFloor <= 99)
            {
                return 2;
            }
            if (clampedFloor <= 199)
            {
                return 3;
            }
            return 4;
        }
    }
}