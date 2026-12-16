using RimWorld;
using Verse;

namespace USAC
{
    public class QuestPart_USACGoodwillReward : QuestPart_FactionGoodwillChange
    {
        public override string DescriptionPart => faction == null
            ? null
            : "USAC.Contract.GoodwillBonus".Translate(change, faction.Name).ToString();
    }
}
