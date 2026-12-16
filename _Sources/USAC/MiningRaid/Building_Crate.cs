using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI;

namespace USAC
{
    // 定义物资箱建筑逻辑类
    public class Building_Crate : Building
    {
        public override IEnumerable<FloatMenuOption> GetFloatMenuOptions(Pawn selPawn)
        {
            foreach (var opt in base.GetFloatMenuOptions(selPawn)) yield return opt;

            string label = "USAC_OpenCrate".Translate();
            if (!selPawn.CanReach(this, PathEndMode.Touch, Danger.Deadly))
            {
                yield return new FloatMenuOption(label + ": " + "NoPath".Translate().CapitalizeFirst(), null);
                yield break;
            }
            if (!selPawn.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation))
            {
                yield return new FloatMenuOption(label + ": " + "Incapable".Translate().CapitalizeFirst(), null);
                yield break;
            }
            yield return FloatMenuUtility.DecoratePrioritizedTask(new FloatMenuOption(label, delegate
            {
                selPawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(USAC_DefOf.USAC_OpenCrate, this), JobTag.Misc);
            }), selPawn, this);
        }

        public void Open()
        {
            Map map = Map;
            IntVec3 pos = Position;
            Rot4 rot = Rotation;

            // 获取物资表数据扩展
            CrateExtension ext = def.GetModExtension<CrateExtension>();

            // 先移除原箱，否则空箱生成时会再次销毁它
            Destroy();

            if (ext != null)
            {
                // 执行内容物资生成逻辑
                foreach (var group in RollGroups(ext))
                {
                    if (group.AvailableItems.TryRandomElementByWeight(i => i.weight, out CrateLootItem item))
                        SpawnLoot(map, pos, item);
                }

                // 执行空箱建筑替换逻辑
                if (ext.emptyDef != null)
                {
                    Thing emptyCrate = ThingMaker.MakeThing(ext.emptyDef);
                    GenSpawn.Spawn(emptyCrate, pos, map, rot);
                }
            }

            Messages.Message("USAC_CrateOpened".Translate(), new TargetInfo(pos, map), MessageTypeDefOf.PositiveEvent);
        }

        private static List<CrateLootGroup> RollGroups(CrateExtension ext)
        {
            var available = ext.lootGroups.Where(g => g.AvailableItems.Any());
            if (!ext.pickOne)
                return available.Where(g => Rand.Chance(g.chance)).ToList();

            var picked = new List<CrateLootGroup>();
            if (available.TryRandomElementByWeight(g => g.chance, out CrateLootGroup group))
                picked.Add(group);
            return picked;
        }

        private void SpawnLoot(Map map, IntVec3 pos, CrateLootItem loot)
        {
            ThingDef lootDef = DefDatabase<ThingDef>.GetNamedSilentFail(loot.thingDef);
            if (lootDef == null) return;

            int count = Rand.RangeInclusive(loot.minCount, loot.maxCount);
            if (count <= 0) return;

            while (count > 0)
            {
                Thing thing = ThingMaker.MakeThing(lootDef, GenStuff.DefaultStuffFor(lootDef));
                thing.stackCount = System.Math.Min(count, lootDef.stackLimit);
                count -= thing.stackCount;

                CompQuality quality = thing.TryGetComp<CompQuality>();
                if (quality != null && quality.Quality < loot.minQuality)
                    quality.SetQuality(loot.minQuality, ArtGenerationContext.Outsider);

                GenPlace.TryPlaceThing(thing, pos, map, ThingPlaceMode.Near);
            }
        }
    }
}
