using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using PlayerAbilityFramework;
using RimWorld;
using UnityEngine;
using USAC.InternalUI;
using Verse;

namespace PAF_FireSupportUI
{
    [StaticConstructorOnStartup]
    public static class FireSupportUSACThemeBootstrap
    {
        static FireSupportUSACThemeBootstrap()
        {
            try
            {
                if (AccessTools.TypeByName("PlayerAbilityFramework.PlayerAbilityWindow") == null ||
                    AccessTools.TypeByName("USAC.InternalUI.PortalUIUtility") == null)
                {
                    return;
                }

                ApplyPatches();
            }
            catch (Exception ex)
            {
                Log.Error("[PAF_FireSupportUI] Failed to initialize USAC Abilities UI theme: " + ex);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void ApplyPatches()
        {
            var harmony = new Harmony("peter.paf.firesupport.usacui");

            MethodInfo marginGetter = AccessTools.PropertyGetter(typeof(Window), "Margin");
            MethodInfo initMethod = AccessTools.Method(
                typeof(PlayerAbilityWindow),
                nameof(PlayerAbilityWindow.Initialize),
                new[] { typeof(PlayerAbilityTypeDef), typeof(Rect?) });
            MethodInfo doWindowMethod = AccessTools.Method(
                typeof(PlayerAbilityWindow),
                nameof(PlayerAbilityWindow.DoWindowContents),
                new[] { typeof(Rect) });

            if (marginGetter == null || doWindowMethod == null)
            {
                Log.Warning("[PAF_FireSupportUI] Could not resolve Window.Margin or PlayerAbilityWindow.DoWindowContents; USAC theme skipped.");
                return;
            }

            harmony.Patch(
                marginGetter,
                prefix: new HarmonyMethod(typeof(FireSupportUSACTheme), nameof(FireSupportUSACTheme.Window_Margin_Prefix)));

            if (initMethod != null)
            {
                harmony.Patch(
                    initMethod,
                    postfix: new HarmonyMethod(typeof(FireSupportUSACTheme), nameof(FireSupportUSACTheme.Initialize_Postfix)));
            }

            harmony.Patch(
                doWindowMethod,
                prefix: new HarmonyMethod(typeof(FireSupportUSACTheme), nameof(FireSupportUSACTheme.DoWindowContents_Prefix)));

            Log.Message("[PAF_FireSupportUI] Patched PlayerAbilityWindow with USAC corporate portal theme.");
        }
    }

    internal static class FireSupportUSACTheme
    {
        private sealed class WindowUiState
        {
            public Vector2 ScrollPos;
            public Vector2 ResourceScrollPos;
        }

        private const float HeaderHeight = 68f;
        private const float CondensedHeaderHeight = 38f;
        private const float FooterHeight = 26f;
        private const float BodyPadding = 14f;
        private const float CondensedPadding = 4f;
        private const float ResourceRowHeight = 86f;
        private const float ResourceMinCardWidth = 340f;
        private const float CondensedResourceHeight = 32f;
        private const float AbilityCardWidth = 108f;
        private const float AbilityCardHeight = 148f;
        private const float CondensedAbilityCardSize = 54f;
        private const float StandardGap = 10f;
        private const float CondensedGap = 4f;
        private const float TacticalScrollbarPad = 10f;

        private static readonly Color ColOuterFrame = new Color(1f, 1f, 1f, 0.10f);
        private static readonly Color ColPanelSurface = new Color(0.08f, 0.08f, 0.09f, 0.44f);
        private static readonly Color ColPanelBorder = new Color(1f, 1f, 1f, 0.08f);
        private static readonly Color ColCardEnabled = new Color(0.18f, 0.18f, 0.19f, 0.93f);
        private static readonly Color ColCardEnabledHover = new Color(0.24f, 0.24f, 0.25f, 0.98f);
        private static readonly Color ColCardDisabled = new Color(0.10f, 0.10f, 0.11f, 0.86f);
        private static readonly Color ColCardDisabledHover = new Color(0.14f, 0.14f, 0.15f, 0.92f);
        private static readonly Color ColCardBorder = new Color(1f, 1f, 1f, 0.11f);
        private static readonly Color ColCardBorderDisabled = new Color(1f, 1f, 1f, 0.06f);
        private static readonly Color ColResourceCard = new Color(0.16f, 0.16f, 0.17f, 0.91f);
        private static readonly Color ColResourceCardHover = new Color(0.20f, 0.20f, 0.21f, 0.96f);
        private static readonly Color ColSelectorHover = new Color(0.11f, 0.11f, 0.12f, 0.95f);
        private static readonly Color ColCooldownOverlay = new Color(0f, 0f, 0f, 0.68f);
        private static readonly Color ColDivider = new Color(1f, 1f, 1f, 0.07f);
        private static readonly Color ColFooterLine = new Color(0.85f, 0.85f, 0.85f, 0.30f);
        private static readonly Color ColTextDim = new Color(0.76f, 0.76f, 0.76f, 1f);

        private static readonly ConditionalWeakTable<PlayerAbilityWindow, WindowUiState> States = new();

        private static readonly MethodInfo MiUpdateDisplayMode =
            AccessTools.Method(typeof(PlayerAbilityWindow), "UpdateDisplayMode", new[] { typeof(Rect) });
        private static readonly PropertyInfo PiIsCondensed =
            AccessTools.Property(typeof(PlayerAbilityWindow), "IsCondensed");
        private static readonly PropertyInfo PiUseResourceSidebar =
            AccessTools.Property(typeof(PlayerAbilityWindow), "UseResourceSidebar");
        private static readonly MethodInfo MiDrawTypeSpecificContents =
            AccessTools.Method(typeof(PlayerAbilityWindow), "DrawTypeSpecificContents", new[] { typeof(Rect) });
        private static readonly MethodInfo MiBuildAbilityTooltip =
            AccessTools.Method(typeof(PlayerAbilityWindow), "BuildAbilityTooltip", new[] { typeof(PlayerAbility), typeof(AcceptanceReport) });
        private static readonly MethodInfo MiHandleAbilityClick =
            AccessTools.Method(typeof(PlayerAbilityWindow), "HandleAbilityClick", new[] { typeof(Rect), typeof(PlayerAbility), typeof(AcceptanceReport) });

        // Soft reflection cache for PAF_FireSupport.GameComponent_PAFFireSupportSub
        private static bool subRefResolved;
        private static PropertyInfo piSubInstance;
        private static FieldInfo fiSubTier;
        private static MethodInfo miSubGetTierName;
        private static MethodInfo miSubGetRegenPerDay;

        private static Texture2D cachedLogo;
        private static bool logoLoaded;
        private static Texture2D cachedGridTex;
        private static int cachedGridW;
        private static int cachedGridH;

        private static Texture2D Logo
        {
            get
            {
                if (!logoLoaded)
                {
                    logoLoaded = true;
                    cachedLogo = ContentFinder<Texture2D>.Get("UI/StyleCategories/USACIcon", false);
                }
                return cachedLogo;
            }
        }

        private static bool TryGetFireSupportContractInfo(out int tier, out string tierName, out float regenPerDay)
        {
            tier = 0;
            tierName = "None";
            regenPerDay = 0f;

            if (!subRefResolved)
            {
                subRefResolved = true;
                Type subType = AccessTools.TypeByName("PAF_FireSupport.GameComponent_PAFFireSupportSub");
                if (subType != null)
                {
                    piSubInstance = AccessTools.Property(subType, "Instance");
                    fiSubTier = AccessTools.Field(subType, "tier");
                    miSubGetTierName = AccessTools.Method(subType, "GetTierName", new[] { typeof(int) });
                    miSubGetRegenPerDay = AccessTools.Method(subType, "GetRegenPerDay");
                }
            }

            if (piSubInstance == null || fiSubTier == null || miSubGetTierName == null || miSubGetRegenPerDay == null)
            {
                return false;
            }

            try
            {
                object sub = piSubInstance.GetValue(null);
                if (sub == null)
                {
                    return false;
                }

                tier = (int)fiSubTier.GetValue(sub);
                tierName = (string)miSubGetTierName.Invoke(null, new object[] { tier }) ?? "None";
                regenPerDay = (float)miSubGetRegenPerDay.Invoke(sub, null);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool Window_Margin_Prefix(Window __instance, ref float __result)
        {
            if (__instance is PlayerAbilityWindow)
            {
                __result = 0f;
                return false;
            }
            return true;
        }

        public static void Initialize_Postfix(PlayerAbilityWindow __instance)
        {
            ApplyWindowFlags(__instance);
        }

        private static void ApplyWindowFlags(PlayerAbilityWindow win)
        {
            win.doWindowBackground = false;
            win.drawShadow = false;
            win.doCloseX = false;
        }

        public static bool DoWindowContents_Prefix(PlayerAbilityWindow __instance, Rect inRect)
        {
            if (__instance.AbilityType == null || __instance.Manager == null)
            {
                return true;
            }

            ApplyWindowFlags(__instance);

            Color prevColor = GUI.color;
            GameFont prevFont = Text.Font;
            TextAnchor prevAnchor = Text.Anchor;
            bool prevWordWrap = Text.WordWrap;

            try
            {
                MiUpdateDisplayMode?.Invoke(__instance, new object[] { inRect });
                bool isCondensed = PiIsCondensed != null && (bool)PiIsCondensed.GetValue(__instance);
                bool useSidebar = PiUseResourceSidebar != null && (bool)PiUseResourceSidebar.GetValue(__instance);

                GUI.color = Color.white;
                Text.Font = GameFont.Small;
                Text.Anchor = TextAnchor.UpperLeft;
                Text.WordWrap = false;

                Widgets.DrawBoxSolid(inRect, PortalUIUtility.ColWindowBg);
                DrawBackgroundGridAndWatermark(inRect, isCondensed);

                float headerH = isCondensed ? CondensedHeaderHeight : HeaderHeight;
                float footerH = isCondensed ? 0f : FooterHeight;
                float pad = isCondensed ? CondensedPadding : BodyPadding;
                float gap = isCondensed ? CondensedGap : StandardGap;

                Rect headerRect = new Rect(inRect.x, inRect.y, inRect.width, headerH);
                Rect footerRect = new Rect(inRect.x, inRect.yMax - footerH, inRect.width, footerH);
                Rect bodyRect = new Rect(
                    inRect.x + pad,
                    headerRect.yMax + (isCondensed ? CondensedPadding : StandardGap),
                    Mathf.Max(1f, inRect.width - pad * 2f),
                    Mathf.Max(1f, inRect.height - headerH - footerH - (isCondensed ? CondensedPadding * 2f : StandardGap * 2f)));

                CalculateBodyLayout(__instance, bodyRect, isCondensed, useSidebar, gap, out Rect resourcesRect, out Rect abilitiesRect);

                DrawHeader(__instance, headerRect, isCondensed);

                var state = States.GetOrCreateValue(__instance);
                if (resourcesRect.width > 0f && resourcesRect.height > 0f)
                {
                    DrawResources(__instance, resourcesRect, isCondensed, useSidebar, gap, state);
                }

                DrawAbilities(__instance, abilitiesRect, isCondensed, gap, state);

                if (!isCondensed)
                {
                    DrawStatusBar(footerRect);
                }

                MiDrawTypeSpecificContents?.Invoke(__instance, new object[] { inRect });

                GUI.color = ColOuterFrame;
                Widgets.DrawBox(inRect, 1);
                GUI.color = Color.white;
            }
            finally
            {
                GUI.color = prevColor;
                Text.Font = prevFont;
                Text.Anchor = prevAnchor;
                Text.WordWrap = prevWordWrap;
            }

            return false;
        }

        private static Texture2D GetOrCreateGridTex(int w, int h)
        {
            w = Mathf.Clamp(w, 16, 4096);
            h = Mathf.Clamp(h, 16, 4096);

            if (cachedGridTex != null && cachedGridW == w && cachedGridH == h)
            {
                return cachedGridTex;
            }

            if (cachedGridTex != null)
            {
                UnityEngine.Object.Destroy(cachedGridTex);
            }

            cachedGridTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            Color gridCol = new Color(1f, 1f, 1f, 0.03f);
            Color[] pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                bool yLine = (y % 50 == 0);
                int row = y * w;
                for (int x = 0; x < w; x++)
                {
                    pixels[row + x] = (yLine || x % 50 == 0) ? gridCol : Color.clear;
                }
            }
            cachedGridTex.SetPixels(pixels);
            cachedGridTex.Apply();
            cachedGridW = w;
            cachedGridH = h;
            return cachedGridTex;
        }

        private static void DrawBackgroundGridAndWatermark(Rect inRect, bool isCondensed)
        {
            int w = Mathf.RoundToInt(inRect.width);
            int h = Mathf.RoundToInt(inRect.height);
            GUI.DrawTexture(inRect, GetOrCreateGridTex(w, h));

            Texture2D logo = Logo;
            if (logo != null && !isCondensed)
            {
                float bodyTop = inRect.y + HeaderHeight;
                float bodyH = Mathf.Max(60f, inRect.height - HeaderHeight - FooterHeight);
                float size = Mathf.Min(420f, Mathf.Min(inRect.width, bodyH) * 0.72f);
                Vector2 center = new Vector2(inRect.center.x, bodyTop + bodyH * 0.5f);
                GUI.color = new Color(1f, 1f, 1f, 0.14f);
                GUI.DrawTexture(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), logo);
                GUI.color = Color.white;
            }
        }

        private static void CalculateBodyLayout(
            PlayerAbilityWindow win,
            Rect bodyRect,
            bool isCondensed,
            bool useSidebar,
            float gap,
            out Rect resourcesRect,
            out Rect abilitiesRect)
        {
            abilitiesRect = bodyRect;
            resourcesRect = Rect.zero;

            int count = win.AbilityType.resources.Count;
            if (count <= 0)
            {
                return;
            }

            if (isCondensed)
            {
                float h = Mathf.Min(CondensedResourceHeight, bodyRect.height * 0.48f);
                resourcesRect = new Rect(bodyRect.x, bodyRect.y, bodyRect.width, h);
                abilitiesRect.yMin += h + gap;
            }
            else if (useSidebar)
            {
                float w = Mathf.Clamp(bodyRect.width * 0.36f, 144f, 208f);
                resourcesRect = new Rect(bodyRect.x, bodyRect.y, w, bodyRect.height);
                abilitiesRect.xMin += w + StandardGap;
            }
            else
            {
                int cols = count == 1
                    ? 1
                    : Math.Max(1, Mathf.FloorToInt((bodyRect.width + StandardGap) / (ResourceMinCardWidth + StandardGap)));
                float h = Mathf.Min(Mathf.CeilToInt((float)count / cols) * (ResourceRowHeight + StandardGap) - StandardGap, bodyRect.height * 0.42f);
                resourcesRect = new Rect(bodyRect.x, bodyRect.y, bodyRect.width, h);
                abilitiesRect.yMin += h + StandardGap;
            }
        }

        private static void DrawHeader(PlayerAbilityWindow win, Rect rect, bool isCondensed)
        {
            Widgets.DrawBoxSolid(rect, PortalUIUtility.ColHeaderBg);
            PortalUIUtility.DrawUIGradient(rect, new Color(1f, 1f, 1f, 0.05f), new Color(0f, 0f, 0f, 0.10f));
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), ColPanelBorder);

            float rightCursor = rect.xMax - (isCondensed ? 5f : 14f);
            float btnSize = isCondensed ? 28f : 34f;
            float btnY = rect.y + (rect.height - btnSize) * 0.5f;

            Rect closeRect = new Rect(rightCursor - btnSize, btnY, btnSize, btnSize);
            if (PortalUIUtility.DrawTacticalButton(closeRect, "X", active: true, isCondensed ? GameFont.Tiny : GameFont.Small, "usacep_paf_close"))
            {
                win.Close(true);
            }
            rightCursor = closeRect.x - (isCondensed ? 4f : 8f);

            if (DebugSettings.godMode)
            {
                Rect godRect = new Rect(rightCursor - btnSize, btnY, btnSize, btnSize);
                if (PortalUIUtility.DrawTacticalButton(godRect, "...", active: true, isCondensed ? GameFont.Tiny : GameFont.Small, "usacep_paf_god"))
                {
                    OpenGodModeMenu(win);
                }
                rightCursor = godRect.x - (isCondensed ? 4f : 10f);
            }

            if (isCondensed)
            {
                Rect selRect = new Rect(rect.x + 5f, rect.y + 5f, Mathf.Max(20f, rightCursor - (rect.x + 5f)), rect.height - 10f);
                DrawTypeSelector(win, selRect, isCondensed: true);
                return;
            }

            // Left icon socket: USAC Ascension symbol for PAF_FireSupport
            Rect iconBox = new Rect(rect.x + 14f, rect.y + 15f, 38f, 38f);
            Widgets.DrawBoxSolid(iconBox, PortalUIUtility.ColAddressBar);
            GUI.color = ColCardBorder;
            Widgets.DrawBox(iconBox, 1);
            GUI.color = Color.white;
            if (win.AbilityType.defName == "PAF_FireSupport" && Logo != null)
            {
                Color prev = GUI.color;
                GUI.color = PortalUIUtility.ColAccentCamo1;
                Widgets.DrawTextureFitted(iconBox.ContractedBy(3f), Logo, 1f);
                GUI.color = prev;
            }
            else
            {
                DrawIcon(iconBox.ContractedBy(4f), win.AbilityType.iconPath, () => win.AbilityType.Icon, PortalUIUtility.ColAccentCamo1);
            }

            float contentX = iconBox.xMax + 12f;
            float contentW = Mathf.Max(60f, rightCursor - contentX - 4f);

            MainButtonDef mainBtn = DefDatabase<MainButtonDef>.GetNamedSilentFail("PAF_Abilities");
            string sectionLabel = mainBtn != null ? mainBtn.LabelCap.ToString().ToUpperInvariant() : "ABILITIES";
            PortalUIUtility.DrawColoredLabel(
                new Rect(contentX, rect.y + 8f, contentW, 17f),
                $"{sectionLabel} // USAC TACTICAL UPLINK",
                PortalUIUtility.ColAccentCamo1,
                GameFont.Tiny,
                TextAnchor.UpperLeft);

            Rect selectorRect = new Rect(contentX, rect.y + 27f, contentW, 30f);
            DrawTypeSelector(win, selectorRect, isCondensed: false);
        }

