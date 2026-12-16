using System;
using System.Collections.Generic;
using RimWorld;
using Verse;

namespace USAC
{
    // 债券操作工具类
    public static class DebtBondOperations
    {
        #region 债券操作
        // 获取信标附近的债券数量
        public static int GetBondCountNearBeacons(Map map)
        {
            if (map == null) return 0;
            int count = 0;
            foreach (Thing bond in BondsNearPoweredBeacons(map))
                count += bond.stackCount;
            return count;
        }

        // 消耗信标附近的债券
        public static void ConsumeBondsNearBeacons(Map map, int count)
        {
            int remaining = count;
            foreach (Thing bond in BondsNearPoweredBeacons(map))
            {
                if (remaining <= 0) return;
                int take = Math.Min(remaining, bond.stackCount);
                bond.SplitOff(take).Destroy();
                remaining -= take;
            }
        }

        // 与交易界面一致：只算通电信标，重叠范围不重复
        private static HashSet<Thing> BondsNearPoweredBeacons(Map map)
        {
            var bonds = new HashSet<Thing>();
            foreach (var beacon in Building_OrbitalTradeBeacon.AllPowered(map))
            {
                foreach (IntVec3 c in beacon.TradeableCells)
                {
                    var bond = c.GetFirstThing(map, USAC_DefOf.USAC_Bond);
                    if (bond != null) bonds.Add(bond);
                }
            }
            return bonds;
        }

        // 获取地图上所有债券数量
        public static int GetBondCountOnMap(Map map)
        {
            if (map == null) return 0;
            var bonds = map.listerThings.ThingsOfDef(USAC_DefOf.USAC_Bond);
            int count = 0;
            for (int i = 0; i < bonds.Count; i++)
                count += bonds[i].stackCount;
            return count;
        }

        // 消耗地图上的债券
        public static void ConsumeBonds(Map map, int count)
        {
            int remaining = count;
            var bonds = map.listerThings.ThingsOfDef(USAC_DefOf.USAC_Bond);
            for (int i = bonds.Count - 1; i >= 0 && remaining > 0; i--)
            {
                var b = bonds[i];
                int take = Math.Min(remaining, b.stackCount);
                b.SplitOff(take).Destroy();
                remaining -= take;
            }
        }
        #endregion
    }
}
