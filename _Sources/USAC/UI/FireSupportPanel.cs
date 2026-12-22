using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using static USAC.InternalUI.PortalUIUtility;

namespace USAC.InternalUI
{
    // 服务页的火力支援区块：合约卡与可呼叫的打击
    public class FireSupportPanel
    {
        #region 字段
        private const int BondRefreshFrames = 30;
        private const float ContractHeight = 232f;
        private const float MissionHeight = 64f;
        private const float Gap = 10f;
        private const int Columns = 3;

        private static List<USACFireMissionDef> missions;

        // 信标扫描较慢，隔帧刷新
        private int bondsOwned;
        private int bondsFrame = -BondRefreshFrames;

        private static List<USACFireMissionDef> Missions => missions ??= DefDatabase<USACFireMissionDef>.AllDefsListForReading
            .OrderBy(d => d.displayOrder).ToList();

        public static float Height => ContractHeight + Gap
            + Mathf.CeilToInt((float)Missions.Count / Columns) * (MissionHeight + Gap) + Gap;
        #endregion

        #region 公共方法
        public void Draw(ref float y, float w, Dialog_USACPortal parent)
        {
            var comp = GameComponent_USACFireSupport.Instance;
            if (comp == null) return;

            Map map = Find.CurrentMap;
            if (Time.frameCount - bondsFrame >= BondRefreshFrames)
            {
                bondsOwned = DebtBondOperations.GetBondCountNearBeacons(map);
                bondsFrame = Time.frameCount;
            }

            DrawBentoBox(new Rect(0, y, w, ContractHeight), box => DrawContract(box.ContractedBy(20), comp, map), false);
            float gridY = y + ContractHeight + Gap;

            float cardW = (w - Gap * (Columns - 1)) / Columns;
            for (int i = 0; i < Missions.Count; i++)
            {
                DrawMission(new Rect(i % Columns * (cardW + Gap), gridY + i / Columns * (MissionHeight + Gap), cardW, MissionHeight),
                    Missions[i], comp, map, parent);
            }
            y += Height;
        }
        #endregion

        #region 私有方法
        private void DrawContract(Rect inner, GameComponent_USACFireSupport comp, Map map)
        {
            DrawColoredLabel(new Rect(inner.x, inner.y, inner.width - 200, 26), "USAC.FireSupport.Title".Translate(), ColAccentCamo1);
            DrawColoredLabel(new Rect(inner.xMax - 200, inner.y + 3, 200, 22), "USAC.FireSupport.Bonds".Translate(bondsOwned),
                ColTextMuted, GameFont.Tiny, TextAnchor.UpperRight);
            DrawColoredLabel(new Rect(inner.x, inner.y + 30, inner.width, 40), "USAC.FireSupport.Desc".Translate(), ColTextActive, GameFont.Tiny);

            // 合约状态与点数
            FireSupportTier current = comp.Tier;
            string status = current == null
                ? "USAC.FireSupport.Status.None".Translate(Mathf.FloorToInt(comp.Points))
                : "USAC.FireSupport.Status.Active".Translate(current.Label, comp.TicksLeft.ToStringTicksToPeriod(),
                    Mathf.FloorToInt(comp.Points), current.maxPoints.ToString("F0"), current.pointsPerDay.ToString("F0"));
            DrawColoredLabel(new Rect(inner.x, inner.y + 78, inner.width - 160, 30), status,
                current != null ? Color.white : ColTextMuted, GameFont.Tiny, TextAnchor.MiddleLeft);

            Rect autoR = new(inner.xMax - 150, inner.y + 78, 150, 30);
            if (DrawTacticalButton(autoR, (comp.autoRenew ? "ON" : "OFF") + " | AUTO", true, GameFont.Tiny, "firesupport_auto"))
                comp.autoRenew = !comp.autoRenew;
            Verse.TooltipHandler.TipRegion(autoR, "USAC.FireSupport.AutoRenewTip".Translate());

            // 等级按钮
            FireSupportTier[] tiers = GameComponent_USACFireSupport.Tiers;
            float btnW = (inner.width - Gap * (tiers.Length - 1)) / tiers.Length;
            for (int i = 0; i < tiers.Length; i++)
            {
                FireSupportTier tier = tiers[i];
                Rect r = new(inner.x + i * (btnW + Gap), inner.yMax - 70, btnW, 70);
                string reason = GameComponent_USACFireSupport.SubscribeRejectReason(tier, bondsOwned);
                string label = "USAC.FireSupport.TierButton".Translate(tier.Label, tier.bondCost,
                    tier.pointsPerDay.ToString("F0"), tier.maxPoints.ToString("F0"));
                if (DrawTacticalButton(r, label, reason == null, GameFont.Tiny, "firesupport_" + tier.key))
                    ConfirmSubscribe(tier, comp, map);
                if (tier == current)
                {
                    GUI.color = Color.white;
                    Widgets.DrawBox(r, 2);
                }
                if (reason != null) Verse.TooltipHandler.TipRegion(r, reason);
            }
        }

        private void ConfirmSubscribe(FireSupportTier tier, GameComponent_USACFireSupport comp, Map map)
        {
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                "USAC.FireSupport.Confirm".Translate(tier.Label, tier.bondCost, comp.TicksAfterSubscribe(tier).ToStringTicksToPeriod()),
                () =>
                {
                    comp.TrySubscribe(tier, map);
                    bondsFrame = -BondRefreshFrames;
                }));
        }

        private static void DrawMission(Rect r, USACFireMissionDef mission, GameComponent_USACFireSupport comp, Map map, Dialog_USACPortal parent)
        {
            string reason = comp.CallRejectReason(mission, map);
            bool active = reason == null;
            if (DrawTacticalButton(r, "", active, GameFont.Tiny, "firemission_" + mission.defName))
            {
                parent.Close();
                comp.BeginTargeting(mission, map);
            }

            GUI.color = active ? Color.white : ColTextMuted;
            Widgets.DrawTextureFitted(new Rect(r.x + 8, r.y + 8, 48, 48), mission.Icon, 1f);
            GUI.color = Color.white;
            DrawColoredLabel(new Rect(r.x + 64, r.y + 6, r.width - 70, 30), mission.LabelCap, active ? Color.white : ColTextMuted,
                GameFont.Small, TextAnchor.MiddleLeft);
            DrawColoredLabel(new Rect(r.x + 64, r.y + 36, r.width - 70, 22), "USAC.FireSupport.Cost".Translate(mission.cost),
                ColTextMuted, GameFont.Tiny, TextAnchor.MiddleLeft);

            string tip = mission.description;
            if (!active) tip += "\n\n" + reason.Colorize(ColorLibrary.RedReadable);
            Verse.TooltipHandler.TipRegion(r, tip);
        }
        #endregion
    }
}
