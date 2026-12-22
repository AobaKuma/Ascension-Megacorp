using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace USAC
{
    public class ModExtension_ClusterShell : DefModExtension
    {
        public ThingDef submunition;
        public int count = 12;
        public float scatterRadius = 7f;
        // 距目标多远时在空中散开
        public float burstDistance = 30f;
        public SoundDef burstSound;
    }

    // 接近目标时在空中散布子弹药的炮弹
    public class Projectile_USACClusterShell : Projectile
    {
        protected override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            if (!Spawned) return;

            var ext = def.GetModExtension<ModExtension_ClusterShell>();
            if ((destination - ExactPosition).MagnitudeHorizontal() <= ext.burstDistance) Burst(ext);
        }

        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            if (blockedByShield) base.Impact(hitThing, true);
            else Burst(def.GetModExtension<ModExtension_ClusterShell>());
        }

        private void Burst(ModExtension_ClusterShell ext)
        {
            Map map = Map;
            Vector3 pos = ExactPosition;
            IntVec3 center = destination.ToIntVec3();
            IntVec3 spawnCell = pos.ToIntVec3().ClampInsideMap(map);

            FleckMaker.Static(pos, map, FleckDefOf.ExplosionFlash, 4f);
            FleckMaker.ThrowSmoke(pos, map, 2.5f);
            ext.burstSound?.PlayOneShot(new TargetInfo(spawnCell, map));

            int cells = GenRadial.NumCellsInRadius(ext.scatterRadius);
            for (int i = 0; i < ext.count; i++)
            {
                IntVec3 cell = (center + GenRadial.RadialPattern[Rand.Range(0, cells)]).ClampInsideMap(map);
                var bomblet = (Projectile)GenSpawn.Spawn(ext.submunition, spawnCell, map);
                bomblet.Launch(launcher, pos, cell, cell, ProjectileHitFlags.IntendedTarget);
            }
            Destroy();
        }
    }
}
