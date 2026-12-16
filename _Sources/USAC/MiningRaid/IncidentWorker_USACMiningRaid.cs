using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace USAC
{
    // 定义盗米采矿突袭事件逻辑
    public class IncidentWorker_USACMiningRaid : IncidentWorker
    {
        #region 事件检查

        protected override bool CanFireNowSub(IncidentParms parms)
        {
            if (!base.CanFireNowSub(parms)) return false;

            Map map = (Map)parms.target;
            Faction usacFaction = Find.FactionManager.FirstFactionOfDef(USAC_FactionDefOf.USAC_Faction);
            if (usacFaction == null) return false;

            // 搜寻合理的采矿突袭落点
            return TryFindMiningLocation(map, out _);
        }

        #endregion

        #region 执行逻辑

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            Faction usacFaction = Find.FactionManager.FirstFactionOfDef(USAC_FactionDefOf.USAC_Faction);
            if (usacFaction == null) return false;

            // 锁定采矿机空投目标位置
            if (!TryFindMiningLocation(map, out IntVec3 miningLocation)) return false;

            ModExtension_MiningRaid ext = def.GetModExtension<ModExtension_MiningRaid>();
            if (ext == null)
            {
                Log.Error($"[USAC] {def.defName} has no ModExtension_MiningRaid.");
                return false;
            }

            SpawnMiningRig(map, miningLocation, ext.GenerateGuards(usacFaction, parms.points), usacFaction, parms.points);

            // 好感换取的补给箱，与护卫名单无关
            float goodwillFactor = Mathf.Clamp01(usacFaction.PlayerGoodwill / 100f);
            int totalSent = 0;
            foreach (MiningRaidGoodwillCrate entry in ext.goodwillCrates)
            {
                int count = GenMath.RoundRandom(parms.points * goodwillFactor / entry.pointsPerCrate);
                SendCrates(map, miningLocation, entry.crate, count, usacFaction, ref totalSent);
            }

            SendStandardLetter(parms, new TargetInfo(miningLocation, map));
            return true;
        }

        private void SendCrates(Map map, IntVec3 center, ThingDef crateDef, int count, Faction faction, ref int totalSent)
        {
            if (count <= 0) return;

            for (int i = 0; i < count; i++)
            {
                if (totalSent >= 20) break; // 硬性总额限制

                if (CellFinder.TryFindRandomCellNear(center, map, 6, c => c.Walkable(map) && !c.Roofed(map) && c.GetEdifice(map) == null, out IntVec3 cratePos))
                {
                    Thing crate = ThingMaker.MakeThing(crateDef);
                    crate.SetFaction(faction);

                    ThingDef skyfallerDef = DefDatabase<ThingDef>.GetNamed("USAC_CrateIncoming", false);
                    if (skyfallerDef != null)
                    {
                        Skyfaller skyfaller = (Skyfaller)ThingMaker.MakeThing(skyfallerDef);
                        skyfaller.innerContainer.TryAdd(crate);
                        GenSpawn.Spawn(skyfaller, cratePos, map);
                    }
                    else
                    {
                        ActiveTransporterInfo info = new ActiveTransporterInfo();
                        info.innerContainer.TryAdd(crate);
                        info.leaveSlag = true;
                        DropPodUtility.MakeDropPodAt(cratePos, map, info);
                    }
                    totalSent++;
                }
            }
        }

        #endregion

        #region 逻辑支持

        // 复用候选列表避免事件级分配
        private static readonly List<IntVec3> potentialCells = new List<IntVec3>(256);

        public static bool TryFindMiningLocation(Map map, out IntVec3 location)
        {
            DeepResourceGrid grid = map.deepResourceGrid;
            potentialCells.Clear();

            // 索引遍历避免转换开销
            int cellCount = map.cellIndices.NumGridCells;
            
            // 采样每十格检查一次
            int step = Mathf.Max(1, cellCount / 10000);
            
            for (int i = 0; i < cellCount; i += step)
            {
                IntVec3 cell = map.cellIndices.IndexToCell(i);
                
                // 资源优先快速检查条件
                if (grid.CountAt(cell) <= 0) continue;
                if (!cell.Walkable(map)) continue;
                if (cell.Roofed(map)) continue;
                if (cell.GetEdifice(map) != null) continue;
                
                potentialCells.Add(cell);
                
                // 找到足够候选就停止
                if (potentialCells.Count >= 50) break;
            }

            // 候选不足启动全图扫描
            if (potentialCells.Count < 10)
            {
                potentialCells.Clear();
                for (int i = 0; i < cellCount; i++)
                {
                    IntVec3 cell = map.cellIndices.IndexToCell(i);
                    if (grid.CountAt(cell) > 0 && cell.Walkable(map) && !cell.Roofed(map) && cell.GetEdifice(map) == null)
                    {
                        potentialCells.Add(cell);
                    }
                }
            }

            if (potentialCells.Count == 0)
            {
                location = IntVec3.Invalid;
                return false;
            }

            // 随机抽样验证放置可行性
            int maxAttempts = Mathf.Min(50, potentialCells.Count);
            for (int i = 0; i < maxAttempts; i++)
            {
                IntVec3 target = potentialCells.RandomElement();
                if (CanPlaceMiningRig(map, target))
                {
                    location = target;
                    return true;
                }
            }

            location = IntVec3.Invalid;
            return false;
        }

        private static bool CanPlaceMiningRig(Map map, IntVec3 center)
        {
            // 校验目标核心区平坦度
            CellRect rect = CellRect.CenteredOn(center, 2);
            foreach (IntVec3 cell in rect)
            {
                // 执行核心区物理冲突校验
                // 忽略植被与杂物放置干扰
                if (!cell.InBounds(map) || !cell.Walkable(map) || cell.Roofed(map)) return false;
                if (cell.GetEdifice(map) != null) return false;
            }
            return true;
        }

        private void SpawnMiningRig(Map map, IntVec3 location, List<Pawn> guards, Faction faction, float points)
        {
            ThingDef skyfallerDef = DefDatabase<ThingDef>.GetNamed("USAC_MiningRigIncoming", false);
            if (skyfallerDef == null) return;

            Skyfaller_MiningRigIncoming skyfaller = (Skyfaller_MiningRigIncoming)ThingMaker.MakeThing(skyfallerDef);
            skyfaller.SetGuards(guards, faction);
            skyfaller.SetRaid(def, points);
            GenSpawn.Spawn(skyfaller, location, map);
        }

        #endregion
    }
}
