using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace USAC
{
    // 清点与收取通电信标范围内的合约物资
    public static class USACSupplyUtility
    {
        #region 物品
        public static int ThingCount(Map map, ThingDef def) => ThingsNearBeacons(map, def).Sum(t => t.stackCount);

        public static void TakeThings(Map map, ThingDef def, int count)
        {
            foreach (Thing thing in ThingsNearBeacons(map, def).ToList())
            {
                if (count <= 0) return;
                int take = Mathf.Min(count, thing.stackCount);
                thing.SplitOff(take).Destroy();
                count -= take;
            }
        }

        private static IEnumerable<Thing> ThingsNearBeacons(Map map, ThingDef def)
        {
            if (map == null || def == null) return Enumerable.Empty<Thing>();
            return TradeUtility.AllLaunchableThingsForTrade(map).Where(t => t.def == def);
        }
        #endregion

        #region 遗体
        public static int CorpseCount(Map map) => CorpsesNearBeacons(map).Count;

        // 优先收取价值最低的
        public static void TakeCorpses(Map map, int count)
        {
            foreach (Corpse corpse in CorpsesNearBeacons(map).OrderBy(Building_CorpseBag.CalculateCorpseValue).Take(count).ToList())
            {
                if (corpse.ParentHolder is Building_CorpseBag bag) TakeBag(bag, map);
                else corpse.Destroy();
            }
        }

        // 尸体袋与尸体库内仍新鲜的类人遗体
        private static List<Corpse> CorpsesNearBeacons(Map map)
        {
            var corpses = new List<Corpse>();
            if (map == null) return corpses;

            var seen = new HashSet<Thing>();
            foreach (Building_OrbitalTradeBeacon beacon in Building_OrbitalTradeBeacon.AllPowered(map))
            {
                foreach (IntVec3 cell in beacon.TradeableCells)
                {
                    foreach (Thing thing in cell.GetThingList(map))
                    {
                        if (thing.Faction != Faction.OfPlayer || thing.IsForbidden(Faction.OfPlayer)) continue;

                        if (thing is Building_CorpseBag bag && seen.Add(bag))
                        {
                            if (IsAccepted(bag.ContainedCorpse)) corpses.Add(bag.ContainedCorpse);
                        }
                        else if (thing is Building_USACCorpseStorage storage && seen.Add(storage))
                        {
                            corpses.AddRange(storage.GetStoredCorpses().Where(IsAccepted));
                        }
                    }
                }
            }
            return corpses;
        }

        private static bool IsAccepted(Corpse corpse)
        {
            return corpse?.InnerPawn?.RaceProps?.Humanlike == true && corpse.GetRotStage() == RotStage.Fresh;
        }

        // 连袋收走并放置蓝图，与交易结算一致
        private static void TakeBag(Building_CorpseBag bag, Map map)
        {
            IntVec3 position = bag.Position;
            Rot4 rotation = bag.Rotation;
            ThingDef def = bag.def;
            ThingDef stuff = bag.Stuff;

            bag.ContainedCorpse.Destroy();
            bag.Destroy();
            GenConstruct.PlaceBlueprintForBuild(def, position, map, rotation, Faction.OfPlayer, stuff);
        }
        #endregion
    }
}
