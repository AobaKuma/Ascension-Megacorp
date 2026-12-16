using HarmonyLib;
using RimWorld;
using Verse;

namespace USAC
{
    // 定义商船库存的品质分布
    public class ModExtension_USACStockQuality : DefModExtension
    {
        public QualityCategory standardQuality = QualityCategory.Good;
        public QualityCategory premiumQuality = QualityCategory.Excellent;
        public float premiumChance = 0.15f;
    }

    // 原版在生成后会重掷品质，因此在重掷之后改写
    [HarmonyPatch(typeof(CompQuality), nameof(CompQuality.PostPostGeneratedForTrader))]
    public static class Patch_CompQuality_USACStock
    {
        public static void Postfix(CompQuality __instance, TraderKindDef trader)
        {
            var ext = trader?.GetModExtension<ModExtension_USACStockQuality>();
            if (ext == null) return;

            __instance.SetQuality(
                Rand.Chance(ext.premiumChance) ? ext.premiumQuality : ext.standardQuality,
                ArtGenerationContext.Outsider);
        }
    }
}
