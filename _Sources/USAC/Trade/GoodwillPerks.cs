using RimWorld;
using UnityEngine;
using Verse;

namespace USAC
{
    // 好感门槛与对应优惠
    public static class GoodwillPerks
    {
        public const int PriorityGoodwill = 40;
        public const int PartnerGoodwill = USACOrderSpec.MasterworkGoodwill;

        private const float PriorityLeadFactor = 0.75f;
        private const int TraderCallBonds = 4;

        public static Faction UsacFaction => Find.FactionManager.FirstFactionOfDef(USAC_FactionDefOf.USAC_Faction);

        public static int Goodwill => UsacFaction?.PlayerGoodwill ?? 0;

        public static bool IsHostile => UsacFaction != null && UsacFaction.HostileTo(Faction.OfPlayer);

        public static float LeadTimeFactor => Goodwill >= PriorityGoodwill ? PriorityLeadFactor : 1f;

        // 呼叫商船所需债券
        public static int TraderCallCost => Goodwill >= PartnerGoodwill ? TraderCallBonds / 2 : TraderCallBonds;

        // 下一个好感门槛，已达最高时为 null
        public static int? NextThreshold
        {
            get
            {
                int goodwill = Goodwill;
                if (IsHostile) return 0;
                if (goodwill < PriorityGoodwill) return PriorityGoodwill;
                return goodwill < PartnerGoodwill ? PartnerGoodwill : (int?)null;
            }
        }
    }
}
