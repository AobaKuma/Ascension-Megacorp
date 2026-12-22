using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace PAF_FireSupport
{
    public class DPICMCarrierExtension : DefModExtension
    {
        public ThingDef submunitionDef;

        public int submunitionCount = 36;

        public float scatterRadius = 5f;

        public float burstDistance = 40f;

        public float maxBurstFraction = 0.6f;

        public SoundDef burstSound;
    }

    public class Projectile_DPICMCarrier : Projectile
    {
        private bool burst;

        private DPICMCarrierExtension Ext => def.GetModExtension<DPICMCarrierExtension>();

        protected override void Tick()
        {
            base.Tick();
            CheckBurst();
        }

        protected override void TickInterval(int delta)
        {
            base.TickInterval(delta);
            CheckBurst();
        }

        private void CheckBurst()
        {
            if (!Spawned || burst || Ext == null)
            {
                return;
            }
            Vector3 pos = ExactPosition;
            float remaining = new Vector2(destination.x - pos.x, destination.z - pos.z).magnitude;
            float total = new Vector2(destination.x - origin.x, destination.z - origin.z).magnitude;
            if (remaining <= Mathf.Min(Ext.burstDistance, total * Ext.maxBurstFraction))
            {
                Burst(pos);
            }
        }

        protected override void Impact(Thing hitThing, bool blockedByShield = false)
        {
            if (!burst && Ext != null)
            {
                Burst(ExactPosition);
                return;
            }
            base.Impact(hitThing, blockedByShield);
        }

        private void Burst(Vector3 pos)
        {
            burst = true;
            Map map = Map;
            DPICMCarrierExtension ext = Ext;
            IntVec3 center = destination.ToIntVec3();
            IntVec3 spawnCell = pos.ToIntVec3();
            spawnCell.x = Mathf.Clamp(spawnCell.x, 0, map.Size.x - 1);
            spawnCell.z = Mathf.Clamp(spawnCell.z, 0, map.Size.z - 1);
            FleckMaker.Static(pos, map, FleckDefOf.ExplosionFlash, 4f);
            FleckMaker.ThrowSmoke(pos, map, 2.5f);
            ext.burstSound?.PlayOneShot(new TargetInfo(spawnCell, map));
            if (ext.submunitionDef != null)
            {
                for (int i = 0; i < ext.submunitionCount; i++)
                {
                    IntVec3 cell = ScatterCell(center, ext.scatterRadius, map);
                    if (GenSpawn.Spawn(ext.submunitionDef, spawnCell, map) is Projectile bomblet)
                    {
                        bomblet.Launch(launcher, pos, cell, cell, ProjectileHitFlags.IntendedTarget);
                    }
                }
            }
            Destroy();
        }

        private static IntVec3 ScatterCell(IntVec3 center, float radius, Map map)
        {
            Vector3 c = center.ToVector3Shifted();
            for (int attempt = 0; attempt < 10; attempt++)
            {
                float r = Mathf.Sqrt(Rand.Value) * radius;
                float angle = Rand.Range(0f, 360f) * Mathf.Deg2Rad;
                IntVec3 cell = new Vector3(c.x + Mathf.Cos(angle) * r, 0f, c.z + Mathf.Sin(angle) * r).ToIntVec3();
                if (cell.InBounds(map))
                {
                    return cell;
                }
            }
            return new IntVec3(Mathf.Clamp(center.x, 0, map.Size.x - 1), 0, Mathf.Clamp(center.z, 0, map.Size.z - 1));
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref burst, "burst", false);
        }
    }
}
