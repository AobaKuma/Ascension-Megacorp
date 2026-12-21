using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using USAC.InternalUI;
using Verse;

namespace PAF_FireSupport
{
    internal static class USACPatchBootstrap
    {
        public static void Apply(Type pageServicesType)
        {
            var harmony = new Harmony("peter.paf.firesupport.usac");
            MethodInfo drawMethod = AccessTools.Method(pageServicesType, "Draw");
            if (drawMethod == null)
            {
                Log.Warning("[PAF Fire Support] Could not locate USAC.InternalUI.Page_Services.Draw to patch.");
                return;
            }

            harmony.Patch(
                drawMethod,
                transpiler: new HarmonyMethod(typeof(USACPatchBootstrap), nameof(PageServices_Draw_Transpiler)));
            Log.Message("[PAF Fire Support] Patched USAC Corporate Services with Fire Support Contract card.");
        }

        private static IEnumerable<CodeInstruction> PageServices_Draw_Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var codes = new List<CodeInstruction>(instructions);
            MethodInfo leaseMethod = AccessTools.Method(typeof(Page_Services), "DrawLeaseConfigCard");
            MethodInfo ourCardMethod = AccessTools.Method(typeof(USAC_ServicesCard), nameof(USAC_ServicesCard.DrawFireSupportCard));

            bool patchedHeight = false;
            bool patchedCard = false;

            for (int i = 0; i < codes.Count; i++)
            {
                if (!patchedHeight && codes[i].opcode == OpCodes.Ldc_R4 && codes[i].operand is float f && Math.Abs(f - 550f) < 0.01f)
                {
                    codes[i].operand = 550f + USAC_ServicesCard.CardTotalHeight;
                    patchedHeight = true;
                }

                yield return codes[i];

                if (!patchedCard && leaseMethod != null && codes[i].Calls(leaseMethod))
                {
                    CodeInstruction loadYAddr = null;
                    CodeInstruction loadW = null;
                    for (int j = i - 1; j >= Math.Max(0, i - 10); j--)
                    {
                        if (codes[j].opcode == OpCodes.Ldloca_S || codes[j].opcode == OpCodes.Ldloca)
                        {
                            loadYAddr = new CodeInstruction(codes[j].opcode, codes[j].operand);
                            if (j + 1 < i)
                            {
                                loadW = new CodeInstruction(codes[j + 1].opcode, codes[j + 1].operand);
                            }
                            break;
                        }
                    }

                    if (loadYAddr != null && loadW != null)
                    {
                        yield return loadYAddr;
                        yield return loadW;
                        yield return new CodeInstruction(OpCodes.Call, ourCardMethod);
                        patchedCard = true;
                    }
                }
            }

