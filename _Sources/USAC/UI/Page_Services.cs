using UnityEngine;
using Verse;
using RimWorld;
using System.Collections.Generic;
using System.Linq;
using static USAC.InternalUI.PortalUIUtility;

namespace USAC.InternalUI
{
    // 企业服务页面
    public class Page_Services : IPortalPage
    {
        public string Title => "USAC.UI.Services.Title".Translate();
        private Vector2 scrollPos;
        private readonly FireSupportPanel fireSupport = new();

        // 租赁参数状态
        private int leaseDays = 3;
        private bool leaseAutoRenew = false;

        // 状态面板动画系数
        private float _panelT = 0f;
        private const float PanelAnimDur = 0.35f;

        // 缓存机械师列表
        private List<Pawn> cachedMechnitors;
        private int lastMechnitorUpdate = -1;

        // 缓存采矿机列表
        private List<Building_HeavyMiningRig> cachedActiveRigs;
        private int lastRigUpdate = -1;

        private GameComponent_USACServices ServiceComp => Current.Game.GetComponent<GameComponent_USACServices>();

        public void Draw(Rect rect, Dialog_USACPortal parent)
        {
            var serviceComp = ServiceComp;
            var map = Find.CurrentMap;

            var mechnitors = GetCachedMechnitors();
            var activeRigs = GetCachedActiveRigs(map);

            bool hasPending = serviceComp != null && serviceComp.traderArrivalTick > 0;

            float viewH = 550f + FireSupportPanel.Height;
            if (mechnitors.Count > 0) viewH += mechnitors.Count * 85f + 60f;
            if (activeRigs.Count > 0) viewH += activeRigs.Count * 85f + 60f;

            Widgets.BeginScrollView(rect, ref scrollPos, new Rect(0, 0, rect.width - 16, viewH));
            float y = 0;
            float fullW = rect.width - 16;

            // 每帧推进动画系数
            float target = hasPending ? 1f : 0f;
            _panelT = Mathf.MoveTowards(_panelT, target, Time.unscaledDeltaTime / PanelAnimDur);

            // SmoothStep 曲线化
            float t = _panelT;
            float finalSlideT = t * t * (3f - 2f * t);

            // 绘制呼叫卡片
            float callCardW = Mathf.Lerp(fullW, fullW * 0.6f - 8f, finalSlideT);
            DrawTraderCallCard(ref y, callCardW, serviceComp);

            // 绘制商船状态面板
            if (finalSlideT > 0.01f)
            {
                float panelW = fullW * 0.4f - 8f;
                float panelX = fullW * 0.6f + 8f;
                float panelH = 150f;
                float visibleW = panelW * finalSlideT;
                Rect clipRect = new(panelX + panelW - visibleW, 0, visibleW, panelH);
                var origCol = GUI.color;
                GUI.color = new Color(1, 1, 1, Mathf.Min(1f, finalSlideT * 2.5f));
                GUI.BeginClip(clipRect);
                if (serviceComp != null)
                    DrawTraderStatusPanel(new Rect(-(panelW - visibleW), 0, panelW, panelH), serviceComp);
                GUI.EndClip();
                GUI.color = origCol;
            }

            // 恢复全宽给后续区块
            float w = fullW;

            // 租赁申请区块
            string priceStr = $"₿{leaseDays * 1000} / {leaseDays} DAYS";
            DrawLeaseConfigCard(ref y, w, priceStr, () => StartLease(parent));

            // 火力支援合约
            fireSupport.Draw(ref y, w, parent);

            // 已投送资产监控
            if (activeRigs.Count > 0)
            {
                DrawRigSection(ref y, w, activeRigs);
            }

            // 远程链路续订
            DrawRenewalSection(ref y, w, mechnitors, serviceComp);

            Widgets.EndScrollView();
        }

        // 获取缓存的机械师列表
        private List<Pawn> GetCachedMechnitors()
        {
            int currentTick = Find.TickManager.TicksGame;
            if (currentTick - lastMechnitorUpdate > 250) // 每250tick更新
            {
                RefreshMechnitorCache();
                lastMechnitorUpdate = currentTick;
            }
            return cachedMechnitors ?? (cachedMechnitors = new List<Pawn>());
        }

        // 刷新机械师缓存
        private void RefreshMechnitorCache()
        {
            if (cachedMechnitors == null)
                cachedMechnitors = new List<Pawn>();
            else
                cachedMechnitors.Clear();

            var hediffDef = DefDatabase<HediffDef>.GetNamed("USAC_TempMechlinkTrigger");
            var allPawns = PawnsFinder.AllMaps_FreeColonistsSpawned;
            for (int i = 0; i < allPawns.Count; i++)
            {
                var pawn = allPawns[i];
                if (pawn.health.hediffSet.HasHediff(hediffDef))
                {
                    cachedMechnitors.Add(pawn);
                }
            }
        }