        private static void OpenGodModeMenu(PlayerAbilityWindow win)
        {
            PlayerAbilityTypeDef type = win.AbilityType;
            GameComponent_PlayerAbilities mgr = win.Manager;
            Find.WindowStack.Add(new FloatMenu(new List<FloatMenuOption>
            {
                new FloatMenuOption("PAF_GodModeClearCooldowns".Translate(), () =>
                {
                    if (!mgr.TryGodModeClearCooldowns(type, out string reason))
                    {
                        mgr.NotifyRejected(reason);
                    }
                }),
                new FloatMenuOption("PAF_GodModeFillResources".Translate(), () =>
                {
                    if (!mgr.TryGodModeFillResources(type, out string reason))
                    {
                        mgr.NotifyRejected(reason);
                    }
                }),
                new FloatMenuOption("PAF_GodModeUnlockAllAbilities".Translate(), () =>
                {
                    if (!mgr.TryGodModeUnlockAllAbilities(out string reason))
                    {
                        mgr.NotifyRejected(reason);
                    }
                })
            }));
        }

        private static void DrawTypeSelector(PlayerAbilityWindow win, Rect rect, bool isCondensed)
        {
            bool hovered = Mouse.IsOver(rect);
            float anim = PortalUIUtility.GetAnimAlpha("usacep_paf_type_selector", hovered);

            Widgets.DrawBoxSolid(rect, Color.Lerp(PortalUIUtility.ColAddressBar, ColSelectorHover, anim));
            GUI.color = Color.Lerp(ColCardBorder, PortalUIUtility.ColAccentCamo1, anim);
            Widgets.DrawBox(rect, 1);
            GUI.color = Color.white;

            Text.Font = isCondensed ? GameFont.Tiny : GameFont.Small;
            Text.Anchor = TextAnchor.MiddleLeft;
            GUI.color = Color.Lerp(PortalUIUtility.ColTextActive, Color.white, anim);
            string label = win.AbilityType.LabelCap.ToString().Truncate(Mathf.Max(10f, rect.width - 36f));
            Widgets.Label(new Rect(rect.x + 10f, rect.y, Mathf.Max(1f, rect.width - 34f), rect.height), label);
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;

            Color chevronCol = Color.Lerp(PortalUIUtility.ColTextMuted, PortalUIUtility.ColAccentCamo1, anim);
            for (int i = 0; i < 4; i++)
            {
                Widgets.DrawBoxSolid(
                    new Rect(rect.xMax - 19f + i, rect.center.y - 2f + i, 8f - i * 2f, 1f),
                    chevronCol);
            }

            TooltipHandler.TipRegion(rect, win.AbilityType.LabelCap);
            if (!Widgets.ButtonInvisible(rect))
            {
                return;
            }

            var options = new List<FloatMenuOption>();
            foreach (PlayerAbilityTypeDef visibleType in PlayerAbilityWindowController.VisibleTypes)
            {
                PlayerAbilityTypeDef selectedType = visibleType;
                options.Add(new FloatMenuOption(selectedType.LabelCap, () => win.SwitchAbilityType(selectedType)));
            }
            if (options.Count > 0)
            {
                Find.WindowStack.Add(new FloatMenu(options));
            }
        }

