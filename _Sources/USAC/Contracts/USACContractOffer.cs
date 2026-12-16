using RimWorld;
using Verse;

namespace USAC
{
    // 合约页上一份尚未接下的合约，只存条件，接下时才建立任务
    public class USACContractOffer : IExposable
    {
        public QuestScriptDef quest;
        public float points;
        public int goodwill;
        public int bonds;
        public int days;

        // 供应合约的物品与数量，遗体供应只用数量
        public ThingDef thingDef;
        public int count;

        // 来源模组被移除时失效
        public bool IsValid => Contract != null && Contract.Worker.IsValid(this);

        public ModExtension_USACContract Contract => quest?.GetModExtension<ModExtension_USACContract>();

        public void ExposeData()
        {
            Scribe_Defs.Look(ref quest, "quest");
            Scribe_Values.Look(ref points, "points");
            Scribe_Values.Look(ref goodwill, "goodwill");
            Scribe_Values.Look(ref bonds, "bonds");
            Scribe_Values.Look(ref days, "days");
            Scribe_Defs.Look(ref thingDef, "thingDef");
            Scribe_Values.Look(ref count, "count");
        }
    }
}