        // 获取缓存的采矿机列表
        private List<Building_HeavyMiningRig> GetCachedActiveRigs(Map map)
        {
            if (map == null)
                return new List<Building_HeavyMiningRig>();

            int currentTick = Find.TickManager.TicksGame;
            if (currentTick - lastRigUpdate > 250) // 每250tick更新
            {
                RefreshRigCache(map);
                lastRigUpdate = currentTick;
            }
            return cachedActiveRigs ?? (cachedActiveRigs = new List<Building_HeavyMiningRig>());
        }

        // 刷新采矿机缓存
        private void RefreshRigCache(Map map)
        {
            if (cachedActiveRigs == null)
                cachedActiveRigs = new List<Building_HeavyMiningRig>();
            else
                cachedActiveRigs.Clear();

            var allBuildings = map.listerBuildings.allBuildingsColonist;
            for (int i = 0; i < allBuildings.Count; i++)
            {
                if (allBuildings[i] is Building_HeavyMiningRig rig)
                {
                    cachedActiveRigs.Add(rig);
                }
            }
        }

        private void DrawLeaseConfigCard(ref float y, float w, string price, System.Action action)
        {
            Rect r = new(0, y, w, 200);
            DrawBentoBox(r, (box) =>
            {
                Rect inner = box.ContractedBy(20);
                DrawColoredLabel(inner.TopPartPixels(30), "USAC.UI.Services.Lease.Title".Translate().ToString().ToUpper(), ColAccentCamo1, GameFont.Small);
                DrawColoredLabel(new Rect(inner.x, inner.y + 35, inner.width - 180, 80), "USAC.UI.Services.Lease.Desc".Translate(), ColTextActive, GameFont.Tiny);

                // 天数步进调节器
                Rect selectR = new(inner.x, inner.yMax - 50, 200, 30);
                if (DrawTacticalButton(new Rect(selectR.x, selectR.y, 35, 30), "-")) leaseDays = Mathf.Max(1, leaseDays - 1);
                DrawColoredLabel(new Rect(selectR.x + 40, selectR.y, 110, 30), $"{leaseDays} DAYS", Color.white, GameFont.Tiny, TextAnchor.MiddleCenter);
                if (DrawTacticalButton(new Rect(selectR.x + 155, selectR.y, 35, 30), "+")) leaseDays = Mathf.Min(15, leaseDays + 1);

                // 统一自动续费开关
                Rect autoR = new(inner.x + 210, inner.yMax - 50, 140, 30);
                if (DrawTacticalButton(autoR, (leaseAutoRenew ? "ON" : "OFF") + " | AUTO", true, GameFont.Tiny)) leaseAutoRenew = !leaseAutoRenew;

                // 核心定价标签
                DrawColoredLabel(new Rect(inner.xMax - 165, inner.yMax - 70, 160, 20), price, ColTextMuted, GameFont.Tiny, TextAnchor.LowerRight);

                // 租赁执行按钮
                if (DrawTacticalButton(new Rect(inner.xMax - 160, inner.yMax - 45, 160, 45), "USAC.UI.Services.Lease.Btn".Translate(), true, GameFont.Small)) action?.Invoke();
            }, false);
            y += 220;
        }

        private void DrawRigSection(ref float y, float w, List<Building_HeavyMiningRig> rigs)
        {
            DrawColoredLabel(new Rect(0, y, w, 30), "USAC_ActiveRigs".Translate(), ColAccentCamo1, GameFont.Small);
            y += 40;
            foreach (var rig in rigs)
            {
                Rect r = new(0, y, w, 75);
                DrawBentoBox(r, (box) =>
                {
                    Rect inner = box.ContractedBy(12);
                    DrawColoredLabel(new Rect(inner.x, inner.y, 250, 25), rig.LabelCap, Color.white, GameFont.Small);
                    DrawColoredLabel(new Rect(inner.x, inner.y + 25, 250, 20), "USAC_LeaseActive".Translate(), ColTextMuted, GameFont.Tiny);

                    // 单机续费切换
                    Rect checkR = new(inner.xMax - 160, inner.y + 12, 150, 40);
                    if (DrawTacticalButton(checkR, (rig.autoRenew ? "ON" : "OFF") + " | AUTO", true, GameFont.Tiny)) rig.autoRenew = !rig.autoRenew;
                }, false);
                y += 85;
            }
        }

