using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace USAC
{
    // 物资项定义
    public class CrateLootItem
    {
        public string thingDef; // 物项 DefName
        public int minCount = 1;
        public int maxCount = 1;
        public float weight = 1.0f; // 权重
        public QualityCategory minQuality = QualityCategory.Awful; // 有品质的物品至少为此品质
    }

    // 物资组定义
    public class CrateLootGroup
    {
        public float chance = 1.0f; // 该组出现的概率
        public List<CrateLootItem> items = new List<CrateLootItem>();

        // 缺少对应 DLC 或模组的物品不参与抽取
        public IEnumerable<CrateLootItem> AvailableItems =>
            items.Where(i => DefDatabase<ThingDef>.GetNamedSilentFail(i.thingDef) != null);
    }

    // Crate 扩展数据
    public class CrateExtension : DefModExtension
    {
        public ThingDef emptyDef; // 开启后替换的 Def
        public bool pickOne = true; // 以 chance 为权重抽一组，关闭则各组独立判定
        public List<CrateLootGroup> lootGroups = new List<CrateLootGroup>(); // 物资表
    }
}