        private static void DrawResources(
            PlayerAbilityWindow win,
            Rect rect,
            bool isCondensed,
            bool useSidebar,
            float gap,
            WindowUiState state)
        {
            List<PlayerResourceDef> defs = win.AbilityType.resources
                .OrderBy(d => d.displayOrder)
                .ThenBy(d => d.defName)
                .ToList();
            if (defs.Count == 0)
            {
                return;
            }

            int cols = isCondensed
                ? Math.Max(1, Mathf.FloorToInt((rect.width - 14f + gap) / 68f))
                : (useSidebar
                    ? 1
                    : (defs.Count == 1
                        ? 1
                        : Math.Max(1, Mathf.FloorToInt((rect.width + StandardGap) / (ResourceMinCardWidth + StandardGap)))));
            int rows = Mathf.CeilToInt((float)defs.Count / cols);
            float cardH = isCondensed ? CondensedResourceHeight : ResourceRowHeight;
            float totalH = rows * (cardH + gap) - gap;
            bool needsScroll = totalH > rect.height;
            float viewW = rect.width - (needsScroll ? TacticalScrollbarPad : 0f);
            float cardW;
            if (!isCondensed && !useSidebar && defs.Count == 1)
            {
                cardW = Mathf.Min(viewW, Mathf.Max(360f, viewW * 0.56f));
            }
            else
            {
                cardW = (viewW - (cols - 1) * gap) / cols;
            }

            PortalUIUtility.BeginTacticalScroll(out var prevBar, out var prevThumb, out var prevCol);
            Widgets.BeginScrollView(rect, ref state.ResourceScrollPos, new Rect(0f, 0f, viewW, totalH));
            try
            {
                for (int i = 0; i < defs.Count; i++)
                {
                    Rect cardRect = new Rect((i % cols) * (cardW + gap), (i / cols) * (cardH + gap), cardW, cardH);
                    DrawResourceCard(win, cardRect, defs[i], isCondensed);
                }
            }
            finally
            {
                Widgets.EndScrollView();
                PortalUIUtility.EndTacticalScroll(prevBar, prevThumb, prevCol);
            }
        }

