using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace USAC
{
    // 一笔好感变动
    public class GoodwillRecord : IExposable
    {
        public int tick;
        public int change;
        public HistoryEventDef reason;

        public string ReasonLabel => reason != null && !reason.label.NullOrEmpty()
            ? reason.LabelCap.ToString()
            : "USAC.UI.Reputation.UnknownReason".Translate().ToString();

        public void ExposeData()
        {
            Scribe_Values.Look(ref tick, "tick");
            Scribe_Values.Look(ref change, "change");
            Scribe_Defs.Look(ref reason, "reason");
        }
    }

    // 记录好感变动，并把商业往来换算成好感
    public class GameComponent_USACReputation : GameComponent
    {
        #region 字段
        public const float SpendingPerGoodwill = 10000f;
        public const int MaxGoodwillPerSeason = 8;

        private const int MaxRecords = 10;

        private List<GoodwillRecord> records = new List<GoodwillRecord>();

        // 尚未换成好感的消费额，取消订单后可能为负
        private float pendingSpending;

        private int seasonIndex = -1;
        private int seasonGoodwill;
        #endregion

        #region 属性
        public static GameComponent_USACReputation Instance => Current.Game?.GetComponent<GameComponent_USACReputation>();

        // 最新的在前
        public List<GoodwillRecord> Records => records;

        public float PendingSpending => pendingSpending;

        public int SeasonGoodwill => seasonIndex == CurrentSeason ? seasonGoodwill : 0;

        private static int CurrentSeason => Find.TickManager.TicksAbs / GenDate.TicksPerQuadrum;
        #endregion

        #region 生命周期
        public GameComponent_USACReputation(Game game) { }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref records, "records", LookMode.Deep);
            Scribe_Values.Look(ref pendingSpending, "pendingSpending");
            Scribe_Values.Look(ref seasonIndex, "seasonIndex", -1);
            Scribe_Values.Look(ref seasonGoodwill, "seasonGoodwill");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                records ??= new List<GoodwillRecord>();
                records.RemoveAll(r => r == null);
            }
        }
        #endregion

        #region 公共方法
        public void Record(int change, HistoryEventDef reason)
        {
            if (change == 0) return;
            records.Insert(0, new GoodwillRecord { tick = Find.TickManager.TicksAbs, change = change, reason = reason });
            if (records.Count > MaxRecords) records.RemoveRange(MaxRecords, records.Count - MaxRecords);
        }

        public static void RecordBondSpending(int bonds) => RecordSpending(bonds * USACOrderSpec.BondValue);

        // 登记向 USAC 的消费，退款以负数登记
        public static void RecordSpending(float amount) => Instance?.AddSpending(amount);
        #endregion

        #region 私有方法
        private void AddSpending(float amount)
        {
            pendingSpending += amount;
            if (pendingSpending < SpendingPerGoodwill) return;

            if (seasonIndex != CurrentSeason)
            {
                seasonIndex = CurrentSeason;
                seasonGoodwill = 0;
            }

            // 超过上限的部分不留到下一季
            int earned = Mathf.FloorToInt(pendingSpending / SpendingPerGoodwill);
            pendingSpending -= earned * SpendingPerGoodwill;

            int gain = Mathf.Min(earned, MaxGoodwillPerSeason - seasonGoodwill);
            if (gain <= 0 || GoodwillPerks.IsHostile) return;

            seasonGoodwill += gain;
            GoodwillPerks.UsacFaction?.TryAffectGoodwillWith(Faction.OfPlayer, gain,
                canSendMessage: true, canSendHostilityLetter: false, USAC_HistoryEventDefOf.USAC_BusinessVolume);
        }
        #endregion
    }
}
