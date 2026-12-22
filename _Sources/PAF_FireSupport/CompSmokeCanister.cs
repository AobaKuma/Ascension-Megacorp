using RimWorld;
using Verse;

namespace PAF_FireSupport
{
    public class CompProperties_SmokeCanister : CompProperties
    {
        public int durationTicks = 2100;
        public int emitIntervalTicks = 60;
        public float smokeRadius = 3.5f;
        public int gasAmount = 255;
        public GasType gasType = GasType.BlindSmoke;

        public CompProperties_SmokeCanister()
        {
            compClass = typeof(CompSmokeCanister);
        }
    }

    public class CompSmokeCanister : ThingComp
    {
        private int ticksElapsed;

        public CompProperties_SmokeCanister Props => (CompProperties_SmokeCanister)props;

        public override void CompTick()
        {
            base.CompTick();
            if (!parent.Spawned || parent.Map == null) return;
            ticksElapsed++;
            if (ticksElapsed >= Props.durationTicks)
            {
                parent.Destroy(DestroyMode.Vanish);
                return;
            }
            int interval = Props.emitIntervalTicks < 1 ? 1 : Props.emitIntervalTicks;
            if (ticksElapsed % interval != 0) return;
            Map map = parent.Map;
            foreach (IntVec3 cell in GenRadial.RadialCellsAround(parent.Position, Props.smokeRadius, true))
            {
                if (!cell.InBounds(map) || cell.Impassable(map)) continue;
                GasUtility.AddGas(cell, map, Props.gasType, Props.gasAmount);
            }
            if (Props.gasType == GasType.BlindSmoke)
                FleckMaker.ThrowSmoke(parent.DrawPos, map, 1.2f);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref ticksElapsed, "ticksElapsed", 0);
        }
    }
}
