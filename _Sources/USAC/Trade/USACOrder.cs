using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace USAC
{
    // 订单规格与计价
    public struct USACOrderSpec
    {
        public const float BondValue = 1000f;
        public const int MasterworkGoodwill = 75;
        public const float RushCostFactor = 1.25f;

        private const float BaseLeadDays = 2f;
        private const float ValuePerExtraDay = 5000f;
        private const float MaxLeadDays = 10f;

        public static readonly QualityCategory[] Qualities =
        {
            QualityCategory.Good, QualityCategory.Excellent, QualityCategory.Masterwork
        };

        public ThingDef thingDef;
        public ThingDef stuff;
        public QualityCategory quality;
        public int count;
        public bool rush;

        public bool HasQuality => thingDef.HasComp(typeof(CompQuality));

        public float UnitPrice
        {
            get
            {
                QualityCategory q = HasQuality ? quality : QualityCategory.Normal;
                float value = StatDefOf.MarketValue.Worker.GetValue(StatRequest.For(thingDef, stuff, q));
                return value * CustomFactor(HasQuality ? quality : QualityCategory.Good);
            }
        }

        // 交期按不含加急费的总价计算
        private float BasePrice => UnitPrice * count;

        public float TotalPrice => BasePrice * (rush ? RushCostFactor : 1f);

        // 不找零，进位到整张
        public int BondCost => Mathf.Max(1, Mathf.CeilToInt(TotalPrice / BondValue - 0.0001f));

        public int LeadTicks
        {
            get
            {
                float days = Mathf.Min(MaxLeadDays, BaseLeadDays + Mathf.Floor(BasePrice / ValuePerExtraDay));
                return Mathf.RoundToInt(days * GenDate.TicksPerDay * (rush ? 0.5f : 1f) * GoodwillPerks.LeadTimeFactor);
            }
        }

        public string Label => USACOrder.MakeLabel(thingDef, stuff, HasQuality, quality, count);

        // 订制加成
        private static float CustomFactor(QualityCategory q)
        {
            if (q >= QualityCategory.Masterwork) return 2.2f;
            return q >= QualityCategory.Excellent ? 1.6f : 1.3f;
        }
    }

    // 已付款的订单
    // 只保存规格，到期才生成物品；Def 以名称保存，来源模组被移除时才能退款
    public class USACOrder : IExposable
    {
        #region 字段
        private const int ThingsPerPod = 10;

        public string thingDefName;
        public string stuffDefName;
        // 下单时的名称，Def 消失后仍可显示
        public string label;
        public bool hasQuality;
        public QualityCategory quality = QualityCategory.Good;
        public int count;
        public int bondsPaid;
        public int dueTick;
        public int mapId = -1;
        public bool rush;
        public bool heldNotified;
        #endregion

        #region 属性
        public int TicksLeft => dueTick - Find.TickManager.TicksGame;

        // 取消退还八成，不足一张舍去
        public int CancelRefund => bondsPaid * 80 / 100;

        public string Label => TryResolve(out ThingDef def, out ThingDef stuff)
            ? MakeLabel(def, stuff, hasQuality, quality, count)
            : label;
        #endregion

        #region 公共方法
        public USACOrder() { }

        public USACOrder(USACOrderSpec spec, Map map)
        {
            thingDefName = spec.thingDef.defName;
            stuffDefName = spec.stuff?.defName;
            label = spec.Label;
            hasQuality = spec.HasQuality;
            quality = spec.quality;
            count = spec.count;
            bondsPaid = spec.BondCost;
            dueTick = Find.TickManager.TicksGame + spec.LeadTicks;
            mapId = map.uniqueID;
            rush = spec.rush;
        }

        public bool TryResolve(out ThingDef def, out ThingDef stuff)
        {
            def = DefDatabase<ThingDef>.GetNamedSilentFail(thingDefName ?? "");
            stuff = stuffDefName.NullOrEmpty() ? null : DefDatabase<ThingDef>.GetNamedSilentFail(stuffDefName);
            return def != null && (stuffDefName.NullOrEmpty() || stuff != null);
        }

        // 下单地图不在时改送其他家园
        public Map DestinationMap()
        {
            int id = mapId;
            return Find.Maps.FirstOrDefault(m => m.uniqueID == id && m.IsPlayerHome) ?? Find.AnyPlayerHomeMap;
        }

        // 生成货物并投放，返回落点
        public IntVec3 Deliver(Map map, ThingDef def, ThingDef stuff)
        {
            var things = new List<Thing>();
            // 模组更新后材质需求可能改变
            ThingDef useStuff = def.MadeFromStuff ? stuff ?? GenStuff.DefaultStuffFor(def) : null;
            for (int remaining = count; remaining > 0;)
            {
                Thing thing = ThingMaker.MakeThing(def, useStuff);
                thing.stackCount = Mathf.Min(remaining, Mathf.Max(1, def.stackLimit));
                remaining -= thing.stackCount;
                if (hasQuality)
                    thing.TryGetComp<CompQuality>()?.SetQuality(quality, ArtGenerationContext.Outsider);
                things.Add(thing);
            }
            return DropThings(map, things);
        }

        public static IntVec3 DropBonds(Map map, int bonds)
        {
            var things = new List<Thing>();
            while (bonds > 0)
            {
                Thing bond = ThingMaker.MakeThing(USAC_DefOf.USAC_Bond);
                bond.stackCount = Mathf.Min(bonds, bond.def.stackLimit);
                bonds -= bond.stackCount;
                things.Add(bond);
            }
            return DropThings(map, things);
        }

        public static string MakeLabel(ThingDef def, ThingDef stuff, bool hasQuality, QualityCategory quality, int count)
        {
            string name = GenLabel.ThingLabel(def, stuff).CapitalizeFirst();
            if (hasQuality) name += $" ({quality.GetLabel()})";
            return $"{name} x{count}";
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref thingDefName, "thingDef");
            Scribe_Values.Look(ref stuffDefName, "stuff");
            Scribe_Values.Look(ref label, "label");
            Scribe_Values.Look(ref hasQuality, "hasQuality");
            Scribe_Values.Look(ref quality, "quality", QualityCategory.Good);
            Scribe_Values.Look(ref count, "count");
            Scribe_Values.Look(ref bondsPaid, "bondsPaid");
            Scribe_Values.Look(ref dueTick, "dueTick");
            Scribe_Values.Look(ref mapId, "mapId", -1);
            Scribe_Values.Look(ref rush, "rush");
            Scribe_Values.Look(ref heldNotified, "heldNotified");
        }
        #endregion

        #region 私有方法
        private static IntVec3 DropThings(Map map, List<Thing> things)
        {
            IntVec3 spot = DropCellFinder.TradeDropSpot(map);
            var pods = new List<List<Thing>>();
            for (int i = 0; i < things.Count; i += ThingsPerPod)
                pods.Add(things.Skip(i).Take(ThingsPerPod).ToList());
            DropPodUtility.DropThingGroupsNear(spot, map, pods, canRoofPunch: false, forbid: false, allowFogged: false);
            return spot;
        }
        #endregion
    }
}
