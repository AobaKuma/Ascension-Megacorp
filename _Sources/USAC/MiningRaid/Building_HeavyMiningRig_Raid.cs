using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace USAC
{
    // 盗采事件专用：增援倒计时与舱内货箱
    // 租赁的采矿机没有 raidDef，以下逻辑全部不触发
    public partial class Building_HeavyMiningRig
    {
        private IncidentDef raidDef;
        private float raidPoints;

        // 下一波增援的序号
        private int nextWaveIndex;

        // 下一波增援到达时刻，-1 为未在倒计时
        private int nextWaveTick = -1;

        private ModExtension_MiningRaid RaidExt => raidDef?.GetModExtension<ModExtension_MiningRaid>();

        public bool ReinforcementsPending => nextWaveTick >= 0;

        public int TicksUntilReinforcements => Mathf.Max(0, nextWaveTick - Find.TickManager.TicksGame);

        public void SetRaid(IncidentDef incident, float points)
        {
            raidDef = incident;
            raidPoints = points;
        }

        private void ExposeRaidData()
        {
            Scribe_Defs.Look(ref raidDef, "raidDef");
            Scribe_Values.Look(ref raidPoints, "raidPoints");
            Scribe_Values.Look(ref nextWaveIndex, "nextWaveIndex");
            Scribe_Values.Look(ref nextWaveTick, "nextWaveTick", -1);
        }

        // 玩家攻击采矿机或其护卫后调用，只有第一次会启动倒计时
        public void Notify_AttackedByPlayer()
        {
            if (!Spawned || ReinforcementsPending || nextWaveIndex > 0 || extractionCountdown > 0) return;

            List<MiningRaidWave> waves = RaidExt?.reinforcements;
            if (waves.NullOrEmpty() || Faction == null || !Faction.HostileTo(Faction.OfPlayer)) return;

            nextWaveTick = Find.TickManager.TicksGame + waves[0].delayTicks;
            Find.LetterStack.ReceiveLetter(
                "USAC.MiningRaid.ReinforcementsCalled.Label".Translate(),
                "USAC.MiningRaid.ReinforcementsCalled.Text".Translate(Faction.Name, waves[0].delayTicks.ToStringTicksToPeriod()),
                LetterDefOf.ThreatSmall, this, Faction);
        }

        private void RaidTick()
        {
            if (!ReinforcementsPending || Find.TickManager.TicksGame < nextWaveTick) return;

            List<MiningRaidWave> waves = RaidExt?.reinforcements;
            nextWaveTick = -1;

            // 倒计时期间已和解或参数缺失则不再增援
            if (waves == null || nextWaveIndex >= waves.Count || Faction == null || !Faction.HostileTo(Faction.OfPlayer)) return;

            SpawnReinforcements(waves[nextWaveIndex]);
            nextWaveIndex++;
            if (nextWaveIndex < waves.Count)
                nextWaveTick = Find.TickManager.TicksGame + waves[nextWaveIndex].delayTicks;
        }

        private void SpawnReinforcements(MiningRaidWave wave)
        {
            float points = Mathf.Max(wave.minPoints, raidPoints * wave.pointsFactor);
            List<Pawn> mechs = ModExtension_MiningRaid.GenerateMechs(Faction, points, wave.options);
            if (mechs.Count == 0) return;

            IntVec3 center = DropCellFinder.FindRaidDropCenterDistant(Map);
            DropPodUtility.DropThingsNear(center, Map, mechs.Cast<Thing>(), leaveSlag: true, faction: Faction);
            LordMaker.MakeNewLord(Faction, new LordJob_AssaultColony(Faction, canKidnap: false, canSteal: false), Map, mechs);

            Find.LetterStack.ReceiveLetter(
                "USAC.MiningRaid.ReinforcementsArrived.Label".Translate(),
                "USAC.MiningRaid.ReinforcementsArrived.Text".Translate(Faction.Name),
                LetterDefOf.ThreatBig, new TargetInfo(center, Map), Faction);
        }

        // 原版 killedLeavingsPlayerHostile 对建筑无效：计算掉落时建筑已标记为销毁，敌对判定恒为否
        public override IEnumerable<ThingDefCountClass> GetAdditionalLeavings(DestroyMode mode)
        {
            IEnumerable<ThingDefCountClass> leavings = base.GetAdditionalLeavings(mode);
            ModExtension_MiningRaid ext = RaidExt;
            if (ext == null || Faction == null || !Faction.HostileTo(Faction.OfPlayer)) return leavings;
            return leavings.Concat(ext.hostileLeavings);
        }

        private void CancelReinforcements()
        {
            if (!ReinforcementsPending) return;
            nextWaveTick = -1;
            Messages.Message("USAC.MiningRaid.ReinforcementsCancelled".Translate(), new TargetInfo(Position, Map), MessageTypeDefOf.PositiveEvent);
        }

        // 采矿机移除后在原地弹出货箱
        private static void DropCargo(MiningRaidCargo cargo, Map map, IntVec3 center)
        {
            foreach (ThingDefCountClass entry in cargo.crates)
            {
                for (int i = 0; i < entry.count; i++)
                {
                    IntVec3 cell = GenRadial.RadialCellsAround(center, 12f, true)
                        .Where(c => CanPlaceCrate(entry.thingDef, c, map))
                        .DefaultIfEmpty(IntVec3.Invalid)
                        .First();
                    if (cell.IsValid)
                        GenSpawn.Spawn(entry.thingDef, cell, map);
                    else
                        Log.Warning($"[USAC] No room to drop {entry.thingDef.defName} near {center}.");
                }
            }
        }

        private static bool CanPlaceCrate(ThingDef crate, IntVec3 cell, Map map)
        {
            foreach (IntVec3 c in GenAdj.OccupiedRect(cell, Rot4.North, crate.size))
            {
                if (!c.InBounds(map) || !c.Standable(map) || c.GetEdifice(map) != null) return false;
            }
            return true;
        }

        private void AppendRaidInspectString(System.Text.StringBuilder sb)
        {
            MiningRaidCargo cargo = RaidExt?.CargoFor(raidPoints);
            if (cargo != null)
            {
                if (sb.Length > 0) sb.AppendLine();
                sb.Append("USAC.MiningRaid.Cargo".Translate(cargo.crates.Select(c => c.LabelCap.ToString()).ToCommaList()));
            }

            if (ReinforcementsPending)
            {
                if (sb.Length > 0) sb.AppendLine();
                sb.Append("USAC.MiningRaid.ReinforcementsIn".Translate(TicksUntilReinforcements.ToStringTicksToPeriod()));
            }
        }
    }
}
