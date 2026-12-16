using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace USAC
{
    // 采矿机增援倒计时显示
    public class Alert_USACReinforcements : Alert
    {
        private readonly List<Thing> rigs = new List<Thing>();

        private List<Thing> PendingRigs
        {
            get
            {
                rigs.Clear();
                foreach (Map map in Find.Maps)
                {
                    foreach (Thing thing in map.listerThings.ThingsOfDef(USAC_DefOf.USAC_HeavyMiningRig))
                    {
                        if (thing is Building_HeavyMiningRig { ReinforcementsPending: true })
                            rigs.Add(thing);
                    }
                }
                return rigs;
            }
        }

        public override AlertPriority Priority => AlertPriority.High;

        public override AlertReport GetReport() => AlertReport.CulpritsAre(PendingRigs);

        public override string GetLabel() => "USAC.Alert.Reinforcements.Label".Translate(TimeLeft());

        public override TaggedString GetExplanation() => "USAC.Alert.Reinforcements.Explanation".Translate(TimeLeft());

        private string TimeLeft()
        {
            int ticks = int.MaxValue;
            foreach (Thing rig in PendingRigs)
                ticks = Mathf.Min(ticks, ((Building_HeavyMiningRig)rig).TicksUntilReinforcements);
            return (ticks == int.MaxValue ? 0 : ticks).ToStringTicksToPeriod();
        }
    }
}