        private static void DrawResourceCard(PlayerAbilityWindow win, Rect rect, PlayerResourceDef def, bool isCondensed)
        {
            PlayerResource resource = win.Manager.GetResource(def);
            if (!resource.IsInitialized)
            {
                Widgets.DrawBoxSolid(rect, ColResourceCard);
                PortalUIUtility.DrawColoredLabel(rect.ContractedBy(6f), "PAF_ResourceInitializationFailed".Translate(), PortalUIUtility.ColAccentRed, GameFont.Tiny, TextAnchor.MiddleLeft);
                return;
            }

            float maxVal = resource.MaxValue;
            float curVal = resource.CurrentValue;
            float pct = maxVal > 0f ? Mathf.Clamp01(curVal / maxVal) : 0f;
            float anim = PortalUIUtility.GetAnimAlpha("usacep_paf_res_" + def.defName, Mouse.IsOver(rect));

            bool isFsp = def.defName == "PAF_FireSupportPoints";
            int contractTier = 0;
            string contractTierName = null;
            float contractRegen = 0f;
            bool hasContract = isFsp && TryGetFireSupportContractInfo(out contractTier, out contractTierName, out contractRegen);
            if (!hasContract)
            {
                contractTier = 0;
                contractTierName = null;
                contractRegen = resource.Worker != null ? resource.Worker.GetRegenerationPerDay() : 0f;
            }

            string tooltip = hasContract
                ? $"{def.LabelCap}\n{curVal:0.##} / {maxVal:0.##}\nContract: {(contractTier > 0 ? contractTierName : "None")}  |  {(contractRegen > 0f ? "+" : "")}{contractRegen:0.##} FSP/day\n{def.description}"
                : (contractRegen > 0f
                    ? $"{def.LabelCap}\n{curVal:0.##} / {maxVal:0.##}\nRegen: +{contractRegen:0.##}/day\n{def.description}"
                    : $"{def.LabelCap}\n{curVal:0.##} / {maxVal:0.##}\n{def.description}");

            Widgets.DrawBoxSolid(rect, Color.Lerp(ColResourceCard, ColResourceCardHover, anim));
            GUI.color = Color.Lerp(ColCardBorder, PortalUIUtility.ColAccentCamo1, anim);
            Widgets.DrawBox(rect, 1);
            GUI.color = Color.white;

            if (isCondensed)
            {
                float iconSize = Mathf.Min(16f, rect.height - 8f);
                float iconOffset = rect.width >= 52f ? (iconSize + 8f) : 0f;
                if (iconOffset > 0f)
                {
                    DrawIcon(new Rect(rect.x + 5f, rect.center.y - iconSize * 0.5f, iconSize, iconSize), def.iconPath, () => def.Icon, PortalUIUtility.ColAccentCamo1);
                }
                PortalUIUtility.DrawColoredLabel(
                    new Rect(rect.x + iconOffset, rect.y, Mathf.Max(1f, rect.width - iconOffset), rect.height),
                    curVal.ToString("0.##").Truncate(Mathf.Max(1f, rect.width - iconOffset)),
                    PortalUIUtility.ColTextActive,
                    GameFont.Tiny,
                    TextAnchor.MiddleCenter);
                TooltipHandler.TipRegion(rect, tooltip);
                return;
            }

            bool wideCard = rect.width >= 260f;

            // Row 1: Icon + Title (left) and Contract Tier pill (right, on wide cards)
            Rect iconRect = new Rect(rect.x + 12f, rect.y + 11f, 22f, 22f);
            DrawIcon(iconRect, def.iconPath, () => def.Icon, PortalUIUtility.ColAccentCamo1);

            float tierPillW = 0f;
            if (wideCard && hasContract)
            {
                string tierLabel = contractTier > 0
                    ? $"TIER: {contractTierName.ToUpperInvariant()}"
                    : "NO CONTRACT";
                Text.Font = GameFont.Tiny;
                tierPillW = Mathf.Clamp(Text.CalcSize(tierLabel).x + 16f, 84f, rect.width * 0.44f);
                Text.Font = GameFont.Small;

                Rect pillRect = new Rect(rect.xMax - 12f - tierPillW, rect.y + 11f, tierPillW, 22f);
                Widgets.DrawBoxSolid(pillRect, PortalUIUtility.ColAddressBar);
                GUI.color = contractTier > 0 ? PortalUIUtility.ColAccentCamo1.ToTransp(0.65f) : PortalUIUtility.ColBorder;
                Widgets.DrawBox(pillRect, 1);
                GUI.color = Color.white;

                PortalUIUtility.DrawColoredLabel(
                    pillRect,
                    tierLabel,
                    contractTier > 0 ? PortalUIUtility.ColAccentCamo1 : PortalUIUtility.ColTextMuted,
                    GameFont.Tiny,
                    TextAnchor.MiddleCenter);
            }

            float titleRightPad = tierPillW > 0f ? (tierPillW + 20f) : 16f;
            Rect titleRect = new Rect(iconRect.xMax + 8f, rect.y + 10f, Mathf.Max(10f, rect.xMax - iconRect.xMax - titleRightPad), 24f);
            PortalUIUtility.DrawColoredLabel(
                titleRect,
                def.LabelCap.ToString().ToUpperInvariant().Truncate(titleRect.width),
                PortalUIUtility.ColAccentCamo1,
                GameFont.Tiny,
                TextAnchor.MiddleLeft);

            // Row 2: Value (left) + Daily Regen (right)
            string regenLabel = null;
            Color regenCol = PortalUIUtility.ColTextMuted;
            if (hasContract)
            {
                regenLabel = contractRegen > 0f
                    ? (wideCard ? $"+{contractRegen:0.##} FSP/DAY" : $"+{contractRegen:0.##}/d")
                    : (wideCard ? "0 FSP/DAY" : "0/d");
                regenCol = contractRegen > 0f ? PortalUIUtility.ColAccentCamo1 : PortalUIUtility.ColTextMuted;
            }
            else if (contractRegen > 0f)
            {
                regenLabel = wideCard ? $"+{contractRegen:0.##}/DAY" : $"+{contractRegen:0.##}/d";
                regenCol = PortalUIUtility.ColAccentCamo1;
            }

            float regenW = 0f;
            if (!regenLabel.NullOrEmpty())
            {
                Text.Font = GameFont.Tiny;
                regenW = Mathf.Min(rect.width * 0.48f, Text.CalcSize(regenLabel).x + 6f);
                Text.Font = GameFont.Small;

                Rect regenRect = new Rect(rect.xMax - 12f - regenW, rect.y + 39f, regenW, 22f);
                PortalUIUtility.DrawColoredLabel(
                    regenRect,
                    regenLabel,
                    regenCol,
                    GameFont.Tiny,
                    TextAnchor.MiddleRight);
            }

            Rect valRect = new Rect(rect.x + 12f, rect.y + 37f, Mathf.Max(10f, rect.width - 24f - (regenW > 0f ? regenW + 8f : 0f)), 24f);
            PortalUIUtility.DrawColoredLabel(
                valRect,
                $"{curVal:0.##} / {maxVal:0.##}".Truncate(valRect.width),
                PortalUIUtility.ColTextActive,
                GameFont.Small,
                TextAnchor.MiddleLeft);

            // Row 3: 6px USAC tactical progress bar
            Rect barRect = new Rect(rect.x + 12f, rect.yMax - 16f, rect.width - 24f, 6f);
            Widgets.DrawBoxSolid(barRect, PortalUIUtility.ColAddressBar);
            if (pct > 0f)
            {
                Rect fillRect = new Rect(barRect.x + 1f, barRect.y + 1f, Mathf.Max(0f, (barRect.width - 2f) * pct), barRect.height - 2f);
                Widgets.DrawBoxSolid(fillRect, PortalUIUtility.ColAccentCamo1);
            }
            GUI.color = PortalUIUtility.ColBorder;
            Widgets.DrawBox(barRect, 1);
            GUI.color = Color.white;

            TooltipHandler.TipRegion(rect, tooltip);
        }