            if (!patchedHeight || !patchedCard)
            {
                Log.Warning($"[PAF Fire Support] Page_Services.Draw transpiler incomplete (height={patchedHeight}, card={patchedCard}).");
            }
        }
    }

    internal static class USAC_ServicesCard
    {
        public const float CardHeight = 220f;
        public const float CardGap = 20f;
        public const float CardTotalHeight = CardHeight + CardGap;

        public static void DrawFireSupportCard(ref float y, float w)
        {
            var sub = GameComponent_PAFFireSupportSub.Instance;
            if (sub == null)
            {
                return;
            }

            int bonds = USACBridge.GetTotalBondsNearBeacons();
            bool locked = USACBridge.IsSystemLocked();

            PortalUIUtility.DrawBentoBox(new Rect(0f, y, w, CardHeight), (Rect box) =>
            {
                Rect inner = box.ContractedBy(20f);

                PortalUIUtility.DrawColoredLabel(
                    new Rect(inner.x, inner.y, inner.width - 260f, 28f),
                    "FIRE_SUPPORT_CONTRACT // FIRE SUPPORT SUBSCRIPTION",
                    PortalUIUtility.ColAccentCamo1,
                    GameFont.Small,
                    TextAnchor.UpperLeft);

                PortalUIUtility.DrawColoredLabel(
                    new Rect(inner.xMax - 260f, inner.y + 3f, 260f, 24f),
                    $"BONDS NEAR BEACONS: {bonds}  (₿{bonds * 1000:N0})",
                    bonds > 0 ? PortalUIUtility.ColTextActive : PortalUIUtility.ColTextMuted,
                    GameFont.Tiny,
                    TextAnchor.UpperRight);

                // BREAK BREAK BREAK
                PortalUIUtility.DrawColoredLabel(
                    new Rect(inner.x, inner.y + 30f, inner.width, 32f),
                    "Monthly orbital & artillery fire-support allocation contract (30-day cycle, billed in USAC bonds near trade beacons). Higher tiers raise daily Fire Support Points regeneration and maximum capacity.",
                    PortalUIUtility.ColTextActive,
                    GameFont.Tiny,
                    TextAnchor.UpperLeft);

                // BREAK BREAK BREAK
                float row3Y = inner.y + 68f;
                float row3H = 34f;
                float cancelW = 110f;
                float autoW = 145f;
                float ctrlGap = 8f;
                float statusW = inner.width - cancelW - autoW - ctrlGap * 2f;

                Rect statusRect = new Rect(inner.x, row3Y, statusW, row3H);
                Widgets.DrawBoxSolid(statusRect, new Color(0f, 0f, 0f, 0.25f));
                GUI.color = PortalUIUtility.ColBorder;
                Widgets.DrawBox(statusRect, 1);
                GUI.color = Color.white;

                string statusText = sub.tier > 0
                    ? $"ACTIVE: {GameComponent_PAFFireSupportSub.GetTierName(sub.tier).ToUpper()}  |  +{sub.GetRegenPerDay():0} FSP/DAY  |  MAX {sub.GetMaxFSP():0}  |  {sub.DaysRemaining():0.0} DAYS LEFT"
                    : "STATUS: NO ACTIVE CONTRACT  |  0 FSP/DAY  |  MAX 150 FSP";

                PortalUIUtility.DrawColoredLabel(
                    new Rect(statusRect.x + 10f, statusRect.y, statusRect.width - 16f, statusRect.height),
                    statusText,
                    sub.tier > 0 ? Color.white : PortalUIUtility.ColTextMuted,
                    GameFont.Tiny,
                    TextAnchor.MiddleLeft);

                Rect autoRect = new Rect(statusRect.xMax + ctrlGap, row3Y, autoW, row3H);
                if (PortalUIUtility.DrawTacticalButton(
                    autoRect,
                    (sub.autoRenew ? "ON" : "OFF") + " | AUTO-RENEW",
                    active: true,
                    font: GameFont.Tiny,
                    key: "paf_fsp_auto"))
                {
                    sub.autoRenew = !sub.autoRenew;
                }
                TooltipHandler.TipRegion(
                    autoRect,
                    "When ON, automatically consumes USAC bonds near trade beacons at the end of each 30-day cycle to renew your active tier. If bonds are insufficient, the contract lapses cleanly with no debt or credit penalty.");

                Rect cancelRect = new Rect(autoRect.xMax + ctrlGap, row3Y, cancelW, row3H);
                if (PortalUIUtility.DrawTacticalButton(
                    cancelRect,
                    "CANCEL",
                    active: sub.tier > 0,
                    font: GameFont.Tiny,
                    key: "paf_fsp_cancel"))
                {
                    sub.Cancel();
                }
                TooltipHandler.TipRegion(
                    cancelRect,
                    sub.tier > 0
                        ? "Immediately cancel your active Fire Support Contract (drops to 0 FSP/day, 150 Max FSP)."
                        : "No active contract to cancel.");

                // BREAK BREAK BREAK
                float row4Y = inner.y + 114f;
                float btnH = 62f;
                float btnGap = 10f;
                float btnW = (inner.width - btnGap * 3f) / 4f;

                for (int t = 1; t <= 4; t++)
                {
                    string name = GameComponent_PAFFireSupportSub.GetTierName(t).ToUpper();
                    int cost = GameComponent_PAFFireSupportSub.GetCostForTier(t);
                    float regen = GameComponent_PAFFireSupportSub.GetRegenForTier(t);
                    float max = GameComponent_PAFFireSupportSub.GetMaxForTier(t);
                    bool isCurrent = sub.tier == t;
                    bool canAfford = !locked && bonds >= cost;

                    Rect btnRect = new Rect(inner.x + (t - 1) * (btnW + btnGap), row4Y, btnW, btnH);
                    string prefix = isCurrent ? "★ " : "";
                    string label = $"{prefix}{name}  {cost}B\n+{regen:0}/day  |  {max:0} MAX";

                    if (PortalUIUtility.DrawTacticalButton(
                        btnRect,
                        label,
                        active: canAfford,
                        font: GameFont.Tiny,
                        key: $"paf_fsp_tier_{t}"))
                    {
                        sub.Subscribe(t);
                    }

                    if (isCurrent)
                    {
                        GUI.color = PortalUIUtility.ColAccentCamo1;
                        Widgets.DrawBox(btnRect, 2);
                        GUI.color = Color.white;
                    }

                    string actionHint = locked
                        ? "Unavailable: USAC corporate access is locked due to debt default."
                        : (bonds < cost
                            ? $"Need {cost} USAC bonds near trade beacons (currently {bonds})."
                            : (isCurrent
                                ? $"Click to renew {name} immediately for a fresh 30-day cycle ({cost} bonds)."
                                : $"Click to subscribe / switch to {name} immediately for 30 days ({cost} bonds)."));

                    TooltipHandler.TipRegion(
                        btnRect,
                        $"{name} TIER — {cost} USAC Bonds / 30 days (₿{cost * 1000:N0})\nRegeneration: +{regen:0} FSP/day\nMax Pool: {max:0} FSP\n\n{actionHint}");
                }
            }, clickable: false);

            y += CardTotalHeight;
        }
    }
}
