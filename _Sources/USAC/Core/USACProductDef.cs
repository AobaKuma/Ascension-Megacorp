using Verse;
using System.Collections.Generic;
using System.Linq;
using RimWorld;

namespace USAC
{
    // USAC产品定义
    public class USACProductDef : Def
    {
        #region 基础定义
        public ThingDef thingDef;
        // 产品类别
        public string category; 
        public string subLabel;
        // 自定义图标路径
        public string iconPath; 
        #endregion

        #region 订购
        // 是否开放订购
        public bool orderable;
        // 单笔数量上限
        public int maxOrderCount = 50;
        // 订购所需好感
        public int minGoodwill;
        // 可选材质，留空则不限
        public List<ThingDef> allowedStuffs;

        public bool CanOrder => orderable && thingDef != null && thingDef.tradeability.TraderCanSell();

        // CE 关闭弹药系统时弹药不可交易，目录随之隐藏
        public bool VisibleInCatalog => category != "AMMO" || CanOrder;

        // 可选材质，首项为默认
        public List<ThingDef> OrderStuffs()
        {
            if (!thingDef.MadeFromStuff) return new List<ThingDef>();

            var stuffs = allowedStuffs.NullOrEmpty()
                ? GenStuff.AllowedStuffsFor(thingDef).ToList()
                : allowedStuffs.Where(s => s.IsStuff && s.stuffProps.CanMake(thingDef)).ToList();
            if (stuffs.Count == 0) stuffs.Add(GenStuff.DefaultStuffFor(thingDef));
            return stuffs;
        }
        #endregion

        #region 初始化
        public override void ResolveReferences()
        {
            base.ResolveReferences();
            // 未填写时沿用物品本身的文字，已包含翻译
            if (label.NullOrEmpty()) label = thingDef?.label;
            if (description.NullOrEmpty()) description = thingDef?.description;
        }

        public override IEnumerable<string> ConfigErrors()
        {
            foreach (string error in base.ConfigErrors())
                yield return error;
            if (orderable && thingDef == null)
                yield return "orderable 需要 thingDef";
        }
        #endregion

        #region 缓存逻辑
        private string cachedDescription;
        public string CachedDescription
        {
            get
            {
                if (cachedDescription == null)
                    cachedDescription = InternalUI.PortalUIUtility.FixCjkLineBreak(description ?? "");
                return cachedDescription;
            }
        }
        #endregion
    }
}
