using RimWorld;
using Verse;

namespace USAC
{
    // 限期交付物品或新鲜遗体，在门户按「交付」扣除
    public class QuestPart_USACSupply : QuestPart_USACContract
    {
        public ThingDef thingDef;
        public bool needsCorpses;
        public int count;

        // 交付方式说明
        public string HowTo => (needsCorpses ? "USAC.Contract.Supply.HowToCorpses" : "USAC.Contract.Supply.HowTo").Translate();

        public override string DescriptionPart => State == QuestPartState.Enabled ? HowTo : null;

        public int CountAvailable(Map map)
        {
            return needsCorpses ? USACSupplyUtility.CorpseCount(map) : USACSupplyUtility.ThingCount(map, thingDef);
        }

        public bool TryDeliver(Map map)
        {
            if (State != QuestPartState.Enabled || map == null || CountAvailable(map) < count) return false;

            if (needsCorpses) USACSupplyUtility.TakeCorpses(map, count);
            else USACSupplyUtility.TakeThings(map, thingDef, count);

            Fulfil();
            return true;
        }

        protected override void TimeUp() => Fail("USAC.Contract.Failed.Deadline");

        protected override void ContractTick()
        {
            // 物品来源模组被移除
            if (!needsCorpses && thingDef == null) Fail("USAC.Contract.Failed.Unavailable");
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Defs.Look(ref thingDef, "thingDef");
            Scribe_Values.Look(ref needsCorpses, "needsCorpses");
            Scribe_Values.Look(ref count, "count");
        }
    }
}
