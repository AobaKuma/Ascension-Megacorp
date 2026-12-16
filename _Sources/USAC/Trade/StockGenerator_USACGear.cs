using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace USAC
{
    // USAC 装备库存生成器
    // 先抽种类再按种类批量进货，countRange 为每种的数量
    public class StockGenerator_USACGear : StockGenerator
    {
        #region 字段

        // 决定收购与出售范围的标签
        [NoTranslate]
        public string tradeTag;

        // 仅限制进货，不影响收购
        [NoTranslate]
        public string onlyTag;

        [NoTranslate]
        public string excludeTag;

        // 每次进货的种类数量
        public IntRange kindCountRange = IntRange.One;

        // 进货可用材质，留空则沿用原版随机
        public List<ThingDef> allowedStuffs;

        #endregion

        #region 公共方法

        public override IEnumerable<Thing> GenerateThings(PlanetTile forTile, Faction faction = null)
        {
            var kinds = DefDatabase<ThingDef>.AllDefsListForReading
                .Where(CanStock)
                .InRandomOrder()
                .Take(kindCountRange.RandomInRange)
                .ToList();

            foreach (ThingDef def in kinds)
            {
                // 同款同材质，方便成批采购
                ThingDef stuff = PickStuff(def);
                int remaining = RandomCountOf(def);
                while (remaining > 0)
                {
                    Thing thing = ThingMaker.MakeThing(def, stuff);
                    thing.stackCount = Mathf.Min(remaining, Mathf.Max(1, def.stackLimit));
                    remaining -= thing.stackCount;
                    yield return thing;
                }
            }
        }

        public override bool HandlesThingDef(ThingDef thingDef)
        {
            return thingDef.tradeability != Tradeability.None
                && thingDef.techLevel <= maxTechLevelBuy
                && thingDef.tradeTags.NotNullAndContains(tradeTag);
        }

        public override IEnumerable<string> ConfigErrors(TraderKindDef parentDef)
        {
            foreach (string error in base.ConfigErrors(parentDef))
                yield return error;
            if (tradeTag.NullOrEmpty())
                yield return "StockGenerator_USACGear 缺少 tradeTag";
        }

        #endregion

        #region 私有方法

        private bool CanStock(ThingDef def)
        {
            return HandlesThingDef(def)
                && def.tradeability.TraderCanSell()
                && def.techLevel <= maxTechLevelGenerate
                && (onlyTag.NullOrEmpty() || def.tradeTags.Contains(onlyTag))
                && (excludeTag.NullOrEmpty() || !def.tradeTags.Contains(excludeTag));
        }

        private ThingDef PickStuff(ThingDef def)
        {
            if (!def.MadeFromStuff) return null;

            if (allowedStuffs != null
                && allowedStuffs.Where(s => s.IsStuff && s.stuffProps.CanMake(def)).TryRandomElement(out ThingDef stuff))
                return stuff;

            return GenStuff.RandomStuffByCommonalityFor(def);
        }

        #endregion
    }
}
