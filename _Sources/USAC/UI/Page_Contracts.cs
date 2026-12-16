using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using static USAC.InternalUI.PortalUIUtility;

namespace USAC.InternalUI
{
    // 合约页：可接合约与进行中的 USAC 任务
    public class Page_Contracts : IPortalPage
    {
        public const string Url = "usac://internal/contracts";

        private const float OfferHeight = 150f;
        private const float QuestHeight = 85f;
        private const float Gap = 10f;
        private const float SectionHeight = 35f;
        private const float StockInterval = 0.5f;

        private Vector2 scrollPos;

        // 信标范围内的物资数量，避免每帧扫描
        private readonly Dictionary<QuestPart_USACSupply, int> stock = new();
        private float nextStockTime;

        public string Title => "USAC.UI.Contracts.Title".Translate();

        private static Map HomeMap => Find.CurrentMap?.IsPlayerHome == true ? Find.CurrentMap : Find.AnyPlayerHomeMap;

        public void Draw(Rect rect, Dialog_USACPortal parent)
        {
            GUI.BeginGroup(rect);
            DrawColoredLabel(new Rect(0, 0, rect.width, 30), Title, ColAccentCamo1, GameFont.Medium);

            Map map = HomeMap;
            var contracts = GameComponent_USACContracts.Instance;
            if (contracts == null || map == null)
            {
                DrawColoredLabel(new Rect(0, 55, rect.width, 60), "USAC.Contract.Unavailable".Translate(), ColTextMuted);
                GUI.EndGroup();
                return;
            }

            contracts.EnsureFresh(map);
            DrawRefresh(new Rect(rect.width - 420, 0, 420, 34), contracts, map);
            Widgets.DrawLineHorizontal(0, 42, rect.width);

            // 接下合约会改动清单，先取副本
            List<USACContractOffer> offers = contracts.Offers.ToList();
            List<Quest> quests = GameComponent_USACContracts.ActiveQuests.ToList();
            RefreshStock(quests, map);

            Rect outRect = new(0, 52, rect.width, rect.height - 52);
            float viewHeight = SectionHeight * 2 + Mathf.Max(1, offers.Count) * (OfferHeight + Gap) + Mathf.Max(1, quests.Count) * (QuestHeight + Gap);
            Rect viewRect = new(0, 0, rect.width - 20, viewHeight);
            Widgets.BeginScrollView(outRect, ref scrollPos, viewRect);
            float y = 0;

            Section(ref y, viewRect.width, "USAC.UI.Contracts.Available".Translate());
            if (GoodwillPerks.IsHostile || offers.Count == 0)
            {
                DrawColoredLabel(new Rect(0, y, viewRect.width, 24),
                    (offers.Count == 0 ? "USAC.UI.Contracts.NoOffers" : "USAC.UI.Contracts.HostileNote").Translate(), ColTextMuted, GameFont.Tiny);
                y += 26;
            }
            for (int i = 0; i < offers.Count; i++)
            {
                DrawOffer(new Rect(0, y, viewRect.width, OfferHeight), offers[i], i, contracts, map, parent);
                y += OfferHeight + Gap;
            }

            Section(ref y, viewRect.width, "USAC.UI.Contracts.Active".Translate());
            if (quests.Count == 0)
                DrawColoredLabel(new Rect(0, y, viewRect.width, 24), "USAC.UI.Contracts.NoActive".Translate(), ColTextMuted, GameFont.Tiny);
            foreach (Quest quest in quests)
            {
                DrawQuest(new Rect(0, y, viewRect.width, QuestHeight), quest, map, parent);
                y += QuestHeight + Gap;
            }

            Widgets.EndScrollView();
            GUI.EndGroup();
        }

        #region 可接合约
        private static void DrawRefresh(Rect rect, GameComponent_USACContracts contracts, Map map)
        {
            DrawColoredLabel(new Rect(rect.x, rect.y + 8, rect.width - 190, 20),
                "USAC.UI.Contracts.NextRefresh".Translate(contracts.TicksUntilRefresh.ToStringTicksToPeriod()),
                ColTextMuted, GameFont.Tiny, TextAnchor.UpperRight);
            if (DrawTacticalButton(new Rect(rect.xMax - 180, rect.y, 180, 34),
                "USAC.UI.Contracts.Refresh".Translate(contracts.RefreshCost), !GoodwillPerks.IsHostile, GameFont.Tiny, "contract_refresh"))
                contracts.TryPayRefresh(map);
        }

