using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.QuestGen;
using Verse;

namespace USAC
{
    // 依合约页条件建立任务
    // 期限与交付由 QuestPart_USACContract 处理，报酬沿用原版任务部件
    public class QuestNode_USAC_Contract : QuestNode
    {
        public const string OfferVar = "usacOffer";

        // 由所属任务的 ModExtension_USACContract 填入
        [Unsaved(false)]
        public ModExtension_USACContract contract;

        protected override bool TestRunInt(Slate slate)
        {
            Map map = slate.Get<Map>("map") ?? Find.AnyPlayerHomeMap;
            return contract != null && map != null && GoodwillPerks.UsacFaction != null && contract.Worker.Feasible(map, slate.Get("points", 0f));
        }

        protected override void RunInt()
        {
            Slate slate = QuestGen.slate;
            Quest quest = QuestGen.quest;
            Faction faction = GoodwillPerks.UsacFaction;
            Map map = slate.Get<Map>("map") ?? Find.AnyPlayerHomeMap;
            USACContractOffer offer = slate.Get<USACContractOffer>(OfferVar)
                ?? contract.Worker.MakeOffer(slate.Get("points", 0f), Enumerable.Empty<USACContractOffer>());

            string done = QuestGen.GenerateNewSignal("ContractFulfilled");
            QuestPart_USACContract part = contract.Worker.MakePart(offer);
            part.faction = faction;
            part.mapParent = map.Parent;
            part.durationTicks = offer.days * GenDate.TicksPerDay;
            part.goodwill = offer.goodwill;
            part.restoresRelations = contract.restoresRelations;
            part.inSignalEnable = slate.Get<string>("inSignal");
            part.outSignalsCompleted.Add(done);
            quest.AddPart(part);

            AddRewards(quest, offer, faction, map, done);
            quest.AddPart(new QuestPart_QuestEnd { inSignal = done, outcome = QuestEndOutcome.Success, sendLetter = true, playSound = true });

            slate.Set("map", map);
            slate.Set("askerFaction", faction);
            slate.Set("requirement", contract.Worker.Requirement(offer));
            slate.Set("rewardText", contract.Worker.Reward(offer));
        }

        private static void AddRewards(Quest quest, USACContractOffer offer, Faction faction, Map map, string signal)
        {
            var choice = new QuestPart_Choice.Choice();

            if (offer.bonds > 0)
            {
                Thing bonds = ThingMaker.MakeThing(USAC_DefOf.USAC_Bond);
                bonds.stackCount = offer.bonds;
                var things = new List<Thing> { bonds };
                var pods = new QuestPart_DropPods { inSignal = signal, mapParent = map.Parent, useTradeDropSpot = true, Things = things };
                quest.AddPart(pods);
                choice.questParts.Add(pods);
                choice.rewards.Add(new Reward_Items { items = things });
            }

            // 实际数值由完成信号的 GOODWILL 参数带入
            var goodwill = new QuestPart_FactionGoodwillChange { inSignal = signal, faction = faction, change = offer.goodwill };
            quest.AddPart(goodwill);
            choice.questParts.Add(goodwill);
            choice.rewards.Add(new Reward_Goodwill
            {
                faction = faction,
                amount = QuestPart_USACContract.GoodwillToGrant(faction, offer.goodwill, offer.Contract.restoresRelations)
            });

            quest.AddPart(new QuestPart_Choice { inSignalChoiceUsed = signal, choices = new List<QuestPart_Choice.Choice> { choice } });
        }
    }
}