        private static void DrawAbilities(
            PlayerAbilityWindow win,
            Rect rect,
            bool isCondensed,
            float gap,
            WindowUiState state)
        {
            Widgets.DrawBoxSolid(rect, ColPanelSurface);
            GUI.color = ColPanelBorder;
            Widgets.DrawBox(rect, 1);
            GUI.color = Color.white;

            Rect inner = rect.ContractedBy(isCondensed ? 4f : 10f);

            List<PlayerAbility> abilities = win.Manager.Abilities
                .Where(a => a.Def.abilityType == win.AbilityType && (a.Unlocked || a.Def.visibleWhenLocked))
                .OrderBy(a => a.Def.displayOrder)
                .ThenBy(a => a.Def.defName)
                .ToList();

            if (abilities.Count == 0)
            {
                if (isCondensed)
                {
                    PortalUIUtility.DrawColoredLabel(inner, "PAF_NoAbilities".Translate().ToString().Truncate(inner.width), PortalUIUtility.ColTextMuted, GameFont.Tiny, TextAnchor.MiddleCenter);
                    return;
                }

                Rect emptyIcon = new Rect(inner.center.x - 22f, inner.center.y - 44f, 44f, 44f);
                DrawIcon(emptyIcon, string.Empty, () => BaseContent.WhiteTex, PortalUIUtility.ColTextMuted);
                PortalUIUtility.DrawColoredLabel(
                    new Rect(inner.x, inner.center.y + 10f, inner.width, 30f),
                    "PAF_NoAbilities".Translate().ToString().Truncate(inner.width),
                    PortalUIUtility.ColTextMuted,
                    GameFont.Small,
                    TextAnchor.MiddleCenter);
                return;
            }

            float minCardW = isCondensed ? CondensedAbilityCardSize : AbilityCardWidth;
            float cardH = isCondensed ? CondensedAbilityCardSize : AbilityCardHeight;
            int cols = Math.Max(1, Mathf.FloorToInt((inner.width - TacticalScrollbarPad + gap) / (minCardW + gap)));
            float totalH = Mathf.CeilToInt((float)abilities.Count / cols) * (cardH + gap) - gap;
            bool needsScroll = totalH > inner.height;
            float viewW = inner.width - (needsScroll ? TacticalScrollbarPad : 0f);
            float cardW = Mathf.Min(isCondensed ? CondensedAbilityCardSize : 160f, (viewW - (cols - 1) * gap) / cols);

            PortalUIUtility.BeginTacticalScroll(out var prevBar, out var prevThumb, out var prevCol);
            Widgets.BeginScrollView(inner, ref state.ScrollPos, new Rect(0f, 0f, viewW, totalH));
            try
            {
                for (int i = 0; i < abilities.Count; i++)
                {
                    Rect cardRect = new Rect((i % cols) * (cardW + gap), (i / cols) * (cardH + gap), cardW, cardH);
                    DrawAbilityCard(win, cardRect, abilities[i], isCondensed);
                }
            }
            finally
            {
                Widgets.EndScrollView();
                PortalUIUtility.EndTacticalScroll(prevBar, prevThumb, prevCol);
            }
        }

