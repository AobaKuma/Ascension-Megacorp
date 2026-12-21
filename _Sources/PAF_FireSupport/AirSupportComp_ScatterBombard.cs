using Fortified;
using UnityEngine;
using Verse;

namespace PAF_FireSupport
{
    public class AirSupportComp_ScatterBombard : AirSupportComp
    {
        public ThingDef ProjectileDef;

        public float spreadRadius = 5f;

        public IntRange delayRange = new IntRange(120, 150);

        public IntRange delayRangeSound = new IntRange(20, 30);

        public IntRange burstCount = new IntRange(1, 2);

        public IntRange burstInterval = new IntRange(5, 20);

        public SoundDef soundDef;

        public override void DrawHighlight(Map map, IntVec3 callerPos, LocalTargetInfo target)
        {
            GenDraw.DrawRadiusRing(target.Cell, spreadRadius, Color.red);
        }

        public override void Trigger(AirSupportDef def, Thing triggerer, Map map, LocalTargetInfo target)
        {
            int delay = Find.TickManager.TicksGame + delayRange.RandomInRange;
            int count = burstCount.RandomInRange;
            int soundTick = Find.TickManager.TicksGame;
            for (int i = 0; i < count; i++)
            {
                GameComponent_CAS.AddData(new AirSupportData_LaunchProjectile
                {
                    projectileDef = ProjectileDef,
                    map = map,
                    target = RandomScatterCell(target.Cell, map),
                    triggerTick = delay,
                    triggerer = triggerer,
                    triggerFaction = triggerer?.Faction,
                    origin = def.tempOriginCache
                });
                int interval = burstInterval.RandomInRange;
                if (soundDef != null)
                {
                    GameComponent_CAS.AddData(new AirSupportData_Sound
                    {
                        soundDef = soundDef,
                        map = map,
                        target = def.tempOriginCache.ToIntVec3(),
                        triggerTick = soundTick + delayRangeSound.RandomInRange,
                        triggerer = triggerer,
                        triggerFaction = triggerer?.Faction
                    });
                }
                delay += interval;
                soundTick += interval;
            }
        }

        private IntVec3 RandomScatterCell(IntVec3 center, Map map)
        {
            Vector3 c = center.ToVector3Shifted();
            for (int attempt = 0; attempt < 10; attempt++)
            {
                float r = Mathf.Sqrt(Rand.Value) * spreadRadius;
                float angle = Rand.Range(0f, 360f) * Mathf.Deg2Rad;
                IntVec3 cell = new Vector3(c.x + Mathf.Cos(angle) * r, 0f, c.z + Mathf.Sin(angle) * r).ToIntVec3();
                if (cell.InBounds(map))
                {
                    return cell;
                }
            }
            return new IntVec3(Mathf.Clamp(center.x, 0, map.Size.x - 1), 0, Mathf.Clamp(center.z, 0, map.Size.z - 1));
        }
    }
}
