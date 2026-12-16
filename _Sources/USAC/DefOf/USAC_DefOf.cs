using RimWorld;
using Verse;

namespace USAC
{
    [DefOf]
    public static class USAC_DefOf
    {
        // 引用机兵空投定义
        public static ThingDef USAC_MechIncoming;

        // 引用信用债券定义
        public static ThingDef USAC_Bond;

        // 轨道夹具定义
        public static ThingDef USAC_GripperIncoming;
        
        // 轨道运输夹定义
        public static ThingDef USAC_TransportIncoming;

        // 破拆钻地弹定义
        public static ThingDef USAC_DrillShellProjectile;

        // 引用视觉特效定义
        public static FleckDef USAC_WastewaterDroplet;

        // 引用工作作业定义
        public static JobDef USAC_UseItemOnTarget;

        // 引用火箭排雷索定义
        public static ThingDef USAC_MICLIC_Segment;

        public static JobDef USAC_WaitDetonate;

        // 引用打开物资箱作业定义
        public static JobDef USAC_OpenCrate;

        // 引用重型采矿机定义
        public static ThingDef USAC_HeavyMiningRig;

        // 引用机兵整备作业定义
        public static JobDef USAC_ResupplyMech;

        // 引用机兵等待整备定义
        public static JobDef USAC_WaitForResupply;

        // 引用临时机械链接触发定义
        public static HediffDef USAC_TempMechlinkTrigger;

        // 引用轨道商船种类定义
        public static TraderKindDef USAC_Trader_Orbital;

        public static SitePartDef USAC_CommercialOutpost;
        public static SitePartDef USAC_ArtilleryPosition;
        public static SitePartDef USAC_Airbase;
        public static WorldObjectDef USAC_DebtSite;

        static USAC_DefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(USAC_DefOf));
        }
    }
}
