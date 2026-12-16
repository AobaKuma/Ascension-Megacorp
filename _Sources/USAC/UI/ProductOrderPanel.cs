using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using static USAC.InternalUI.PortalUIUtility;

namespace USAC.InternalUI
{
    // 产品详情页的订购面板
    public class ProductOrderPanel
    {
        #region 字段
        private const int BondRefreshFrames = 30;

        private USACProductDef product;
        private List<ThingDef> stuffs;
        private USACOrderSpec spec;
        private string countBuffer;

        // 信标扫描较慢，隔帧刷新
        private int bondsOwned;
        private int bondsFrame = -BondRefreshFrames;

        // 弹药等大宗货物
        private bool IsBulk => product.maxOrderCount >= 1000;
        #endregion

        #region 公共方法
        public void Draw(Rect rect, USACProductDef current, Dialog_USACPortal parent)
        {
            if (current != product) Reset(current);

            Map map = Find.CurrentMap;
            if (Time.frameCount - bondsFrame >= BondRefreshFrames)
            {
                bondsOwned = DebtBondOperations.GetBondCountNearBeacons(map);
                bondsFrame = Time.frameCount;
            }

            DrawBentoBox(rect, box =>
            {
                Rect inner = box.ContractedBy(10);
                DrawSpecRow(new Rect(inner.x, inner.y, inner.width, 30));
                DrawCountRow(new Rect(inner.x, inner.y + 38, inner.width, 30));
                DrawPriceRows(new Rect(inner.x, inner.y + 74, inner.width, 44));
                DrawOrderRow(new Rect(inner.x, inner.yMax - 34, inner.width, 34), map, parent);
            }, false);
        }
        #endregion

        #region 私有方法
        private void Reset(USACProductDef current)
        {
            product = current;
            stuffs = current.OrderStuffs();
            spec = new USACOrderSpec
            {
                thingDef = current.thingDef,
                stuff = stuffs.Count > 0 ? stuffs[0] : null,
                quality = QualityCategory.Good,
                count = IsBulk ? 1000 : 1
            };
            countBuffer = null;
        }

        private void SetCount(int count)
        {
            spec.count = Mathf.Clamp(count, 1, product.maxOrderCount);
            countBuffer = null;
        }

        private void DrawSpecRow(Rect r)
        {
            if (!spec.HasQuality && stuffs.Count == 0)
            {
                DrawColoredLabel(r, "USAC.UI.Order.Standard".Translate(), ColTextMuted, GameFont.Tiny, TextAnchor.MiddleLeft);
                return;
            }

            float cell = (r.width - 24f) / 4f;
            float x = r.x;
            if (spec.HasQuality)
            {
                foreach (QualityCategory q in USACOrderSpec.Qualities)
                {
                    Rect btn = new(x, r.y, cell, r.height);
                    var candidate = spec;
                    candidate.quality = q;
                    int goodwill = GameComponent_USACOrders.RequiredGoodwill(product, candidate);
                    bool unlocked = goodwill <= 0 || GameComponent_USACOrders.Goodwill >= goodwill;

                    if (DrawTacticalButton(btn, q.GetLabel(), unlocked, GameFont.Tiny, key: $"order_q{q}")) spec.quality = q;
                    if (spec.quality == q) DrawSelected(btn);
                    if (!unlocked) Verse.TooltipHandler.TipRegion(btn, "USAC.Order.Reject.Goodwill".Translate(goodwill));
                    x += cell + 8f;
                }
            }

            if (stuffs.Count > 0)
            {
                Rect btn = new(x, r.y, r.xMax - x, r.height);
                if (DrawTacticalButton(btn, spec.stuff.LabelCap, true, GameFont.Tiny, key: "order_stuff"))
                {
                    var options = new List<FloatMenuOption>();
                    foreach (ThingDef stuff in stuffs)
                        options.Add(new FloatMenuOption(stuff.LabelCap, () => spec.stuff = stuff, stuff));
                    Find.WindowStack.Add(new FloatMenu(options));
                }
                Verse.TooltipHandler.TipRegion(btn, "USAC.UI.Order.Material".Translate());
            }
        }

