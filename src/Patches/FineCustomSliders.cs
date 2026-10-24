using System;
using System.Globalization;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FFUIOverhaul.Patches
{
    /// <summary>
    /// Finer steps and visible numbers on the New Settlement custom-settings sliders.
    ///
    /// Vanilla gives each resource and wildlife slider four stops — None, Low, Normal and
    /// High — which multiply what the map spawns by 0, 0.25, 1 and 3, with nothing in between
    /// and no number shown (SettingsManager.CstmOptionLevelToMult). The knowledge-point slider
    /// has three — Slow, Normal and Fast — which TechTreeManager.Awake turns into -30%, 0 and
    /// +30% on the research rate. This gives the spawn sliders stops at 0, 0.25, 0.5, 0.75, 1,
    /// 2 and 3, the research slider the same without 0, and labels every stop with its
    /// multiplier.
    ///
    /// Storage is save-safe. The game keeps each setting as a byte (CstmOptionLevel) and saves
    /// it as one, unvalidated. A stop that vanilla already has keeps its vanilla byte; the rest
    /// are encoded as 100 + multiplier / 0.05, a range no vanilla value uses. Spawn systems
    /// read their multiplier through CstmOptionLevelToMult, which decodes it; the research rate
    /// is set in TechTreeManager.Awake, which is patched to decode it too. A town made with a
    /// new stop and opened without Keep Clarity plays that setting at 1×, which is how the game
    /// reads a value it doesn't know.
    ///
    /// On the setup screen the slider value is only a position; the SetCustomSliderText methods
    /// turn it into the stored byte, and the ResetCustomGameSlider methods are where the game
    /// gives each slider its range. A position is read in whatever layout its slider has, so
    /// turning the setting on or off while the screen exists can never misread one.
    /// </summary>
    internal static class FineCustomSliders
    {
        /// <summary>The resource and wildlife sliders. Vanilla's None, Low, Normal and High are 0, 0.25, 1 and 3.</summary>
        internal static readonly SliderKind Spawns = new SliderKind(
            stops: new[] { 0f, 0.25f, 0.5f, 0.75f, 1f, 2f, 3f },
            vanillaStops: new[] { 0f, 0.25f, 1f, 3f },
            noneMult: 0f, lowMult: 0.25f, highMult: 3f);

        /// <summary>
        /// The knowledge-point slider. Vanilla's Slow, Normal and Fast are 0.7, 1 and 1.3, so
        /// here every new stop but 1× is encoded: the vanilla Low and High bytes already mean
        /// something else.
        /// </summary>
        internal static readonly SliderKind Research = new SliderKind(
            stops: new[] { 0.25f, 0.5f, 0.75f, 1f, 2f, 3f },
            vanillaStops: new[] { 0.7f, 1f, 1.3f },
            noneMult: 1f, lowMult: 0.7f, highMult: 1.3f);

        private const byte EncodedBase = 100;
        private const float EncodedStep = 0.05f;

        private static bool _loggedError;

        internal static bool Enabled =>
            FFUIOverhaulMod.FineCustomSliders != null && FFUIOverhaulMod.FineCustomSliders.Value;

        internal static void LogOnce(string msg)
        {
            if (_loggedError) return;
            _loggedError = true;
            FFUIOverhaulMod.Log.Warning("[FineCustomSliders] " + msg + " (the game's own sliders take over)");
        }

        internal static bool IsEncoded(SettingsManager.CstmOptionLevel level) => (byte)level >= EncodedBase;

        internal static float Decode(SettingsManager.CstmOptionLevel level) => ((byte)level - EncodedBase) * EncodedStep;

        internal static SettingsManager.CstmOptionLevel Encode(float mult)
        {
            int steps = Mathf.Clamp(Mathf.RoundToInt(mult / EncodedStep), 0, byte.MaxValue - EncodedBase);
            return (SettingsManager.CstmOptionLevel)(EncodedBase + steps);
        }

        /// <summary>The stop nearest a multiplier; a tie goes to the stop nearer 1×.</summary>
        internal static int NearestStop(float[] stops, float mult)
        {
            int best = 0;
            for (int i = 1; i < stops.Length; i++)
            {
                float d = Mathf.Abs(stops[i] - mult);
                float bestD = Mathf.Abs(stops[best] - mult);
                bool tie = Mathf.Abs(d - bestD) < 0.0001f;
                if ((!tie && d < bestD) || (tie && Mathf.Abs(stops[i] - 1f) < Mathf.Abs(stops[best] - 1f))) best = i;
            }
            return best;
        }

        /// <summary>The multiplier in the game language's number format: "0.5×", or "0,5×" in German.</summary>
        internal static string Times(float mult)
        {
            CultureInfo culture;
            try { culture = I2.Loc.LocalizationManager.CurrentCulture ?? CultureInfo.CurrentCulture; }
            catch { culture = CultureInfo.CurrentCulture; }
            return mult.ToString("0.##", culture) + "×";
        }

        /// <summary>"None" for nothing, the multiplier otherwise.</summary>
        internal static string Label(float mult) =>
            mult <= 0f ? global::LocalizationManager.instance.Localize("StartScreen_Custom_Option_Level_None") : Times(mult);

        /// <summary>Vanilla's four colours at 0, 0.25, 1 and 3, blended in between.</summary>
        internal static Color ColorFor(float mult)
        {
            if (mult <= 0f) return UIStartMenu_NewSettlement.colorNone;
            if (mult < 1f)
                return Color.Lerp(UIStartMenu_NewSettlement.colorLow, UIStartMenu_NewSettlement.colorMed, Mathf.InverseLerp(0.25f, 1f, mult));
            return Color.Lerp(UIStartMenu_NewSettlement.colorMed, UIStartMenu_NewSettlement.colorHigh, Mathf.InverseLerp(1f, 3f, mult));
        }

        /// <summary>Sets a slider's label and colour from its multiplier.</summary>
        internal static void Show(TextMeshProUGUI? text, float mult)
        {
            if (text == null) return;
            text.text = Label(mult);
            text.color = ColorFor(mult);
        }

        /// <summary>Widens a slider to the kind's stops, starting at 1×.</summary>
        internal static bool TryWiden(SliderKind kind, Slider slider, TextMeshProUGUI tmp)
        {
            if (!Enabled || slider == null) return false;
            try
            {
                slider.wholeNumbers = true;
                slider.minValue = 0f;
                slider.maxValue = kind.Stops.Length - 1;
                slider.value = kind.NormalStop;
                if (tmp != null) tmp.color = UIStartMenu_NewSettlement.colorMed;
                return true;
            }
            catch (Exception e)
            {
                LogOnce("range: " + e.Message);
                return false;
            }
        }

        /// <summary>
        /// Reads a slider position in the slider's own layout, stores its level and shows its
        /// multiplier. A vanilla-layout slider only gets numbers while the setting is on. False
        /// leaves it to the game.
        /// </summary>
        internal static bool TrySetLabel(SliderKind kind, Slider slider, float sliderVal, TextMeshProUGUI text,
            ref SettingsManager.CstmOptionLevel level)
        {
            try
            {
                float[]? stops = kind.IsWidened(slider) ? kind.Stops : Enabled ? kind.VanillaStops : null;
                if (stops == null) return false;

                float mult = stops[Mathf.Clamp(Mathf.RoundToInt(sliderVal), 0, stops.Length - 1)];
                level = kind.ToLevel(mult);
                Show(text, mult);
                return true;
            }
            catch (Exception e)
            {
                LogOnce("label: " + e.Message);
                return false;
            }
        }
    }

    /// <summary>One kind of slider: its stops with and without this mod, and what its levels mean.</summary>
    internal sealed class SliderKind
    {
        /// <summary>This mod's stops, left to right.</summary>
        internal readonly float[] Stops;

        /// <summary>Vanilla's stops, by vanilla slider position.</summary>
        internal readonly float[] VanillaStops;

        private readonly float _none, _low, _high;

        internal SliderKind(float[] stops, float[] vanillaStops, float noneMult, float lowMult, float highMult)
        {
            Stops = stops;
            VanillaStops = vanillaStops;
            _none = noneMult;
            _low = lowMult;
            _high = highMult;
        }

        internal int NormalStop => Array.IndexOf(Stops, 1f);

        /// <summary>True when the slider has this mod's stops rather than vanilla's.</summary>
        internal bool IsWidened(Slider? slider) =>
            slider != null && Mathf.RoundToInt(slider.maxValue) == Stops.Length - 1;

        internal float[] StopsOf(Slider? slider) => IsWidened(slider) ? Stops : VanillaStops;

        /// <summary>The multiplier a stored level stands for. An unknown byte reads as 1×, as the game reads it.</summary>
        internal float MultOf(SettingsManager.CstmOptionLevel level)
        {
            switch (level)
            {
                case SettingsManager.CstmOptionLevel.COL_Normal: return 1f;
                case SettingsManager.CstmOptionLevel.COL_None: return _none;
                case SettingsManager.CstmOptionLevel.COL_Low: return _low;
                case SettingsManager.CstmOptionLevel.COL_High: return _high;
                default: return FineCustomSliders.IsEncoded(level) ? FineCustomSliders.Decode(level) : 1f;
            }
        }

        /// <summary>The level stored for a multiplier: the vanilla byte when vanilla has that stop, encoded otherwise.</summary>
        internal SettingsManager.CstmOptionLevel ToLevel(float mult)
        {
            if (Mathf.Approximately(mult, 1f)) return SettingsManager.CstmOptionLevel.COL_Normal;
            if (Mathf.Approximately(mult, _low)) return SettingsManager.CstmOptionLevel.COL_Low;
            if (Mathf.Approximately(mult, _high)) return SettingsManager.CstmOptionLevel.COL_High;
            if (Mathf.Approximately(mult, _none)) return SettingsManager.CstmOptionLevel.COL_None;
            return FineCustomSliders.Encode(mult);
        }
    }

    /// <summary>
    /// Decodes the new stops for every spawn system. Always on, whatever the setting says, so a
    /// town made with a new stop keeps it.
    /// </summary>
    [HarmonyPatch(typeof(SettingsManager), nameof(SettingsManager.CstmOptionLevelToMult))]
    public class PatchCstmOptionLevelToMult
    {
        public static bool Prefix(SettingsManager.CstmOptionLevel lvl, ref float __result)
        {
            if (!FineCustomSliders.IsEncoded(lvl)) return true;
            __result = FineCustomSliders.Decode(lvl);
            return false;
        }
    }

    /// <summary>
    /// Sets the research rate for a new stop. The game's switch in Awake doesn't know the
    /// encoded byte and would log an error, so it sees Normal while it runs; the real level
    /// goes back afterwards, even if Awake throws, so the town still saves it.
    /// </summary>
    [HarmonyPatch(typeof(TechTreeManager), "Awake")]
    public class PatchResearchRate
    {
        public static void Prefix(out SettingsManager.CstmOptionLevel? __state)
        {
            __state = null;
            if (!FineCustomSliders.IsEncoded(SettingsManager.cstmKpu)) return;
            __state = SettingsManager.cstmKpu;
            SettingsManager.cstmKpu = SettingsManager.CstmOptionLevel.COL_Normal;
        }

        public static Exception? Finalizer(Exception? __exception, TechTreeManager __instance, SettingsManager.CstmOptionLevel? __state)
        {
            if (__state.HasValue)
            {
                SettingsManager.cstmKpu = __state.Value;
                // The game applies it as rate + rate × multiplier, so 0.5× is -0.5.
                if (__instance != null)
                    __instance.cstmKpUnitsGenerationMultiplier = FineCustomSliders.Research.MultOf(__state.Value) - 1f;
            }
            return __exception;
        }
    }

    /// <summary>Gives each resource and wildlife slider the finer stops, starting at 1×.</summary>
    [HarmonyPatch(typeof(UIStartMenu_NewSettlement), "ResetCustomGameSlider")]
    public class PatchFineSliderRange
    {
        public static bool Prefix(Slider slider, TextMeshProUGUI tmp) =>
            !FineCustomSliders.TryWiden(FineCustomSliders.Spawns, slider, tmp);
    }

    /// <summary>Gives the knowledge-point slider the finer stops, starting at 1×.</summary>
    [HarmonyPatch(typeof(UIStartMenu_NewSettlement), "ResetCustomGameSliderSlowNormalFast")]
    public class PatchResearchSliderRange
    {
        public static bool Prefix(Slider slider, TextMeshProUGUI tmp) =>
            !FineCustomSliders.TryWiden(FineCustomSliders.Research, slider, tmp);
    }

    /// <summary>Turns a resource or wildlife slider position into its stored byte, and labels it.</summary>
    [HarmonyPatch(typeof(UIStartMenu_NewSettlement), "SetCustomSliderText",
        new[] { typeof(Slider), typeof(float), typeof(TextMeshProUGUI), typeof(SettingsManager.CstmOptionLevel) },
        new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Ref })]
    public class PatchFineSliderText
    {
        public static bool Prefix(Slider slider, float sliderVal, TextMeshProUGUI text, ref SettingsManager.CstmOptionLevel cstmOption) =>
            !FineCustomSliders.TrySetLabel(FineCustomSliders.Spawns, slider, sliderVal, text, ref cstmOption);
    }

    /// <summary>Turns the knowledge-point slider position into its stored byte, and labels it.</summary>
    [HarmonyPatch(typeof(UIStartMenu_NewSettlement), "SetCustomSliderTextSlowNormalFast",
        new[] { typeof(Slider), typeof(float), typeof(TextMeshProUGUI), typeof(SettingsManager.CstmOptionLevel) },
        new[] { ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Normal, ArgumentType.Ref })]
    public class PatchResearchSliderText
    {
        public static bool Prefix(Slider slider, float sliderVal, TextMeshProUGUI text, ref SettingsManager.CstmOptionLevel cstmOption) =>
            !FineCustomSliders.TrySetLabel(FineCustomSliders.Research, slider, sliderVal, text, ref cstmOption);
    }

    /// <summary>
    /// The in-game difficulty window lists a town's custom settings. New stops always show as
    /// numbers there (the game can't label them); vanilla ones do while the setting is on.
    /// </summary>
    [HarmonyPatch(typeof(UIDifficultyLevelQuickView), "SetCustomSliderText",
        new[] { typeof(TextMeshProUGUI), typeof(SettingsManager.CstmOptionLevel) })]
    public class PatchQuickViewSliderText
    {
        public static bool Prefix(TextMeshProUGUI text, SettingsManager.CstmOptionLevel cstmOption) =>
            !QuickView.TryShow(FineCustomSliders.Spawns, text, cstmOption);
    }

    [HarmonyPatch(typeof(UIDifficultyLevelQuickView), "SetCustomSliderTextSlowNormalFast",
        new[] { typeof(TextMeshProUGUI), typeof(SettingsManager.CstmOptionLevel) })]
    public class PatchQuickViewResearchText
    {
        public static bool Prefix(TextMeshProUGUI text, SettingsManager.CstmOptionLevel cstmOption) =>
            !QuickView.TryShow(FineCustomSliders.Research, text, cstmOption);
    }

    internal static class QuickView
    {
        internal static bool TryShow(SliderKind kind, TextMeshProUGUI text, SettingsManager.CstmOptionLevel level)
        {
            if (!FineCustomSliders.Enabled && !FineCustomSliders.IsEncoded(level)) return false;
            try
            {
                FineCustomSliders.Show(text, kind.MultOf(level));
                return true;
            }
            catch (Exception e)
            {
                FineCustomSliders.LogOnce("quick view: " + e.Message);
                return false;
            }
        }
    }

    /// <summary>The game logs an error for a level it doesn't know; give the new stops their blended colour.</summary>
    [HarmonyPatch(typeof(UIStartMenu_NewSettlement), nameof(UIStartMenu_NewSettlement.GetCustomSliderTextColor))]
    public class PatchFineSliderColor
    {
        public static bool Prefix(SettingsManager.CstmOptionLevel cstmOption, ref Color __result)
        {
            if (!FineCustomSliders.IsEncoded(cstmOption)) return true;
            __result = FineCustomSliders.ColorFor(FineCustomSliders.Decode(cstmOption));
            return false;
        }
    }
}