        private static void DrawAbilityCard(PlayerAbilityWindow win, Rect rect, PlayerAbility ability, bool isCondensed)
        {
            AcceptanceReport report = win.Manager.CanCast(ability.Def);
            bool hovered = Mouse.IsOver(rect);
            float anim = PortalUIUtility.GetAnimAlpha("usacep_paf_ab_" + ability.Def.defName, hovered);

            Color bg = report.Accepted
                ? Color.Lerp(ColCardEnabled, ColCardEnabledHover, anim)
                : Color.Lerp(ColCardDisabled, ColCardDisabledHover, anim);
            Widgets.DrawBoxSolid(rect, bg);

            Color border = report.Accepted
                ? Color.Lerp(ColCardBorder, PortalUIUtility.ColAccentCamo1, anim)
                : Color.Lerp(ColCardBorderDisabled, PortalUIUtility.ColAccentCamo2.ToTransp(0.65f), anim);
            GUI.color = border;
            Widgets.DrawBox(rect, 1);
            if (report.Accepted && anim > 0.02f)
            {
                DrawCornerTicks(rect, Color.white, anim);
            }
            GUI.color = Color.white;

            if (isCondensed)
            {
                float boxSize = Mathf.Max(1f, Mathf.Min(rect.width, rect.height) - 10f);
                Rect iconBox = new Rect(rect.center.x - boxSize * 0.5f, rect.center.y - boxSize * 0.5f, boxSize, boxSize);
                DrawIcon(iconBox.ContractedBy(4f), ability.Def.iconPath, () => ability.Def.Icon, report.Accepted ? PortalUIUtility.ColTextActive : PortalUIUtility.ColTextMuted);

                if (ability.OnCooldown && ability.CooldownDurationTicks > 0)
                {
                    float cdPct = Mathf.Clamp01((float)ability.CooldownTicksRemaining / ability.CooldownDurationTicks);
                    Widgets.DrawBoxSolid(new Rect(iconBox.x, iconBox.yMax - iconBox.height * cdPct, iconBox.width, iconBox.height * cdPct), ColCooldownOverlay);
                }

                if (!ability.Unlocked)
                {
                    DrawLockGlyph(rect.center, 12f, 10f);
                }

                TooltipHandler.TipRegion(rect, () => InvokeBuildTooltip(win, ability, report), ability.Def.shortHash);
                InvokeHandleClick(win, rect, ability, report);
                return;
            }

            Rect iconSocket = new Rect(rect.center.x - 29f, rect.y + 10f, 58f, 58f);
            Widgets.DrawBoxSolid(iconSocket, PortalUIUtility.ColAddressBar);
            GUI.color = Color.Lerp(PortalUIUtility.ColBorder, PortalUIUtility.ColAccentCamo1.ToTransp(0.55f), anim);
            Widgets.DrawBox(iconSocket, 1);
            GUI.color = Color.white;

            DrawIcon(
                iconSocket.ContractedBy(8f),
                ability.Def.iconPath,
                () => ability.Def.Icon,
                report.Accepted ? Color.white : PortalUIUtility.ColTextMuted);

            if (ability.OnCooldown && ability.CooldownDurationTicks > 0)
            {
                float cdPct = Mathf.Clamp01((float)ability.CooldownTicksRemaining / ability.CooldownDurationTicks);
                Widgets.DrawBoxSolid(
                    new Rect(iconSocket.x, iconSocket.yMax - iconSocket.height * cdPct, iconSocket.width, iconSocket.height * cdPct),
                    ColCooldownOverlay);
                PortalUIUtility.DrawColoredLabel(
                    new Rect(rect.x + 4f, iconSocket.y + 19f, rect.width - 8f, 20f),
                    ability.CooldownTicksRemaining.ToStringTicksToPeriod().Truncate(rect.width - 8f),
                    PortalUIUtility.ColTextActive,
                    GameFont.Tiny,
                    TextAnchor.MiddleCenter);

                Rect cdBar = new Rect(rect.x + 8f, rect.yMax - 5f, rect.width - 16f, 2f);
                Widgets.DrawBoxSolid(cdBar, PortalUIUtility.ColAddressBar);
                cdBar.width *= 1f - cdPct;
                Widgets.DrawBoxSolid(cdBar, PortalUIUtility.ColAccentCamo1);
            }

            if (!ability.Unlocked)
            {
                DrawLockGlyph(iconSocket.center, 14f, 12f);
            }

            Rect labelRect = new Rect(rect.x + 5f, rect.y + 72f, rect.width - 10f, 36f);
            string labelText = ability.Def.LabelCap.ToString();
            Color labelCol = !ability.Unlocked
                ? PortalUIUtility.ColTextMuted
                : (report.Accepted ? Color.Lerp(PortalUIUtility.ColTextActive, Color.white, anim) : ColTextDim);

            Text.Font = GameFont.Small;
            bool fitsSingleLine = Text.CalcSize(labelText).x <= labelRect.width;
            Text.Font = fitsSingleLine ? GameFont.Small : GameFont.Tiny;
            Text.WordWrap = !fitsSingleLine;
            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = labelCol;
            Widgets.Label(labelRect, labelText);
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
            Text.WordWrap = false;
            Text.Font = GameFont.Small;

            Widgets.DrawBoxSolid(new Rect(rect.x + 8f, rect.y + 111f, rect.width - 16f, 1f), ColDivider);
            DrawResourceCosts(win, new Rect(rect.x + 8f, rect.y + 116f, rect.width - 16f, 22f), ability);

            TooltipHandler.TipRegion(rect, () => InvokeBuildTooltip(win, ability, report), ability.Def.shortHash);
            InvokeHandleClick(win, rect, ability, report);
        }

