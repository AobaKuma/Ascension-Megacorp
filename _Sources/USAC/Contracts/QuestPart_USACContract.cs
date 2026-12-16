using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace USAC
{
    // 门户合约的共用部分：期限、敌对中止与完成信号
    public abstract class QuestPart_USACContract : QuestPartActivable
    {
        private const int CheckInterval = 60;

        public Faction faction;
        public MapParent mapParent;
        public int durationTicks;
        public int goodwill;
        public bool restoresRelations;

        public int TicksLeft => State == QuestPartState.Enabled
            ? enableTick + durationTicks - Find.TickManager.TicksGame
            : durationTicks;

        protected float Progress => 1f - (float)TicksLeft / durationTicks;

        public override string ExpiryInfoPart => "USAC.Contract.TimeLeft".Translate(TicksLeft.ToStringTicksToPeriod());

        public override IEnumerable<Faction> InvolvedFactions
        {
            get
            {
                foreach (Faction f in base.InvolvedFactions) yield return f;
                if (faction != null) yield return faction;
            }
        }

        public override void QuestPartTick()
        {
            base.QuestPartTick();
            if (Find.TickManager.TicksGame % CheckInterval != 0) return;

            if (faction == null || (!restoresRelations && faction.HostileTo(Faction.OfPlayer)))
                Fail("USAC.Contract.Failed.Hostile");
            else if (TicksLeft <= 0)
                TimeUp();
            else
                ContractTick();
        }

        protected abstract void TimeUp();

        protected virtual void ContractTick() { }

        // 和解合约把负好感补回中立以上
        public static int GoodwillToGrant(Faction faction, int goodwill, bool restoresRelations)
        {
            return restoresRelations && faction != null && faction.PlayerGoodwill < 0
                ? goodwill - faction.PlayerGoodwill
                : goodwill;
        }

        protected void Fulfil()
        {
            Complete(GoodwillToGrant(faction, goodwill, restoresRelations).Named("GOODWILL"));
        }

        protected void Fail(string messageKey)
        {
            Messages.Message(messageKey.Translate(quest.name), MessageTypeDefOf.NegativeEvent);
            quest.End(QuestEndOutcome.Fail);
        }

        public override void Notify_FactionRemoved(Faction f)
        {
            if (faction == f) faction = null;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref faction, "faction");
            Scribe_References.Look(ref mapParent, "mapParent");
            Scribe_Values.Look(ref durationTicks, "durationTicks");
            Scribe_Values.Look(ref goodwill, "goodwill");
            Scribe_Values.Look(ref restoresRelations, "restoresRelations");
        }
    }
}
