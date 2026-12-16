using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace USAC
{
    // 一波增援的参数
    public class MiningRaidWave
    {
        public int delayTicks = 5000; // 距离上一阶段的时间
        public float pointsFactor = 0.25f;
        public float minPoints = 160f;
        public List<PawnGenOption> options = new List<PawnGenOption>();
    }

    // 舱内货箱档位，取 minPoints 不超过袭击点数的最高一档
    public class MiningRaidCargo
    {
        public float minPoints;
        public List<ThingDefCountClass> crates = new List<ThingDefCountClass>();
    }

    // 好感换箱：袭击点数 × 好感比例，每满 pointsPerCrate 给一箱
    public class MiningRaidGoodwillCrate
    {
        public ThingDef crate;
        public float pointsPerCrate = 1500f;
    }

    // 盗采事件参数，挂在 IncidentDef 上
    public class ModExtension_MiningRaid : DefModExtension
    {
        public float guardPointsFactor = 0.2f;
        public FloatRange guardPointsRange = new FloatRange(160f, 800f);
        public List<PawnGenOption> guardOptions = new List<PawnGenOption>();
        public List<MiningRaidWave> reinforcements = new List<MiningRaidWave>();
        public List<MiningRaidCargo> cargo = new List<MiningRaidCargo>();
        public List<ThingDefCountClass> hostileLeavings = new List<ThingDefCountClass>();
        public List<MiningRaidGoodwillCrate> goodwillCrates = new List<MiningRaidGoodwillCrate>();

        public List<Pawn> GenerateGuards(Faction faction, float raidPoints)
        {
            return GenerateMechs(faction, guardPointsRange.ClampToRange(raidPoints * guardPointsFactor), guardOptions);
        }

        public MiningRaidCargo CargoFor(float raidPoints)
        {
            MiningRaidCargo best = null;
            foreach (MiningRaidCargo tier in cargo)
            {
                if (raidPoints >= tier.minPoints && (best == null || tier.minPoints > best.minPoints))
                    best = tier;
            }
            return best;
        }

        public static List<Pawn> GenerateMechs(Faction faction, float points, List<PawnGenOption> options)
        {
            var mechs = new List<Pawn>();
            while (options.TryRandomElementByWeight(o => o.kind.combatPower <= points ? o.selectionWeight : 0f, out PawnGenOption chosen))
            {
                mechs.Add(PawnGenerator.GeneratePawn(chosen.kind, faction));
                points -= Mathf.Max(1f, chosen.kind.combatPower);
            }
            return mechs;
        }
    }
}
