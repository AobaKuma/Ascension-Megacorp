using RimWorld;
using UnityEngine;
using Verse;
using static USAC.InternalUI.PortalUIUtility;

namespace USAC.InternalUI
{
    // 订单查询页面
    public class Page_Orders : IPortalPage
    {
        public const string Url = "usac://internal/orders";

        private const float RowHeight = 95f;

        public string Title => "USAC.UI.Orders.Title".Translate();
        private Vector2 scrollPos;

        public void Draw(Rect rect, Dialog_USACPortal parent)
        {
            GUI.BeginGroup(rect);
            DrawColoredLabel(new Rect(0, 0, rect.width, 30), Title, ColAccentCamo1, GameFont.Medium);
            Widgets.DrawLineHorizontal(0, 40, rect.width);

            var orders = GameComponent_USACOrders.Instance?.Orders;
            if (orders.NullOrEmpty())
            {
                DrawColoredLabel(new Rect(0, 55, rect.width, 60), "USAC.UI.Orders.Empty".Translate(), ColTextMuted);
                GUI.EndGroup();
                return;
            }

            Rect outRect = new(0, 55, rect.width, rect.height - 55);
            Rect viewRect = new(0, 0, rect.width - 20, orders.Count * RowHeight);
            Widgets.BeginScrollView(outRect, ref scrollPos, viewRect);
            for (int i = 0; i < orders.Count; i++)
                DrawOrder(new Rect(0, i * RowHeight, viewRect.width, RowHeight - 10), orders[i], i);
            Widgets.EndScrollView();
            GUI.EndGroup();
        }

        private static void DrawOrder(Rect rect, USACOrder order, int index)
        {
            DrawBentoBox(rect, box =>
            {
                Rect inner = box.ContractedBy(12);
                float textW = inner.width - 150;
                DrawColoredLabel(new Rect(inner.x, inner.y, textW, 24), order.Label, Color.white);
                DrawColoredLabel(new Rect(inner.x, inner.y + 24, textW, 20), StatusText(order, out bool held),
                    held ? ColAccentRed : ColAccentCamo1, GameFont.Tiny);

                Map map = order.DestinationMap();
                DrawColoredLabel(new Rect(inner.x, inner.y + 43, textW, 20),
                    "USAC.UI.Orders.Info".Translate(order.bondsPaid, map?.Parent?.LabelCap ?? "--"), ColTextMuted, GameFont.Tiny);

                Rect btn = new(inner.xMax - 140, inner.y + 12, 140, 36);
                bool canCancel = GameComponent_USACOrders.CanCancel(order);
                if (!canCancel) Verse.TooltipHandler.TipRegion(btn, "USAC.UI.Orders.CannotCancel".Translate());
                if (DrawTacticalButton(btn, "USAC.UI.Orders.Cancel".Translate(), canCancel, GameFont.Tiny, $"order_cancel_{index}"))
                {
                    Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                        "USAC.UI.Orders.CancelConfirm".Translate(order.Label, order.CancelRefund, order.bondsPaid),
                        () => GameComponent_USACOrders.Instance?.Cancel(order), destructive: true));
                }
            }, false);
        }

        private static string StatusText(USACOrder order, out bool held)
        {
            held = order.TicksLeft <= 0 && GameComponent_USACOrders.IsHostile;
            if (held) return "USAC.UI.Orders.Held".Translate();
            if (order.TicksLeft <= 0) return "USAC.UI.Orders.Arriving".Translate();
            return "USAC.UI.Orders.ETA".Translate(order.TicksLeft.ToStringTicksToPeriod());
        }
    }
}