        private void StartLease(Dialog_USACPortal parent)
        {
            var debtComp = GameComponent_USACDebt.Instance;
            if (debtComp == null) return;

            Map map = Find.CurrentMap;
            int days = leaseDays;
            if (debtComp.GetBondCountNearBeacons(map) < days)
            {
                Messages.Message("USAC.Message.InsufficientBondsForLease".Translate(), MessageTypeDefOf.RejectInput);
                return;
            }

            bool auto = leaseAutoRenew;
            parent.Close();

            Find.Targeter.BeginTargeting(
                new TargetingParameters { canTargetLocations = true },
                delegate (LocalTargetInfo target)
                {
                    ThingDef incomingDef = DefDatabase<ThingDef>.GetNamed("USAC_MiningRigIncoming");
                    if (Find.CurrentMap != map || !GenAdj.OccupiedRect(target.Cell, Rot4.North, incomingDef.size).InBounds(map))
                    {
                        Messages.Message("USAC.Message.LeaseInvalidSpot".Translate(), MessageTypeDefOf.RejectInput, false);
                        return;
                    }

                    // 选点期间债券可能被取走，确认落点后才检查并扣款
                    if (debtComp.GetBondCountNearBeacons(map) < days)
                    {
                        Messages.Message("USAC.Message.InsufficientBondsForLease".Translate(), MessageTypeDefOf.RejectInput);
                        return;
                    }
                    debtComp.ConsumeBondsNearBeacons(map, days);
                    GameComponent_USACReputation.RecordBondSpending(days);

                    var skyfaller = (Skyfaller_MiningRigIncoming)ThingMaker.MakeThing(incomingDef);
                    skyfaller.SetLease(days * GenDate.TicksPerDay, auto);
                    skyfaller.SetGuards(null, Faction.OfPlayer);
                    GenSpawn.Spawn(skyfaller, target.Cell, map);
                },
                null,
                null,
                null,
                null,
                null,
                true,
                null,
                delegate (LocalTargetInfo target)
                {
                    if (target.Cell.IsValid && target.Cell.InBounds(Find.CurrentMap))
                    {

                        GenDraw.DrawRadiusRing(target.Cell, 6.5f);
                        Find.CurrentMap.deepResourceGrid.MarkForDraw();
                        GenDraw.DrawTargetHighlight(target);
                    }
                }
            );
        }

        private void DrawRenewalSection(ref float y, float w, List<Pawn> mechnitors, GameComponent_USACServices comp)
        {
            DrawColoredLabel(new Rect(0, y, w, 30), "USAC.UI.Services.Renewal.Header".Translate(), ColAccentCamo1, GameFont.Small);
            y += 40;

            if (mechnitors.Count == 0)
            {
                DrawColoredLabel(new Rect(10, y, w, 30), "USAC.UI.Services.Renewal.NoMechnitor".Translate(), ColTextMuted, GameFont.Tiny);
                y += 40;
                return;
            }

            foreach (var pawn in mechnitors)
            {
                Rect r = new(0, y, w, 75);
                DrawBentoBox(r, (box) =>
                {
                    Rect inner = box.ContractedBy(12);
                    var hediff = pawn.health.hediffSet.GetFirstHediffOfDef(DefDatabase<HediffDef>.GetNamed("USAC_TempMechlinkTrigger"));
                    string time = hediff.TryGetComp<HediffComp_Disappears>()?.ticksToDisappear.ToStringTicksToPeriod() ?? "0";

                    DrawColoredLabel(new Rect(inner.x, inner.y, 250, 25), pawn.LabelShort, Color.white, GameFont.Small);
                    DrawColoredLabel(new Rect(inner.x, inner.y + 25, 250, 20), "USAC.UI.Services.Renewal.Remaining".Translate(time), ColTextMuted, GameFont.Tiny);

                    // 带宽续费开关
                    bool auto = comp.autoRenewPawns.Contains(pawn);
                    Rect checkR = new(inner.xMax - 325, inner.y + 12, 110, 30);
                    if (DrawTacticalButton(checkR, (auto ? "ON" : "OFF") + " | AUTO", true, GameFont.Tiny, key: $"auto_{pawn.thingIDNumber}"))
                    {
                        if (auto) comp.autoRenewPawns.Remove(pawn);
                        else comp.autoRenewPawns.Add(pawn);
                    }

                    // 续费价格标识
                    Rect priceR = new(inner.xMax - 210, inner.y + 12, 60, 30);
                    DrawColoredLabel(priceR, "₿4,000", ColTextMuted, GameFont.Tiny, TextAnchor.MiddleRight);

                    // 远程续期执行
                    if (DrawTacticalButton(new Rect(inner.xMax - 145, inner.y + 5, 145, 45), "USAC.UI.Services.Renewal.Btn".Translate(), true, GameFont.Tiny, key: $"renew_{pawn.thingIDNumber}"))
                    {
                        var debtComp = GameComponent_USACDebt.Instance;
                        if (debtComp != null && debtComp.GetBondCountNearBeacons(pawn.Map) >= 4)
                        {
                            debtComp.ConsumeBondsNearBeacons(pawn.Map, 4);
                            GameComponent_USACReputation.RecordBondSpending(4);
                            var disappear = hediff.TryGetComp<HediffComp_Disappears>();
                            if (disappear != null) disappear.ticksToDisappear += 1800000;
                            Messages.Message("USAC.Message.Renewed".Translate(pawn.LabelShort), pawn, MessageTypeDefOf.PositiveEvent);
                        }
                        else
                        {
                            Messages.Message("USAC.Message.InsufficientBonds".Translate(), MessageTypeDefOf.RejectInput);
                        }
                    }

                }, false);
                y += 85;
            }
        }
        // 呼叫商船卡片区块
        private void DrawTraderCallCard(ref float y, float w, GameComponent_USACServices comp)
        {
            const float cardH = 150f;
            bool hasPending = comp != null && comp.traderArrivalTick > 0;
            Rect r = new(0, y, w, cardH);
            DrawBentoBox(r, (box) =>
            {
                Rect inner = box.ContractedBy(20);
                DrawColoredLabel(inner.TopPartPixels(30),
                    "USAC.UI.Services.Trader.Title".Translate().ToString().ToUpper(),
                    ColAccentCamo1, GameFont.Small);
                DrawColoredLabel(new Rect(inner.x, inner.y + 35, inner.width - 180, 70),
                    "USAC.UI.Services.Trader.Desc".Translate(), ColTextActive, GameFont.Tiny);

                // 绘制定价标签
                DrawColoredLabel(new Rect(inner.xMax - 165, inner.yMax - 70, 160, 20),
                    $"₿{GoodwillPerks.TraderCallCost} BONDS", ColTextMuted, GameFont.Tiny, TextAnchor.LowerRight);

                // 执行按鈕
                bool blocked = hasPending;
                if (DrawTacticalButton(new Rect(inner.xMax - 160, inner.yMax - 45, 160, 45),
                    blocked ? "USAC.UI.Services.Trader.Pending".Translate() : "USAC.UI.Services.Trader.Btn".Translate(),
                    !blocked, GameFont.Tiny))
                {
                    if (!blocked) CallTrader(comp);
                }
            }, false);
            y += cardH + 10f;
        }

