using RimWorld;
using RimWorld.QuestGen;

namespace USAC
{
    // 任务完成时给予固定的 USAC 好感，并写进任务说明
    public class QuestNode_USAC_GoodwillReward : QuestNode
    {
        public SlateRef<int> change;

        protected override bool TestRunInt(Slate slate) => true;

        protected override void RunInt()
        {
            QuestGen.quest.AddPart(new QuestPart_USACGoodwillReward
            {
                inSignal = QuestGen.slate.Get<string>("inSignal"),
                faction = GoodwillPerks.UsacFaction,
                change = change.GetValue(QuestGen.slate)
            });
        }
    }
}
