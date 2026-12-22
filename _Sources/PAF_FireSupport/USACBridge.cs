using System;
using System.Collections.Generic;
using USAC;
using Verse;

namespace PAF_FireSupport
{
    internal static class USACBridge
    {
        private static List<Map> GetCandidateMaps()
        {
            var maps = new List<Map>();
            Map current = Find.CurrentMap;
            if (current != null)
            {
                maps.Add(current);
            }
            if (Find.Maps != null)
            {
                for (int i = 0; i < Find.Maps.Count; i++)
                {
                    Map m = Find.Maps[i];
                    if (m != null && m.IsPlayerHome && !maps.Contains(m))
                    {
                        maps.Add(m);
                    }
                }
            }
            return maps;
        }

        public static bool IsSystemLocked()
        {
            var debt = GameComponent_USACDebt.Instance;
            return debt != null && debt.IsSystemLocked;
        }

        public static int GetTotalBondsNearBeacons()
        {
            var debt = GameComponent_USACDebt.Instance;
            if (debt == null)
            {
                return 0;
            }

            int total = 0;
            var maps = GetCandidateMaps();
            for (int i = 0; i < maps.Count; i++)
            {
                total += debt.GetBondCountNearBeacons(maps[i]);
            }
            return total;
        }

        public static bool TryConsumeBondsNearBeacons(int count)
        {
            if (count <= 0)
            {
                return true;
            }

            var debt = GameComponent_USACDebt.Instance;
            if (debt == null || GetTotalBondsNearBeacons() < count)
            {
                return false;
            }

            int remaining = count;
            var maps = GetCandidateMaps();
            for (int i = 0; i < maps.Count && remaining > 0; i++)
            {
                int avail = debt.GetBondCountNearBeacons(maps[i]);
                if (avail > 0)
                {
                    int take = Math.Min(remaining, avail);
                    debt.ConsumeBondsNearBeacons(maps[i], take);
                    remaining -= take;
                }
            }
            return remaining <= 0;
        }
    }
}
