using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
using System;

namespace USAC
{
    // 限制派系好感度变动
    // 拦截好感度增益逻辑
    [HarmonyPatch(typeof(Faction), "TryAffectGoodwillWith", new Type[] {
        typeof(Faction), typeof(int), typeof(bool), typeof(bool), typeof(HistoryEventDef), typeof(GlobalTargetInfo?)
    })]
    public static class Patch_Faction_TryAffectGoodwillWith
    {
        [HarmonyPrefix]
        public static void Prefix(Faction __instance, Faction other, ref int goodwillChange, HistoryEventDef reason, out int? __state)
        {
            // 识别项目关联派系
            bool isUSAC = IsUSACFaction(__instance) || IsUSACFaction(other);

            // 记录变动前好感，供后置比较
            __state = isUSAC && Current.ProgramState == ProgramState.Playing && (__instance.IsPlayer || (other?.IsPlayer ?? false))
                ? __instance.GoodwillWith(other)
                : (int?)null;

            // 校验增量涉及派系
            if (goodwillChange <= 0) return;

            if (isUSAC)
            {
                // 过滤任务
                if (reason != HistoryEventDefOf.QuestGoodwillReward &&
                    reason != HistoryEventDefOf.DebugGoodwill &&
                    reason != USAC_HistoryEventDefOf.USAC_HostilityReset &&
                    reason != USAC_HistoryEventDefOf.USAC_BusinessVolume &&
                    reason != HistoryEventDefOf.DestroyedEnemyBase &&
                    reason != HistoryEventDefOf.PeaceTalksSuccess &&
                    reason != HistoryEventDefOf.PeaceTalksTriumph)
                {
                    goodwillChange = 0;
                }
            }
        }

        // 实际有变动才记录
        [HarmonyPostfix]
        public static void Postfix(Faction __instance, Faction other, HistoryEventDef reason, int? __state)
        {
            if (__state == null) return;
            GameComponent_USACReputation.Instance?.Record(__instance.GoodwillWith(other) - __state.Value, reason);
        }

        private static bool IsUSACFaction(Faction faction)
        {
            if (faction?.def == null) return false;
            // 匹配项目派系定义
            return faction.def == USAC_FactionDefOf.USAC_Faction || faction.def.categoryTag == "USAC";
        }
    }
}