        // 商船到达倒计时状态栏
        private void DrawTraderStatusPanel(Rect rect, GameComponent_USACServices comp)
        {
            DrawBentoBox(rect, (box) =>
            {
                Rect inner = box.ContractedBy(16);
                DrawColoredLabel(inner.TopPartPixels(24),
                    "USAC.UI.Services.Trader.Status.Title".Translate().ToString().ToUpper(),
                    ColAccentCamo1, GameFont.Tiny);

                int ticksLeft = comp.traderArrivalTick - Find.TickManager.TicksGame;
                string timeStr = ticksLeft > 0 ? ticksLeft.ToStringTicksToPeriod() : "--";
                DrawColoredLabel(new Rect(inner.x, inner.y + 30, inner.width, 24),
                    "USAC.UI.Services.Trader.Status.ETA".Translate(timeStr),
                    Color.white, GameFont.Tiny);

                // 进度条
                float totalTicks = 2500f;
                float progress = 1f - Mathf.Clamp01((float)ticksLeft / totalTicks);
                Rect barR = new(inner.x, inner.y + 62, inner.width, 8);
                Widgets.FillableBar(barR, progress, SolidColorMaterials.NewSolidColorTexture(ColAccentCamo1));

                // 变化状态文字
                string pct = $"{(int)(progress * 100)}%";
                DrawColoredLabel(new Rect(inner.x, inner.y + 78, inner.width - 50, 20),
                    "USAC.UI.Services.Trader.Status.Desc".Translate(),
                    ColTextMuted, GameFont.Tiny);
                DrawColoredLabel(new Rect(inner.xMax - 50, inner.y + 78, 48, 20),
                    pct, ColAccentCamo1, GameFont.Tiny, TextAnchor.MiddleRight);
            }, false);
        }

        // 执行呼叫商船
        private void CallTrader(GameComponent_USACServices comp)
        {
            var debtComp = GameComponent_USACDebt.Instance;
            if (debtComp == null) return;

            int cost = GoodwillPerks.TraderCallCost;
            if (debtComp.GetBondCountNearBeacons(Find.CurrentMap) < cost)
            {
                Messages.Message("USAC.Message.InsufficientBonds".Translate(), MessageTypeDefOf.RejectInput);
                return;
            }

            debtComp.ConsumeBondsNearBeacons(Find.CurrentMap, cost);
            GameComponent_USACReputation.RecordBondSpending(cost);
            comp.traderArrivalTick = Find.TickManager.TicksGame + 2500;
            comp.traderTargetMapId = Find.CurrentMap.uniqueID;
            Messages.Message("USAC.Message.TraderCalled".Translate(), MessageTypeDefOf.NeutralEvent);
        }
    }
}
