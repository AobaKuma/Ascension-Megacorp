using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace USAC
{
    // 采矿授权：投放采矿机，期间引来袭击，到期分成
    public class QuestPart_USACMining : QuestPart_USACContract
    {
        private const float MinAttackPoints = 100f;

        private Building_HeavyMiningRig rig;
        private int nextAttack;

        private ModExtension_USACContract Contract => quest.root?.GetModExtension<ModExtension_USACContract>();

        public override IEnumerable<GlobalTargetInfo> QuestLookTargets
        {
            get
            {
                foreach (GlobalTargetInfo target in base.QuestLookTargets) yield return target;
                if (rig != null && rig.Spawned) yield return rig;
            }
        }

        public static bool ActiveOn(Map map)
        {
            return QuestUtility.GetAllQuestPartsOfType<QuestPart_USACMining>().Any(p => p.mapParent == map.Parent);
        }

        protected override void Enable(SignalArgs receivedArgs)
        {
            base.Enable(receivedArgs);

            Map map = mapParent?.Map;
            if (map == null || !IncidentWorker_USACMiningRaid.TryFindMiningLocation(map, out IntVec3 cell)) return;

            rig = (Building_HeavyMiningRig)ThingMaker.MakeThing(USAC_DefOf.USAC_HeavyMiningRig);
            rig.SetFaction(faction);
            rig.underContract = true;
            // 由合约决定离场时间，租期只作保险
            rig.SetLease(durationTicks + GenDate.TicksPerDay, false);

            var skyfaller = (Skyfaller_MiningRigIncoming)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("USAC_MiningRigIncoming"));
            skyfaller.SetRig(rig);
            GenSpawn.Spawn(skyfaller, cell, map);
            Messages.Message("USAC.Contract.Mining.Arriving".Translate(), new TargetInfo(cell, map), MessageTypeDefOf.NeutralEvent);
        }

        protected override void ContractTick()
        {
            if (rig.DestroyedOrNull())
            {
                Fail("USAC.Contract.Failed.RigLost");
                return;
            }
            ModExtension_USACContract contract = Contract;
            if (contract == null || !rig.Spawned || nextAttack >= contract.attacks.Count) return;
            if (Progress < contract.attacks[nextAttack].atFraction) return;

            LaunchAttack(contract.attacks[nextAttack]);
            nextAttack++;
        }

        protected override void TimeUp()
        {
            if (rig.DestroyedOrNull() || !rig.Spawned)
            {
                Fail("USAC.Contract.Failed.RigLost");
                return;
            }
            rig.FinishContract(Contract?.mineralShare ?? 0f);
            Fulfil();
        }

        // 合约中止时采矿机直接撤离，不留矿物
        public override void Cleanup()
        {
            base.Cleanup();
            if (rig != null && rig.Spawned) rig.FinishContract(0f);
        }

        private void LaunchAttack(USACContractAttack attack)
        {
            if (!Find.Storyteller.difficulty.allowBigThreats) return;

            IncidentParms parms = StorytellerUtility.DefaultParmsNow(IncidentCategoryDefOf.ThreatBig, rig.Map);
            parms.points = Mathf.Max(MinAttackPoints, parms.points * attack.pointsFactor);
            parms.faction = FindAttacker(parms.points);
            if (parms.faction == null) return;

            parms.forced = true;
            parms.raidStrategy = RaidStrategyDefOf.ImmediateAttack;
            parms.raidArrivalMode = PawnsArrivalModeDefOf.EdgeWalkIn;
            parms.attackTargets = new List<Thing> { rig };
            if (IncidentDefOf.RaidEnemy.Worker.TryExecute(parms))
                Messages.Message("USAC.Contract.Mining.Attacked".Translate(parms.faction.Name), rig, MessageTypeDefOf.ThreatBig);
        }

        // 必须同时与玩家和 USAC 敌对，否则不会攻击采矿机
        private Faction FindAttacker(float points)
        {
            return Find.FactionManager.AllFactionsVisible
                .Where(f => !f.IsPlayer && !f.defeated && !f.temporary && f.def.humanlikeFaction
                    && f.HostileTo(Faction.OfPlayer) && f.HostileTo(faction)
                    && f.def.pawnGroupMakers != null && f.def.pawnGroupMakers.Any(m => m.kindDef == PawnGroupKindDefOf.Combat)
                    && points >= f.def.MinPointsToGeneratePawnGroup(PawnGroupKindDefOf.Combat))
                .RandomElementWithFallback(Faction.OfMechanoids);
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref rig, "rig");
            Scribe_Values.Look(ref nextAttack, "nextAttack");
        }
    }
}
