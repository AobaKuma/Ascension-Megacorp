using System.Collections.Generic;
using RimWorld;
using Verse;

namespace USAC
{
    // 管理门户订购的付款、交付与退款
    public class GameComponent_USACOrders : GameComponent
    {
        #region 字段
        // 剩余时间低于此值不可取消
        public const int CancelCutoffTicks = GenDate.TicksPerDay / 2;

        private const int CheckInterval = 250;

        private List<USACOrder> orders = new List<USACOrder>();
        #endregion

        #region 属性
        public static GameComponent_USACOrders Instance => Current.Game?.GetComponent<GameComponent_USACOrders>();

        public List<USACOrder> Orders => orders;

        public static int Goodwill => GoodwillPerks.Goodwill;

        public static bool IsHostile => GoodwillPerks.IsHostile;
        #endregion

        #region 生命周期
        public GameComponent_USACOrders(Game game) { }

        public override void GameComponentTick()
        {
            if (orders.Count == 0 || Find.TickManager.TicksGame % CheckInterval != 0) return;

            for (int i = orders.Count - 1; i >= 0; i--)
            {
                if (orders[i].TicksLeft <= 0) ProcessDue(orders[i]);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref orders, "orders", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                orders ??= new List<USACOrder>();
                orders.RemoveAll(o => o == null);
            }
        }
        #endregion

        #region 公共方法
        // 返回不能下单的原因，可下单时为 null
        public static string RejectReason(USACProductDef product, USACOrderSpec spec, Map map)
        {
            if (IsHostile) return "USAC.Order.Reject.Hostile".Translate();
            if (map == null || !map.IsPlayerHome) return "USAC.Order.Reject.NotHome".Translate();

            int goodwill = RequiredGoodwill(product, spec);
            if (goodwill > 0 && Goodwill < goodwill) return "USAC.Order.Reject.Goodwill".Translate(goodwill);
            return null;
        }

        public static int RequiredGoodwill(USACProductDef product, USACOrderSpec spec)
        {
            bool masterwork = spec.HasQuality && spec.quality >= QualityCategory.Masterwork;
            return masterwork && product.minGoodwill < USACOrderSpec.MasterworkGoodwill
                ? USACOrderSpec.MasterworkGoodwill
                : product.minGoodwill;
        }

        // 付款并登记订单
        public bool TryPlace(USACProductDef product, USACOrderSpec spec, Map map)
        {
            string reason = RejectReason(product, spec, map);
            if (reason == null && DebtBondOperations.GetBondCountNearBeacons(map) < spec.BondCost)
                reason = "USAC.Message.InsufficientBonds".Translate();
            if (reason != null)
            {
                Messages.Message(reason, MessageTypeDefOf.RejectInput, false);
                return false;
            }

            var order = new USACOrder(spec, map);
            DebtBondOperations.ConsumeBondsNearBeacons(map, order.bondsPaid);
            orders.Add(order);
            GameComponent_USACReputation.RecordBondSpending(order.bondsPaid);
            Messages.Message("USAC.Order.Placed".Translate(order.Label, order.TicksLeft.ToStringTicksToPeriod()),
                MessageTypeDefOf.PositiveEvent);
            return true;
        }

        public static bool CanCancel(USACOrder order)
        {
            return order.TicksLeft >= CancelCutoffTicks && !IsHostile && order.DestinationMap() != null;
        }

        public void Cancel(USACOrder order)
        {
            // 确认窗口开启期间状态可能已改变
            if (!orders.Contains(order) || !CanCancel(order)) return;

            orders.Remove(order);
            USACOrder.DropBonds(order.DestinationMap(), order.CancelRefund);
            GameComponent_USACReputation.RecordBondSpending(-order.CancelRefund);
            Messages.Message("USAC.Order.Cancelled".Translate(order.Label, order.CancelRefund), MessageTypeDefOf.NeutralEvent);
        }
        #endregion

        #region 私有方法
        private void ProcessDue(USACOrder order)
        {
            // 没有家园时保留到有为止
            Map map = order.DestinationMap();
            if (map == null) return;

            if (IsHostile)
            {
                if (!order.heldNotified)
                {
                    order.heldNotified = true;
                    Messages.Message("USAC.Order.Held".Translate(order.Label), MessageTypeDefOf.NegativeEvent);
                }
                return;
            }

            orders.Remove(order);

            if (order.TryResolve(out ThingDef def, out ThingDef stuff))
            {
                IntVec3 spot = order.Deliver(map, def, stuff);
                Find.LetterStack.ReceiveLetter(
                    "USAC.Order.Delivered.Label".Translate(),
                    "USAC.Order.Delivered.Text".Translate(order.Label),
                    LetterDefOf.PositiveEvent, new TargetInfo(spot, map));
            }
            else
            {
                IntVec3 spot = USACOrder.DropBonds(map, order.bondsPaid);
                Find.LetterStack.ReceiveLetter(
                    "USAC.Order.Unavailable.Label".Translate(),
                    "USAC.Order.Unavailable.Text".Translate(order.Label, order.bondsPaid),
                    LetterDefOf.NeutralEvent, new TargetInfo(spot, map));
            }
        }
        #endregion
    }
}