        private static void DrawResourceCosts(PlayerAbilityWindow win, Rect rect, PlayerAbility ability)
        {
            if (!win.Manager.TryGetCastQuote(ability.Def, out PlayerAbilityCastQuote quote, out string _))
            {
                return;
            }

            Text.Font = GameFont.Tiny;
            float x = rect.x;
            int count = quote.ResourceCosts.Count;
            for (int i = 0; i < count; i++)
            {
                PlayerAbilityResourceCost cost = quote.ResourceCosts[i];
                string amtText = cost.amount.ToString("0.##");
                float itemW = 22f + Text.CalcSize(amtText).x + 6f;
                float overflowReserve = (i < count - 1) ? 20f : 0f;
                if (x + itemW + overflowReserve > rect.xMax)
                {
                    GUI.color = PortalUIUtility.ColTextMuted;
                    Widgets.Label(new Rect(x, rect.y, Mathf.Max(0f, rect.xMax - x), rect.height), "+" + (count - i));
                    break;
                }

                bool affordable = win.Manager.GetResource(cost.resource).CurrentValue >= cost.amount;
                Color col = affordable ? PortalUIUtility.ColAccentCamo1 : PortalUIUtility.ColTextMuted;
                DrawIcon(new Rect(x + 2f, rect.y + 4f, 14f, 14f), cost.resource.iconPath, () => cost.resource.Icon, col);
                GUI.color = affordable ? PortalUIUtility.ColTextActive : PortalUIUtility.ColTextMuted;
                Text.Anchor = TextAnchor.MiddleLeft;
                Widgets.Label(new Rect(x + 20f, rect.y, itemW - 20f, rect.height), amtText);
                x += itemW + 4f;
            }

            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
            Text.Font = GameFont.Small;
        }

