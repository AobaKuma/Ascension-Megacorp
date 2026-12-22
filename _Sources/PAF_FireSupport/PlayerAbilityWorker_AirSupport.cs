using System.Linq;
using Fortified;
using PlayerAbilityFramework;
using RimWorld;
using Verse;

namespace PAF_FireSupport
{
    public class PlayerAbilityWorker_AirSupport : PlayerAbilityWorker_LocalTarget
    {
        public override AcceptanceReport CanCast(PlayerAbilityCastContext context)
        {
            AcceptanceReport baseReport = base.CanCast(context);
            if (!baseReport.Accepted)
            {
                return baseReport;
            }

            AirSupportModExtension ext = context.Def.GetModExtension<AirSupportModExtension>();
            if (ext == null || ext.airSupportDef == null)
            {
                return "Missing AirSupportModExtension or airSupportDef.";
            }

            Map map = context.Map;
            if (map == null)
            {
                return "PAF_RequiresMap".Translate();
            }

            if (ext.disallowUnderground && map.generatorDef != null && map.generatorDef.isUnderground)
            {
                return "Fire support cannot reach underground maps.";
            }

            if (ext.requiredResearch != null && !ext.requiredResearch.IsFinished)
            {
                return "Requires research: " + ext.requiredResearch.LabelCap;
            }

            if (ext.requireCommsConsole && FindPoweredCommsConsole(map) == null)
            {
                return "Requires a powered comms console on this map.";
            }

            if (ext.silverCost > 0 && CountAvailableSilver(map) < ext.silverCost)
            {
                return "Requires " + ext.silverCost + " silver on this map.";
            }

            return AcceptanceReport.WasAccepted;
        }

        public override TargetingParameters GetTargetingParameters(PlayerAbilityCastContext context)
        {
            if (context.Def.targetingParameters != null)
            {
                return context.Def.targetingParameters;
            }

            return new TargetingParameters
            {
                canTargetLocations = true,
                canTargetSelf = true,
                canTargetPawns = true,
                canTargetBuildings = true,
                canTargetItems = true,
                canTargetFires = true
            };
        }

        public override AcceptanceReport CanTarget(PlayerAbilityCastContext context)
        {
            AcceptanceReport baseReport = base.CanTarget(context);
            if (!baseReport.Accepted)
            {
                return baseReport;
            }

            Map map = context.Map;
            if (map == null || !context.HasTarget || !context.Target.Cell.InBounds(map))
            {
                return "Choose a valid target cell.";
            }

            AirSupportModExtension ext = context.Def.GetModExtension<AirSupportModExtension>();
            IntVec3 cell = context.Target.Cell;

            if (ext != null && ext.disallowFogged && cell.Fogged(map))
            {
                return "Cannot target fogged areas.";
            }

            if (ext != null && ext.disallowThickRoof)
            {
                RoofDef roof = cell.GetRoof(map);
                if (roof != null && roof.isThickRoof)
                {
                    return "Cannot target under overhead mountain.";
                }
            }

            return AcceptanceReport.WasAccepted;
        }

        public override void Apply(PlayerAbilityCastContext context)
        {
            AirSupportModExtension ext = context.Def.GetModExtension<AirSupportModExtension>();
            Map map = context.Map;
            if (ext == null || ext.airSupportDef == null || map == null || !context.HasTarget)
            {
                Log.Error("[PAF_FireSupport] Invalid cast context or missing airSupportDef for " + context.Def.defName);
                return;
            }

            if (ext.silverCost > 0)
            {
                ConsumeSilver(map, ext.silverCost);
            }

            Thing triggerer = FindTriggerer(map);
            ext.airSupportDef.Trigger(triggerer, map, context.Target);

            string msg = !string.IsNullOrEmpty(ext.inboundMessage)
                ? ext.inboundMessage
                : context.Def.LabelCap + " inbound on target coordinates.";
            Messages.Message(msg, new TargetInfo(context.Target.Cell, map), MessageTypeDefOf.NeutralEvent, historical: false);
        }

        private static Building_CommsConsole FindPoweredCommsConsole(Map map)
        {
            foreach (Building b in map.listerBuildings.allBuildingsColonist)
            {
                if (b is Building_CommsConsole console && console.CanUseCommsNow)
                {
                    return console;
                }
            }
            return null;
        }

        private static Thing FindTriggerer(Map map)
        {
            Building_CommsConsole console = FindPoweredCommsConsole(map);
            if (console != null)
            {
                return console;
            }

            Pawn playerPawn = map.mapPawns.FreeColonistsSpawned.FirstOrDefault()
                ?? map.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer).FirstOrDefault();
            if (playerPawn != null)
            {
                return playerPawn;
            }

            Building anyBuilding = map.listerBuildings.allBuildingsColonist.FirstOrDefault();
            if (anyBuilding != null)
            {
                return anyBuilding;
            }

            foreach (Map otherMap in Find.Maps)
            {
                if (otherMap == map) continue;
                Thing fallback = (Thing)FindPoweredCommsConsole(otherMap)
                    ?? (Thing)otherMap.mapPawns.FreeColonistsSpawned.FirstOrDefault()
                    ?? (Thing)otherMap.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer).FirstOrDefault()
                    ?? (Thing)otherMap.listerBuildings.allBuildingsColonist.FirstOrDefault();
                if (fallback != null)
                {
                    return fallback;
                }
            }

            return null;
        }

        private static int CountAvailableSilver(Map map)
        {
            int total = 0;
            foreach (Thing t in map.listerThings.ThingsOfDef(ThingDefOf.Silver))
            {
                if (!t.Position.Fogged(map))
                {
                    total += t.stackCount;
                }
            }
            return total;
        }

        private static void ConsumeSilver(Map map, int amount)
        {
            int remaining = amount;
            var stacks = map.listerThings.ThingsOfDef(ThingDefOf.Silver)
                .Where(t => !t.Position.Fogged(map))
                .ToList();

            foreach (Thing stack in stacks)
            {
                if (remaining <= 0)
                {
                    break;
                }
                int take = stack.stackCount >= remaining ? remaining : stack.stackCount;
                stack.SplitOff(take).Destroy();
                remaining -= take;
            }
        }
    }
}
