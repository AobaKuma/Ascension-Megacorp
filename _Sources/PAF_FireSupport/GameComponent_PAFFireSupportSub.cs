using System;
using RimWorld;
using Verse;

namespace PAF_FireSupport
{
    public class GameComponent_PAFFireSupportSub : GameComponent
    {
        public const int TicksPerDay = 60000;
        public const int CycleDays = 30;
        public const int CycleTicks = CycleDays * TicksPerDay;
        private const int CheckIntervalTicks = 250;

        public static readonly string[] TierNames = { "None", "Basic", "Tactical", "Priority", "Executive" };
        public static readonly float[] TierRegenPerDay = { 0f, 25f, 50f, 75f, 100f };
        public static readonly float[] TierMaxFSP = { 150f, 175f, 200f, 225f, 250f };
        public static readonly int[] TierBondCost = { 0, 2, 4, 7, 12 };

        public int tier = 0;
        public int expireTick = -1;
        public bool autoRenew = true;

        public static GameComponent_PAFFireSupportSub Instance =>
            Current.Game?.GetComponent<GameComponent_PAFFireSupportSub>();

        public GameComponent_PAFFireSupportSub(Game game)
        {
        }

        public static string GetTierName(int t) =>
            (t >= 0 && t < TierNames.Length) ? TierNames[t] : TierNames[0];

        public static float GetRegenForTier(int t) =>
            (t >= 0 && t < TierRegenPerDay.Length) ? TierRegenPerDay[t] : TierRegenPerDay[0];

        public static float GetMaxForTier(int t) =>
            (t >= 0 && t < TierMaxFSP.Length) ? TierMaxFSP[t] : TierMaxFSP[0];

        public static int GetCostForTier(int t) =>
            (t >= 0 && t < TierBondCost.Length) ? TierBondCost[t] : 0;

        public float GetRegenPerDay() => GetRegenForTier(tier);

        public float GetMaxFSP() => GetMaxForTier(tier);

        public float DaysRemaining()
        {
            if (tier <= 0 || expireTick <= 0 || Find.TickManager == null)
            {
                return 0f;
            }
            int remaining = expireTick - Find.TickManager.TicksGame;
            return remaining > 0 ? remaining / (float)TicksPerDay : 0f;
        }

        public bool Subscribe(int newTier)
        {
            if (newTier < 1 || newTier >= TierNames.Length || !USACIntegration.IsUsacActive)
            {
                return false;
            }

            if (USACBridge.IsSystemLocked())
            {
                Messages.Message("USAC corporate interface access is locked due to debt default.", MessageTypeDefOf.RejectInput, false);
                return false;
            }

            int cost = GetCostForTier(newTier);
            if (!USACBridge.TryConsumeBondsNearBeacons(cost))
            {
                int avail = USACBridge.GetTotalBondsNearBeacons();
                Messages.Message($"Insufficient USAC bonds near trade beacons ({avail}/{cost} required).", MessageTypeDefOf.RejectInput, false);
                return false;
            }

            tier = newTier;
            expireTick = Find.TickManager.TicksGame + CycleTicks;
            autoRenew = true;

            Messages.Message(
                $"USAC Fire Support Contract activated: {GetTierName(tier)} (+{GetRegenPerDay():0} FSP/day, {GetMaxFSP():0} Max FSP) for {CycleDays} days ({cost} bonds consumed).",
                MessageTypeDefOf.PositiveEvent,
                false);
            return true;
        }

        public void Cancel()
        {
            if (tier <= 0)
            {
                return;
            }

            string oldName = GetTierName(tier);
            tier = 0;
            expireTick = -1;
            autoRenew = false;

            Messages.Message(
                $"USAC Fire Support Contract ({oldName}) cancelled. Fire Support Points regeneration stopped (0 FSP/day, 150 Max FSP).",
                MessageTypeDefOf.NeutralEvent,
                false);
        }

        public override void GameComponentTick()
        {
            if (!USACIntegration.IsUsacActive || tier <= 0 || expireTick <= 0)
            {
                return;
            }

            int now = Find.TickManager.TicksGame;
            if (now % CheckIntervalTicks != 0 || now < expireTick)
            {
                return;
            }

            string oldName = GetTierName(tier);
            int cost = GetCostForTier(tier);

            if (autoRenew && !USACBridge.IsSystemLocked() && USACBridge.TryConsumeBondsNearBeacons(cost))
            {
                expireTick = now + CycleTicks;
                Messages.Message(
                    $"USAC Fire Support Contract ({oldName}) auto-renewed for {CycleDays} days ({cost} USAC bonds consumed).",
                    MessageTypeDefOf.PositiveEvent,
                    false);
                return;
            }

            bool triedAuto = autoRenew;
            tier = 0;
            expireTick = -1;
            autoRenew = false;

            if (triedAuto)
            {
                Find.LetterStack.ReceiveLetter(
                    "Fire Support Contract Lapsed",
                    $"Your USAC Fire Support Contract ({oldName}) could not auto-renew because fewer than {cost} USAC bonds were available near orbital trade beacons (or corporate access is locked).\n\nFire Support Points regeneration has dropped to 0 FSP/day (150 Max FSP). No debt or credit penalty was incurred.",
                    LetterDefOf.NegativeEvent);
            }
            else
            {
                Find.LetterStack.ReceiveLetter(
                    "Fire Support Contract Expired",
                    $"Your {CycleDays}-day USAC Fire Support Contract ({oldName}) has expired.\n\nFire Support Points regeneration has dropped to 0 FSP/day (150 Max FSP). You can renew anytime in the USAC Corporate Services terminal.",
                    LetterDefOf.NeutralEvent);
            }
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref tier, "tier", 0);
            Scribe_Values.Look(ref expireTick, "expireTick", -1);
            Scribe_Values.Look(ref autoRenew, "autoRenew", true);

            if (tier < 0 || tier >= TierNames.Length)
            {
                tier = 0;
                expireTick = -1;
            }
        }
    }
}