        private static void DrawStatusBar(Rect rect)
        {
            Widgets.DrawBoxSolid(rect, PortalUIUtility.ColHeaderBg);
            Widgets.DrawBoxSolid(new Rect(rect.x, rect.y, rect.width, 1f), ColFooterLine);

            string status = "USAC.UI.StatusBar".CanTranslate()
                ? "USAC.UI.StatusBar".Translate().ToString()
                : "• TUNNEL_ACTIVE // ENCRYPTION: SECURE";

            PortalUIUtility.DrawColoredLabel(
                new Rect(rect.x + 14f, rect.y + 1f, Mathf.Max(10f, rect.width - 40f), rect.height - 2f),
                status,
                PortalUIUtility.ColTextMuted,
                GameFont.Tiny,
                TextAnchor.MiddleLeft);
        }

        private static void DrawCornerTicks(Rect r, Color color, float alpha)
        {
            GUI.color = new Color(color.r, color.g, color.b, alpha);
            const float len = 8f;
            Widgets.DrawLineHorizontal(r.x, r.y, len);
            Widgets.DrawLineVertical(r.x, r.y, len);
            Widgets.DrawLineHorizontal(r.xMax - len, r.yMax - 1f, len);
            Widgets.DrawLineVertical(r.xMax - 1f, r.yMax - len, len);
            GUI.color = Color.white;
        }

        private static void DrawLockGlyph(Vector2 center, float w, float h)
        {
            Rect body = new Rect(center.x - w * 0.5f, center.y - 2f, w, h);
            Widgets.DrawBoxSolid(body, PortalUIUtility.ColTextMuted);
            GUI.color = PortalUIUtility.ColTextMuted;
            Widgets.DrawBox(new Rect(body.x + 3f, body.y - h * 0.6f, w - 6f, h * 0.75f), 1);
            GUI.color = Color.white;
            Widgets.DrawBoxSolid(new Rect(body.center.x - 1f, body.y + 3f, 2f, 3f), PortalUIUtility.ColWindowBg);
        }

        private static void DrawIcon(Rect rect, string iconPath, Func<Texture2D> textureGetter, Color tint)
        {
            Color prev = GUI.color;
            try
            {
                GUI.color = tint;
                if (!iconPath.NullOrEmpty())
                {
                    Texture2D tex = textureGetter();
                    if (tex != null)
                    {
                        Widgets.DrawTextureFitted(rect, tex, 1f);
                        return;
                    }
                }

                float stroke = Mathf.Max(1f, rect.width / 8f);
                Widgets.DrawBoxSolid(new Rect(rect.center.x - stroke * 0.5f, rect.y, stroke, rect.height), tint);
                Widgets.DrawBoxSolid(new Rect(rect.x, rect.center.y - stroke * 0.5f, rect.width, stroke), tint);
                GUI.color = tint;
                Widgets.DrawBox(new Rect(rect.center.x - rect.width * 0.24f, rect.center.y - rect.height * 0.24f, rect.width * 0.48f, rect.height * 0.48f), 1);
                Widgets.DrawBoxSolid(new Rect(rect.center.x - stroke, rect.center.y - stroke, stroke * 2f, stroke * 2f), PortalUIUtility.ColWindowBg);
            }
            finally
            {
                GUI.color = prev;
            }
        }

        private static string InvokeBuildTooltip(PlayerAbilityWindow win, PlayerAbility ability, AcceptanceReport report)
        {
            if (MiBuildAbilityTooltip != null)
            {
                return (string)MiBuildAbilityTooltip.Invoke(win, new object[] { ability, report });
            }
            return ability.Def.LabelCap;
        }

        private static void InvokeHandleClick(PlayerAbilityWindow win, Rect rect, PlayerAbility ability, AcceptanceReport report)
        {
            if (MiHandleAbilityClick != null)
            {
                MiHandleAbilityClick.Invoke(win, new object[] { rect, ability, report });
                return;
            }

            if (Widgets.ButtonInvisible(rect))
            {
                if (report.Accepted)
                {
                    win.Manager.TryBeginCast(ability.Def);
                }
                else
                {
                    win.Manager.NotifyRejected(report.Reason.NullOrEmpty() ? "PAF_CannotCast".Translate().ToString() : report.Reason);
                }
            }
        }
    }
}