        private static void DrawOffer(Rect rect, USACContractOffer offer, int index, GameComponent_USACContracts contracts, Map map, Dialog_USACPortal parent)
        {
            USACContractWorker worker = offer.Contract.Worker;
            DrawBentoBox(rect, box =>
            {
                Rect inner = box.ContractedBy(14);
                float textW = inner.width - 180;
                DrawColoredLabel(new Rect(inner.x, inner.y, textW, 24), offer.quest.LabelCap, Color.white);
                DrawColoredLabel(new Rect(inner.x, inner.y + 26, textW, 54), offer.quest.description, ColTextMuted, GameFont.Tiny);
                DrawColoredLabel(new Rect(inner.x, inner.y + 82, textW, 20),
                    "USAC.UI.Contracts.Requirement".Translate(worker.Requirement(offer)), ColTextActive, GameFont.Tiny);
                DrawColoredLabel(new Rect(inner.x, inner.y + 102, textW, 20),
                    "USAC.UI.Contracts.Reward".Translate(worker.Reward(offer)), ColTextActive, GameFont.Tiny);

                DrawColoredLabel(new Rect(inner.xMax - 160, inner.y, 160, 24),
                    "USAC.UI.Contracts.Goodwill".Translate(offer.goodwill.ToStringWithSign()), ColAccentCamo1, GameFont.Small, TextAnchor.UpperRight);

                string label = (worker.BuildsOwnQuest ? "USAC.UI.Contracts.Accept" : "USAC.UI.Contracts.Request").Translate();
                if (DrawTacticalButton(new Rect(inner.xMax - 160, inner.yMax - 42, 160, 42), label, true, GameFont.Small, $"contract_accept_{index}"))
                    Accept(offer, contracts, map, parent);
            }, false);
        }

        private static void Accept(USACContractOffer offer, GameComponent_USACContracts contracts, Map map, Dialog_USACPortal parent)
        {
            Quest quest = contracts.TryAccept(offer, map);
            if (quest == null) return;

            if (quest.State == QuestState.NotYetAccepted) OpenQuest(quest, parent);
            else Messages.Message("USAC.Contract.Accepted".Translate(quest.name), MessageTypeDefOf.PositiveEvent);
        }
        #endregion

        #region 进行中
        private void RefreshStock(List<Quest> quests, Map map)
        {
            if (Time.realtimeSinceStartup < nextStockTime) return;
            nextStockTime = Time.realtimeSinceStartup + StockInterval;
            stock.Clear();
            foreach (Quest quest in quests)
            {
                if (quest.TryGetFirstPartOfType(out QuestPart_USACSupply supply)) stock[supply] = supply.CountAvailable(map);
            }
        }

        private void DrawQuest(Rect rect, Quest quest, Map map, Dialog_USACPortal parent)
        {
            QuestPart_USACContract contract = quest.GetFirstPartOfType<QuestPart_USACContract>();
            var supply = contract as QuestPart_USACSupply;
            DrawBentoBox(rect, box =>
            {
                Rect inner = box.ContractedBy(12);
                DrawColoredLabel(new Rect(inner.x, inner.y, inner.width - 320, 24), quest.name, Color.white);
                DrawColoredLabel(new Rect(inner.x, inner.y + 26, inner.width - 320, 18), StatusText(quest, contract, supply), ColTextActive, GameFont.Tiny);
                // 分开绘制，共用标签会合并中文与数字间的换行
                if (supply != null && quest.State == QuestState.Ongoing)
                    DrawColoredLabel(new Rect(inner.x, inner.y + 44, inner.width - 320, 18), contract.ExpiryInfoPart, ColTextActive, GameFont.Tiny);

                Rect details = new(inner.xMax - 140, inner.y + 10, 140, 40);
                if (DrawTacticalButton(details, "USAC.UI.Contracts.Details".Translate(), true, GameFont.Tiny, $"contract_details_{quest.id}"))
                    OpenQuest(quest, parent);

                if (supply == null) return;
                Rect deliver = new(details.x - 150, details.y, 140, 40);
                bool ready = stock.TryGetValue(supply, out int have) && have >= supply.count;
                Verse.TooltipHandler.TipRegion(deliver, supply.HowTo);
                if (DrawTacticalButton(deliver, "USAC.UI.Contracts.Deliver".Translate(), ready, GameFont.Tiny, $"contract_deliver_{quest.id}") && ready)
                {
                    if (!supply.TryDeliver(map))
                        Messages.Message("USAC.Contract.Supply.Insufficient".Translate(), MessageTypeDefOf.RejectInput, false);
                    nextStockTime = 0f;
                }
            }, false);
        }

        private string StatusText(Quest quest, QuestPart_USACContract contract, QuestPart_USACSupply supply)
        {
            if (quest.State == QuestState.NotYetAccepted) return "USAC.UI.Contracts.AwaitingAcceptance".Translate();
            if (contract == null) return "USAC.UI.Contracts.Ongoing".Translate();

            if (supply == null) return contract.ExpiryInfoPart;

            string item = supply.needsCorpses ? "USAC.Contract.FreshCorpses".Translate().ToString() : supply.thingDef?.LabelCap.ToString();
            return "USAC.UI.Contracts.Progress".Translate(item, stock.TryGetValue(supply, out int have) ? have : 0, supply.count);
        }

        private static void OpenQuest(Quest quest, Dialog_USACPortal parent)
        {
            parent.Close();
            Find.MainTabsRoot.SetCurrentTab(MainButtonDefOf.Quests);
            ((MainTabWindow_Quests)MainButtonDefOf.Quests.TabWindow).Select(quest);
        }
        #endregion

        private static void Section(ref float y, float width, string label)
        {
            DrawColoredLabel(new Rect(0, y, width, 26), label, ColAccentCamo1);
            y += SectionHeight;
        }
    }
}