        private void DrawCountRow(Rect r)
        {
            int small = IsBulk ? 100 : 1;
            int large = IsBulk ? 1000 : 10;

            if (DrawTacticalButton(new Rect(r.x, r.y, 50, r.height), $"-{large}", spec.count > 1, GameFont.Tiny, "order_-L")) SetCount(spec.count - large);
            if (DrawTacticalButton(new Rect(r.x + 54, r.y, 42, r.height), $"-{small}", spec.count > 1, GameFont.Tiny, "order_-S")) SetCount(spec.count - small);

            Text.Font = GameFont.Small;
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.TextFieldNumeric(new Rect(r.x + 100, r.y, 76, r.height), ref spec.count, ref countBuffer, 1, product.maxOrderCount);
            Text.Anchor = TextAnchor.UpperLeft;

            bool canAdd = spec.count < product.maxOrderCount;
            if (DrawTacticalButton(new Rect(r.x + 180, r.y, 42, r.height), $"+{small}", canAdd, GameFont.Tiny, "order_+S")) SetCount(StepUp(small));
            if (DrawTacticalButton(new Rect(r.x + 226, r.y, 50, r.height), $"+{large}", canAdd, GameFont.Tiny, "order_+L")) SetCount(StepUp(large));

            DrawColoredLabel(new Rect(r.x + 284, r.y, r.width - 284, r.height),
                "USAC.UI.Order.Limit".Translate(product.maxOrderCount), ColTextMuted, GameFont.Tiny, TextAnchor.MiddleRight);
        }

        // 从 1 起加大步时取整，避免出现 1001
        private int StepUp(int step) => spec.count == 1 && step > 1 ? step : spec.count + step;

        private void DrawPriceRows(Rect r)
        {
            float unit = spec.UnitPrice;
            DrawColoredLabel(new Rect(r.x, r.y, r.width, 22),
                "USAC.UI.Order.Price".Translate(FormatPrice(unit), FormatPrice(spec.TotalPrice)), ColTextActive, GameFont.Tiny);

            int cost = spec.BondCost;
            DrawColoredLabel(new Rect(r.x, r.y + 20, r.width, 22),
                "USAC.UI.Order.Bonds".Translate(cost, bondsOwned, spec.LeadTicks.ToStringTicksToPeriod()),
                bondsOwned >= cost ? ColAccentCamo1 : ColAccentRed, GameFont.Tiny);
        }

        private static string FormatPrice(float price) => price.ToString(price < 10f ? "F2" : "N0");

        private void DrawOrderRow(Rect r, Map map, Dialog_USACPortal parent)
        {
            Rect rushR = new(r.x, r.y, 120, r.height);
            if (DrawTacticalButton(rushR, (spec.rush ? "ON" : "OFF") + " | " + "USAC.UI.Order.Rush".Translate(), true, GameFont.Tiny, "order_rush"))
                spec.rush = !spec.rush;
            if (spec.rush) DrawSelected(rushR);
            Verse.TooltipHandler.TipRegion(rushR, "USAC.UI.Order.RushTip".Translate());

            Rect buyR = new(r.x + 128, r.y, r.width - 128, r.height);
            string reason = GameComponent_USACOrders.RejectReason(product, spec, map);
            if (reason == null && bondsOwned < spec.BondCost) reason = "USAC.Message.InsufficientBonds".Translate();
            if (reason != null) Verse.TooltipHandler.TipRegion(buyR, reason);

            if (!DrawTacticalButton(buyR, "USAC.UI.Order.Btn".Translate(), reason == null, GameFont.Small, "order_buy")) return;

            // 确认期间锁定当前规格
            USACProductDef orderedProduct = product;
            USACOrderSpec ordered = spec;
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                "USAC.UI.Order.Confirm".Translate(ordered.Label, ordered.BondCost, ordered.LeadTicks.ToStringTicksToPeriod()),
                () =>
                {
                    bondsFrame = -BondRefreshFrames;
                    if (GameComponent_USACOrders.Instance?.TryPlace(orderedProduct, ordered, map) == true)
                        parent.NavigateTo(Page_Orders.Url);
                }));
        }

        private static void DrawSelected(Rect r)
        {
            Widgets.DrawBoxSolid(new Rect(r.x + 4, r.yMax - 4, r.width - 8, 2), ColAccentCamo1);
        }
        #endregion
    }
}
