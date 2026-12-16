using RimWorld;
using UnityEngine;
using Verse;
using static USAC.InternalUI.PortalUIUtility;

namespace USAC.InternalUI
{
    // 首页声望卡：好感、门槛优惠、提升方式与近期变动
    public static class ReputationCard
    {
        public const float Height = 420f;

        private const float LineHeight = 20f;
        private const int ShownRecords = 5;

        private static readonly Color ColGain = new(0.55f, 0.75f, 0.5f);

        public static void Draw(Rect rect, Dialog_USACPortal parent)
        {
            DrawBentoBox(rect, box =>
            {
                Rect inner = box.ContractedBy(20);
                float colW = (inner.width - 30) / 2f;
                DrawStanding(new Rect(inner.x, inner.y, colW, inner.height), parent);
                DrawGuide(new Rect(inner.x + colW + 30, inner.y, colW, inner.height));
            }, false);
        }

        #region 左栏
        private static void DrawStanding(Rect rect, Dialog_USACPortal parent)
        {
            Faction faction = GoodwillPerks.UsacFaction;
            int goodwill = GoodwillPerks.Goodwill;
            float y = rect.y;

            DrawColoredLabel(new Rect(rect.x, y, rect.width, 26), "USAC.UI.Reputation.Title".Translate(), ColAccentCamo1);
            y += 30;

            string relation = faction?.PlayerRelationKind.GetLabelCap() ?? "--";
            DrawColoredLabel(new Rect(rect.x, y, 110, 34), goodwill.ToStringWithSign(), GoodwillPerks.IsHostile ? ColAccentRed : Color.white, GameFont.Medium);
            DrawColoredLabel(new Rect(rect.x + 110, y + 6, rect.width - 110, 24), relation, ColTextActive);
            y += 36;

            DrawBar(new Rect(rect.x, y, rect.width, 10), goodwill);
            y += 16;

            int? next = GoodwillPerks.NextThreshold;
            Line(rect, ref y, next.HasValue
                ? "USAC.UI.Reputation.Next".Translate(next.Value, next.Value - goodwill)
                : "USAC.UI.Reputation.Max".Translate(), ColTextMuted);
            y += 8;

            DrawPerk(rect, ref y, 0, "USAC.UI.Reputation.Perk.Neutral".Translate(), !GoodwillPerks.IsHostile);
            DrawPerk(rect, ref y, GoodwillPerks.PriorityGoodwill, "USAC.UI.Reputation.Perk.Priority".Translate());
            DrawPerk(rect, ref y, GoodwillPerks.PartnerGoodwill, "USAC.UI.Reputation.Perk.Partner".Translate());
            Line(rect, ref y, "USAC.UI.Reputation.BondPrice".Translate(Tradeable_Bond.GetBondBuyPrice().ToString("F0")), ColTextActive);

            if (DrawTacticalButton(new Rect(rect.x, rect.yMax - 40, 200, 40), "USAC.UI.Nav.Contracts".Translate(), true, GameFont.Small, "reputation_contracts"))
                parent.NavigateTo(Page_Contracts.Url);
        }

        private static void DrawPerk(Rect rect, ref float y, int threshold, string text, bool? unlocked = null)
        {
            bool active = unlocked ?? GoodwillPerks.Goodwill >= threshold;
            Color color = active ? ColTextActive : ColTextMuted;
            DrawColoredLabel(new Rect(rect.x, y, 40, LineHeight), threshold.ToString(), active ? ColGain : ColTextMuted, GameFont.Tiny);
            Rect textRect = new(rect.x + 40, y, rect.width - 40, 0);
            Line(textRect, ref y, active ? text : "USAC.UI.Reputation.Locked".Translate(text), color);
        }

        // 中点为 0，并标出门槛
        private static void DrawBar(Rect rect, int goodwill)
        {
            Widgets.DrawBoxSolid(rect, ColAddressBar);
            float zero = X(rect, 0);
            float value = X(rect, goodwill);
            Widgets.DrawBoxSolid(new Rect(Mathf.Min(zero, value), rect.y, Mathf.Abs(value - zero), rect.height),
                goodwill < 0 ? ColAccentRed : ColAccentCamo1);
            foreach (int mark in new[] { 0, GoodwillPerks.PriorityGoodwill, GoodwillPerks.PartnerGoodwill })
                Widgets.DrawBoxSolid(new Rect(X(rect, mark), rect.y - 2, 1, rect.height + 4), ColTextMuted);
        }

        private static float X(Rect rect, int goodwill) => rect.x + rect.width * (goodwill + 100) / 200f;
        #endregion

        #region 右栏
        private static void DrawGuide(Rect rect)
        {
            float y = rect.y;
            var reputation = GameComponent_USACReputation.Instance;

            DrawColoredLabel(new Rect(rect.x, y, rect.width, 26), "USAC.UI.Reputation.HowTo".Translate(), ColAccentCamo1);
            y += 28;
            Line(rect, ref y, "USAC.UI.Reputation.HowTo.Contracts".Translate(), ColTextActive);
            Line(rect, ref y, "USAC.UI.Reputation.HowTo.Business".Translate(
                GameComponent_USACReputation.SpendingPerGoodwill.ToString("F0"),
                GameComponent_USACReputation.MaxGoodwillPerSeason,
                Mathf.Max(0f, reputation?.PendingSpending ?? 0f).ToString("F0"),
                reputation?.SeasonGoodwill ?? 0), ColTextActive);
            Line(rect, ref y, "USAC.UI.Reputation.HowTo.Ineffective".Translate(), ColTextMuted);
            Line(rect, ref y, "USAC.UI.Reputation.HowTo.Decay".Translate(), ColTextMuted);
            y += 10;

            DrawColoredLabel(new Rect(rect.x, y, rect.width, 26), "USAC.UI.Reputation.Recent".Translate(), ColAccentCamo1);
            y += 28;
            if (reputation == null || reputation.Records.Count == 0)
            {
                Line(rect, ref y, "USAC.UI.Reputation.NoRecent".Translate(), ColTextMuted);
                return;
            }
            for (int i = 0; i < reputation.Records.Count && i < ShownRecords && y + LineHeight <= rect.yMax; i++)
                DrawRecord(rect, ref y, reputation.Records[i]);
        }

        private static void DrawRecord(Rect rect, ref float y, GoodwillRecord record)
        {
            string ago = "USAC.UI.Reputation.Ago".Translate((Find.TickManager.TicksAbs - record.tick).ToStringTicksToPeriod());
            DrawColoredLabel(new Rect(rect.x, y, 40, LineHeight), record.change.ToStringWithSign(),
                record.change > 0 ? ColGain : ColAccentRed, GameFont.Tiny);
            DrawColoredLabel(new Rect(rect.x + 40, y, rect.width - 160, LineHeight), record.ReasonLabel, ColTextActive, GameFont.Tiny);
            DrawColoredLabel(new Rect(rect.xMax - 120, y, 120, LineHeight), ago, ColTextMuted, GameFont.Tiny, TextAnchor.UpperRight);
            y += LineHeight;
        }
        #endregion

        // 依实际高度换行
        private static void Line(Rect column, ref float y, string text, Color color)
        {
            Text.Font = GameFont.Tiny;
            float height = Mathf.Max(LineHeight, Text.CalcHeight(FixCjkLineBreak(text), column.width) + 3);
            DrawColoredLabel(new Rect(column.x, y, column.width, height), text, color, GameFont.Tiny);
            y += height;
        }
    }
}
