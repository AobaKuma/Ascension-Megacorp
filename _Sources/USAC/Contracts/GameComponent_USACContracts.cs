using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.QuestGen;
using Verse;

namespace USAC
{
    // 管理门户可接合约的更新与接下
    public class GameComponent_USACContracts : GameComponent
    {
        #region 字段
        private const int RefreshTicks = GenDate.TicksPerDay * 5;
        private const int CheckInterval = 2500;
        private const int BaseOfferCount = 3;
        private const int PriorityOfferCount = 4;
        private const int MaxRefreshCost = 8;

        private List<USACContractOffer> offers = new List<USACContractOffer>();
        private int nextRefreshTick = -1;
        private int refreshCost = 1;
        private bool offersForHostile;
        #endregion

        #region 属性
        public static GameComponent_USACContracts Instance => Current.Game?.GetComponent<GameComponent_USACContracts>();

        public List<USACContractOffer> Offers => offers;

        public int TicksUntilRefresh => nextRefreshTick - Find.TickManager.TicksGame;

        // 提前更新所需债券，连续使用时加倍，自然更新后恢复
        public int RefreshCost => refreshCost;

        // 进行中或待接受的 USAC 任务
        public static IEnumerable<Quest> ActiveQuests => Find.QuestManager.QuestsListForReading.Where(q =>
            !q.hidden && !q.hiddenInUI && !q.dismissed
            && (q.State == QuestState.Ongoing || q.State == QuestState.NotYetAccepted)
            && q.root != null && q.root.HasModExtension<ModExtension_USACContract>());
        #endregion

        #region 生命周期
        public GameComponent_USACContracts(Game game) { }

        public override void GameComponentTick()
        {
            if (Find.TickManager.TicksGame % CheckInterval == 0) EnsureFresh(Find.AnyPlayerHomeMap);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Collections.Look(ref offers, "offers", LookMode.Deep);
            Scribe_Values.Look(ref nextRefreshTick, "nextRefreshTick", -1);
            Scribe_Values.Look(ref refreshCost, "refreshCost", 1);
            Scribe_Values.Look(ref offersForHostile, "offersForHostile");
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                offers ??= new List<USACContractOffer>();
                offers.RemoveAll(o => o == null || !o.IsValid);
            }
        }
        #endregion

        #region 公共方法
        // 到期或关系转变时更新清单
        public void EnsureFresh(Map map)
        {
            if (map == null || !map.IsPlayerHome || GoodwillPerks.UsacFaction == null) return;

            if (nextRefreshTick < 0 || TicksUntilRefresh <= 0)
            {
                nextRefreshTick = Find.TickManager.TicksGame + RefreshTicks;
                refreshCost = 1;
                Regenerate(map);
            }
            else if (offersForHostile != GoodwillPerks.IsHostile)
            {
                Regenerate(map);
            }
        }

        public bool TryPayRefresh(Map map)
        {
            if (map == null || !map.IsPlayerHome || GoodwillPerks.IsHostile) return false;
            if (DebtBondOperations.GetBondCountNearBeacons(map) < refreshCost)
            {
                Messages.Message("USAC.Message.InsufficientBonds".Translate(), MessageTypeDefOf.RejectInput, false);
                return false;
            }

            DebtBondOperations.ConsumeBondsNearBeacons(map, refreshCost);
            GameComponent_USACReputation.RecordBondSpending(refreshCost);
            refreshCost = Math.Min(MaxRefreshCost, refreshCost * 2);
            Regenerate(map);
            return true;
        }

        // 接下合约并建立任务，无法成立时保留合约并返回 null
        public Quest TryAccept(USACContractOffer offer, Map map)
        {
            if (!offers.Contains(offer)) return null;
            if (map == null || !map.IsPlayerHome || offer.Contract.restoresRelations != GoodwillPerks.IsHostile
                || !offer.quest.CanRun(MakeSlate(offer.points, map), map))
            {
                Messages.Message("USAC.Contract.Unavailable".Translate(), MessageTypeDefOf.RejectInput, false);
                return null;
            }

            Slate slate = MakeSlate(offer.points, map);
            slate.Set(QuestNode_USAC_Contract.OfferVar, offer);
            Quest quest = QuestUtility.GenerateQuestAndMakeAvailable(offer.quest, slate);
            if (quest == null) return null;

            offers.Remove(offer);
            if (offer.Contract.Worker.BuildsOwnQuest) quest.Accept(null);
            return quest;
        }
        #endregion

        #region 私有方法
        private static Slate MakeSlate(float points, Map map)
        {
            var slate = new Slate();
            slate.Set("points", points);
            slate.Set("map", map);
            return slate;
        }

        private void Regenerate(Map map)
        {
            offersForHostile = GoodwillPerks.IsHostile;
            offers.Clear();

            float points = StorytellerUtility.DefaultThreatPointsNow(map);
            List<ModExtension_USACContract> available = ModExtension_USACContract.All
                .Where(d => d.restoresRelations == offersForHostile && points >= d.quest.rootMinPoints && d.quest.CanRun(MakeSlate(points, map), map))
                .ToList();

            int target = offersForHostile ? 1
                : GoodwillPerks.Goodwill >= GoodwillPerks.PriorityGoodwill ? PriorityOfferCount : BaseOfferCount;

            // 先取不同类型，不足时再用可重复的类型补上
            var remaining = new List<ModExtension_USACContract>(available);
            while (offers.Count < target && remaining.TryRandomElementByWeight(d => d.selectionWeight, out ModExtension_USACContract contract))
            {
                remaining.Remove(contract);
                AddOffer(contract, points);
            }
            foreach (ModExtension_USACContract contract in available.Where(d => d.repeatable))
            {
                while (offers.Count < target && AddOffer(contract, points)) { }
            }
        }

        private bool AddOffer(ModExtension_USACContract contract, float points)
        {
            USACContractOffer offer = contract.Worker.MakeOffer(points, offers);
            if (offer == null) return false;
            offers.Add(offer);
            return true;
        }
        #endregion
    }
}
