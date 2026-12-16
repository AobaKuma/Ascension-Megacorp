using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace USAC
{
    // 合约类型的条件与任务内容
    // 基类用于既有任务：只显示说明，报酬与期限由任务本身决定
    public class USACContractWorker
    {
        private const float PointsPerBond = 900f;
        private const int MaxBonds = 4;

        public ModExtension_USACContract contract;

        // 由合约页的条件直接建立，接下即生效；否则先到任务页确认内容
        public virtual bool BuildsOwnQuest => false;

        public virtual bool Feasible(Map map, float points) => true;

        public virtual bool IsValid(USACContractOffer offer) => true;

        // 无法提出时返回 null
        public virtual USACContractOffer MakeOffer(float points, IEnumerable<USACContractOffer> existing)
        {
            return new USACContractOffer
            {
                quest = contract.quest,
                points = points,
                goodwill = contract.goodwill.RandomInRange,
                days = contract.durationDays.RandomInRange
            };
        }

        public virtual QuestPart_USACContract MakePart(USACContractOffer offer) => null;

        public virtual string Requirement(USACContractOffer offer) => "USAC.Contract.Requirement.SeeQuest".Translate();

        public virtual string Reward(USACContractOffer offer) => "USAC.Contract.Reward.SeeQuest".Translate();

        protected static int BondsFor(float points)
        {
            return Mathf.Clamp(GenMath.RoundRandom(points / PointsPerBond), 1, MaxBonds);
        }
    }

    // 限期交付指定物品
    public class USACContractWorker_Supply : USACContractWorker
    {
        public override bool BuildsOwnQuest => true;

        public override bool Feasible(Map map, float points) => Options(points).Any();

        public override bool IsValid(USACContractOffer offer) => offer.thingDef != null && offer.count > 0;

        public override USACContractOffer MakeOffer(float points, IEnumerable<USACContractOffer> existing)
        {
            var used = new HashSet<ThingDef>(existing.Select(o => o.thingDef).Where(t => t != null));
            if (!Options(points).Where(o => !used.Contains(o.thingDef)).TryRandomElementByWeight(o => o.weight, out USACSupplyOption option))
                return null;

            USACContractOffer offer = base.MakeOffer(points, existing);
            int size = BondsFor(points);
            offer.bonds = contract.givesBonds ? size : 0;
            offer.thingDef = option.thingDef;
            offer.count = RoundedCount(size * contract.valuePerBond / option.thingDef.BaseMarketValue);
            return offer;
        }

        public override QuestPart_USACContract MakePart(USACContractOffer offer)
        {
            return new QuestPart_USACSupply { thingDef = offer.thingDef, count = offer.count };
        }

        public override string Requirement(USACContractOffer offer)
        {
            return "USAC.Contract.Requirement.Deliver".Translate(GenLabel.ThingLabel(offer.thingDef, null, offer.count), offer.days);
        }

        public override string Reward(USACContractOffer offer)
        {
            return contract.restoresRelations
                ? "USAC.Contract.Reward.Reconcile".Translate()
                : "USAC.Contract.Reward.Bonds".Translate(offer.bonds);
        }

        private IEnumerable<USACSupplyOption> Options(float points)
        {
            return contract.supplies.Where(o => o.thingDef != null && points >= o.minPoints);
        }

        private static int RoundedCount(float count)
        {
            int step = count >= 100f ? 10 : count >= 20f ? 5 : 1;
            return Mathf.Max(1, Mathf.RoundToInt(count / step) * step);
        }
    }

    // 限期交付新鲜遗体
    public class USACContractWorker_Corpses : USACContractWorker
    {
        private const float BondsPerCorpse = 0.75f;

        public override bool BuildsOwnQuest => true;

        public override bool IsValid(USACContractOffer offer) => offer.count > 0;

        public override USACContractOffer MakeOffer(float points, IEnumerable<USACContractOffer> existing)
        {
            USACContractOffer offer = base.MakeOffer(points, existing);
            offer.count = BondsFor(points) + 1;
            offer.bonds = Mathf.Max(1, Mathf.RoundToInt(offer.count * BondsPerCorpse));
            return offer;
        }

        public override QuestPart_USACContract MakePart(USACContractOffer offer)
        {
            return new QuestPart_USACSupply { needsCorpses = true, count = offer.count };
        }

        public override string Requirement(USACContractOffer offer)
        {
            return "USAC.Contract.Requirement.Corpses".Translate(offer.count, offer.days);
        }

        public override string Reward(USACContractOffer offer) => "USAC.Contract.Reward.Bonds".Translate(offer.bonds);
    }

    // 让采矿机在地图作业并保护它
    public class USACContractWorker_Mining : USACContractWorker
    {
        public override bool BuildsOwnQuest => true;

        public override bool Feasible(Map map, float points)
        {
            return !QuestPart_USACMining.ActiveOn(map) && IncidentWorker_USACMiningRaid.TryFindMiningLocation(map, out _);
        }

        public override QuestPart_USACContract MakePart(USACContractOffer offer) => new QuestPart_USACMining();

        public override string Requirement(USACContractOffer offer) => "USAC.Contract.Requirement.Mining".Translate(offer.days);

        public override string Reward(USACContractOffer offer) => "USAC.Contract.Reward.Mining".Translate(contract.mineralShare.ToStringPercent());
    }
}
