using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace USAC
{
    // 火力支援合约的等级
    public class FireSupportTier
    {
        public readonly string key;
        public readonly int bondCost;
        public readonly float pointsPerDay;
        public readonly float maxPoints;

        public FireSupportTier(string key, int bondCost, float pointsPerDay, float maxPoints)
        {
            this.key = key;
            this.bondCost = bondCost;
            this.pointsPerDay = pointsPerDay;
            this.maxPoints = maxPoints;
        }

        public string Label => ("USAC.FireSupport.Tier." + key).Translate();
    }

    // 管理火力支援合约与火力点数
    public class GameComponent_USACFireSupport : GameComponent
    {
        #region 字段
        public const int CycleDays = 30;
        public const int CycleTicks = CycleDays * GenDate.TicksPerDay;

        private const int CheckInterval = 250;
        private const float InitialPoints = 100f;

        public static readonly FireSupportTier[] Tiers =
        {
            new("Basic", 2, 25f, 175f),
            new("Tactical", 4, 50f, 200f),
            new("Priority", 7, 75f, 225f),
            new("Executive", 12, 100f, 250f),
        };

        public bool autoRenew;

        // 当前等级索引，-1 表示没有合约
        private int tier = -1;
        private int expireTick = -1;
        // 合约失效后保留，续约时继续使用
        private float points = InitialPoints;
        #endregion

        #region 属性
        public static GameComponent_USACFireSupport Instance => Current.Game?.GetComponent<GameComponent_USACFireSupport>();

        public FireSupportTier Tier => tier >= 0 ? Tiers[tier] : null;

        public int TicksLeft => Tier == null ? 0 : Mathf.Max(0, expireTick - Find.TickManager.TicksGame);

        public float Points => points;
        #endregion

        #region 生命周期
        public GameComponent_USACFireSupport(Game game) { }

        public override void GameComponentTick()
        {
            if (Tier == null || Find.TickManager.TicksGame % CheckInterval != 0) return;

            // 降级后超出上限的点数不清除，但不再恢复
            if (points < Tier.maxPoints)
                points = Mathf.Min(Tier.maxPoints, points + Tier.pointsPerDay * CheckInterval / GenDate.TicksPerDay);

            if (TicksLeft <= 0) ProcessExpiry();
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref tier, "tier", -1);
            Scribe_Values.Look(ref expireTick, "expireTick", -1);
            Scribe_Values.Look(ref autoRenew, "autoRenew");
            Scribe_Values.Look(ref points, "points", InitialPoints);
            if (tier >= Tiers.Length) tier = -1;
        }
        #endregion

        #region 合约
        // 返回不能签约的原因，可签约时为 null
        public static string SubscribeRejectReason(FireSupportTier target, int bonds)
        {
            string reason = AccessRejectReason();
            if (reason != null) return reason;
            return bonds < target.bondCost
                ? "USAC.FireSupport.Reject.Bonds".Translate(target.bondCost, bonds)
                : null;
        }

        // 签约、续约或更换等级后的有效时长
        public int TicksAfterSubscribe(FireSupportTier target)
        {
            if (Tier == null) return CycleTicks;
            // 剩余时长按价值折算，同级续约则完整保留
            return CycleTicks + Mathf.FloorToInt(TicksLeft * ((float)Tier.bondCost / target.bondCost));
        }

        public bool TrySubscribe(FireSupportTier target, Map map)
        {
            string reason = SubscribeRejectReason(target, DebtBondOperations.GetBondCountNearBeacons(map));
            if (reason != null)
            {
                Messages.Message(reason, MessageTypeDefOf.RejectInput, false);
                return false;
            }

            Pay(target, map);
            expireTick = Find.TickManager.TicksGame + TicksAfterSubscribe(target);
            tier = System.Array.IndexOf(Tiers, target);
            Messages.Message("USAC.FireSupport.Subscribed".Translate(target.Label, TicksLeft.ToStringTicksToPeriod()),
                MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        private void ProcessExpiry()
        {
            FireSupportTier current = Tier;
            if (autoRenew && AccessRejectReason() == null)
            {
                Map map = Find.Maps.FirstOrDefault(m => m.IsPlayerHome
                    && DebtBondOperations.GetBondCountNearBeacons(m) >= current.bondCost);
                if (map != null)
                {
                    Pay(current, map);
                    expireTick = Find.TickManager.TicksGame + CycleTicks;
                    Messages.Message("USAC.FireSupport.AutoRenewed".Translate(current.Label, current.bondCost),
                        MessageTypeDefOf.PositiveEvent, false);
                    return;
                }
            }

            tier = -1;
            expireTick = -1;
            Messages.Message((autoRenew ? "USAC.FireSupport.AutoRenewFailed" : "USAC.FireSupport.Expired").Translate(current.Label),
                MessageTypeDefOf.NegativeEvent, false);
        }

        private static void Pay(FireSupportTier target, Map map)
        {
            DebtBondOperations.ConsumeBondsNearBeacons(map, target.bondCost);
            GameComponent_USACReputation.RecordBondSpending(target.bondCost);
        }

        private static string AccessRejectReason()
        {
            if (GoodwillPerks.IsHostile) return "USAC.FireSupport.Reject.Hostile".Translate();
            if (GameComponent_USACDebt.Instance?.IsSystemLocked == true) return "USAC.FireSupport.Reject.Locked".Translate();
            return null;
        }
        #endregion

        #region 呼叫
        // 返回不能呼叫的原因，可呼叫时为 null
        public string CallRejectReason(USACFireMissionDef mission, Map map)
        {
            string reason = AccessRejectReason();
            if (reason != null) return reason;
            if (Tier == null) return "USAC.FireSupport.Reject.NoContract".Translate();
            if (points < mission.cost) return "USAC.FireSupport.Reject.Points".Translate(mission.cost, Mathf.FloorToInt(points));
            if (map == null) return "USAC.FireSupport.Reject.NoMap".Translate();
            if (map.generatorDef != null && map.generatorDef.isUnderground) return "USAC.FireSupport.Reject.Underground".Translate();
            if (FindCaller(map) == null) return "USAC.FireSupport.Reject.NoCaller".Translate();
            return null;
        }

        public void BeginTargeting(USACFireMissionDef mission, Map map)
        {
            var parms = new TargetingParameters
            {
                canTargetLocations = true,
                canTargetSelf = true,
                canTargetPawns = true,
                canTargetBuildings = true,
                canTargetItems = true,
                canTargetFires = true,
                validator = t => IsValidCell(t.Cell, map)
            };

            Find.Targeter.BeginTargeting(parms,
                target => TryCall(mission, map, target),
                null, null, null, null, mission.Icon, true, null,
                target =>
                {
                    if (Find.CurrentMap != map || !target.IsValid || !target.Cell.InBounds(map)) return;
                    mission.airSupport.DrawHighlight(map, target.Cell, target);
                    GenDraw.DrawTargetHighlight(target);
                });
        }

        public bool TryCall(USACFireMissionDef mission, Map map, LocalTargetInfo target)
        {
            // 选点期间状态可能已改变，确认目标后才检查并扣点
            string reason = Find.Maps.Contains(map) ? CallRejectReason(mission, map) : "USAC.FireSupport.Reject.NoMap".Translate().ToString();
            if (reason == null && (Find.CurrentMap != map || !IsValidCell(target.Cell, map)))
                reason = "USAC.FireSupport.Reject.Target".Translate();
            if (reason != null)
            {
                Messages.Message(reason, MessageTypeDefOf.RejectInput, false);
                return false;
            }

            points -= mission.cost;
            mission.airSupport.Trigger(FindCaller(map), map, target);
            Messages.Message("USAC.FireSupport.Called".Translate(mission.LabelCap), new TargetInfo(target.Cell, map),
                MessageTypeDefOf.NeutralEvent, false);
            return true;
        }

        private static bool IsValidCell(IntVec3 cell, Map map)
        {
            if (!cell.InBounds(map) || cell.Fogged(map)) return false;
            RoofDef roof = cell.GetRoof(map);
            return roof == null || !roof.isThickRoof;
        }

        // 抛射物需要一个己方发射者
        private static Thing FindCaller(Map map)
        {
            List<Building> buildings = map.listerBuildings.allBuildingsColonist;
            return buildings.FirstOrDefault(b => b is Building_CommsConsole console && console.CanUseCommsNow)
                ?? map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer).FirstOrDefault()
                ?? (Thing)buildings.FirstOrDefault();
        }
        #endregion
    }
}
