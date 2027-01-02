using System;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewValley;

namespace StardewValley.Vikings
{
    internal static class DaylightPatches
    {
        private readonly record struct DaylightKeyframe(int DayOfYear, int SunriseMinutes, int EndMinutes);

        // 3-hour (180 min) twilight ramps on both sides of the full-daylight window.
        private const float DawnDurationMinutes = 180f;
        private const float DuskDurationMinutes = 180f;

        private const int Spring01 = 0;
        private const int Spring14 = 13;
        private const int Summer01 = 28;
        private const int Summer14 = 41;
        private const int Fall01 = 56;
        private const int Fall14 = 69;
        private const int Winter01 = 84;
        private const int Winter14 = 97;
        private const int Spring01_wrapped = 112;
        private static readonly TimeOnly Spring01_dawn = new (08, 00);
        private static readonly TimeOnly Spring01_dusk = new (17, 00);
        private static readonly TimeOnly Spring14_dawn = new (07, 00);
        private static readonly TimeOnly Spring14_dusk = new (19, 00);
        private static readonly TimeOnly Summer01_dawn = new (06, 00);
        private static readonly TimeOnly Summer01_dusk = new (21, 00);
        private static readonly TimeOnly Summer14_dawn = new (05, 00);
        private static readonly TimeOnly Summer14_dusk = new (23, 00);
        private static readonly TimeOnly Fall01_dawn = Summer01_dawn;
        private static readonly TimeOnly Fall01_dusk = Summer01_dusk;
        private static readonly TimeOnly Fall14_dawn = Spring14_dawn;
        private static readonly TimeOnly Fall14_dusk = Spring14_dusk;
        private static readonly TimeOnly Winter01_dawn = Spring01_dawn;
        private static readonly TimeOnly Winter01_dusk = Spring01_dusk;
        private static readonly TimeOnly Winter14_dawn = new (09, 00);
        private static readonly TimeOnly Winter14_dusk = new (15, 00);
        private const int MinutesPerHour = 60;

        // Keyframes across the 112-day year (0 = Spring 1, 97 = Winter 14), plus wrapped Spring 1 (112).
        private static readonly DaylightKeyframe[] Keyframes =
        [
            new(Spring01,         Spring01_dawn.Hour * MinutesPerHour, Spring01_dusk.Hour * MinutesPerHour),
            new(Spring14,         Spring14_dawn.Hour * MinutesPerHour, Spring14_dusk.Hour * MinutesPerHour),
            new(Summer01,         Summer01_dawn.Hour * MinutesPerHour, Summer01_dusk.Hour * MinutesPerHour),
            new(Summer14,         Summer14_dawn.Hour * MinutesPerHour, Summer14_dusk.Hour * MinutesPerHour),
            new(Fall01,           Fall01_dawn.Hour   * MinutesPerHour, Fall01_dusk.Hour   * MinutesPerHour),
            new(Fall14,           Fall14_dawn.Hour   * MinutesPerHour, Fall14_dusk.Hour   * MinutesPerHour),
            new(Winter01,         Winter01_dawn.Hour * MinutesPerHour, Winter01_dusk.Hour * MinutesPerHour),
            new(Winter14,         Winter14_dawn.Hour * MinutesPerHour, Winter14_dusk.Hour * MinutesPerHour),
            new(Spring01_wrapped, Spring01_dawn.Hour * MinutesPerHour, Spring01_dusk.Hour * MinutesPerHour),
        ];

        public static void Apply(Harmony harmony)
        {
            harmony.Patch(
                original: AccessTools.Method(typeof(Game1), nameof(Game1.getStartingToGetDarkTime)),
                postfix: new HarmonyMethod(typeof(DaylightPatches), nameof(GetStartingToGetDarkTime_Postfix))
            );

            harmony.Patch(
                original: AccessTools.Method(typeof(Game1), nameof(Game1.getTrulyDarkTime)),
                postfix: new HarmonyMethod(typeof(DaylightPatches), nameof(GetTrulyDarkTime_Postfix))
            );

            harmony.Patch(
                original: AccessTools.Method(typeof(Game1), nameof(Game1.UpdateGameClock)),
                postfix: new HarmonyMethod(typeof(DaylightPatches), nameof(UpdateGameClock_Postfix))
            );
        }

        private static void GetStartingToGetDarkTime_Postfix(GameLocation location, ref int __result)
        {
            if (location is null || !location.IsOutdoors)
                return;

            var (_, endMinutes) = GetDaylightWindow();
            __result = MinutesToStardewTime(endMinutes);
        }

        private static void GetTrulyDarkTime_Postfix(GameLocation location, ref int __result)
        {
            if (location is null || !location.IsOutdoors)
                return;

            var (_, endMinutes) = GetDaylightWindow();
            __result = MinutesToStardewTime(endMinutes + (int)DuskDurationMinutes);
        }

        /// <summary>
        /// Runs after vanilla calculates Game1.outdoorLight each tick.
        /// Uses fractional time inside each 10-minute block for smooth dawn and dusk transitions.
        /// </summary>
        private static void UpdateGameClock_Postfix()
        {
            if (Game1.currentLocation is null || !Game1.currentLocation.IsOutdoors)
                return;

            var (sunriseMinutes, endMinutes) = GetDaylightWindow();
            float daylightFactor = GetDaylightSpanFactor(sunriseMinutes, endMinutes);
            float currentMinutes = GetContinuousMinutes();
            Color nightColor = Game1.eveningColor;

           // Compute desired darkness (1.0 = full night, 0.0 = full daylight)
            float darkness;
            if (currentMinutes < sunriseMinutes)
            {
                float dawnStart = sunriseMinutes - DawnDurationMinutes;
                float t = Math.Clamp((currentMinutes - dawnStart) / DawnDurationMinutes, 0f, 1f);

                // Stays visibly dim longer, then clears into full daylight right at sunriseMinutes
                float cleared = (float)Math.Pow(t, 1.85);
                darkness = 1f - cleared;
            }
            else if (currentMinutes > endMinutes)
            {
                float t = Math.Clamp((currentMinutes - endMinutes) / DuskDurationMinutes, 0f, 1f);

                // Starts dimming more noticeably right after endMinutes
                darkness = (float)Math.Pow(t, 0.65);
            }
            else
            {
                darkness = 0f;
            }

            // Cap night darkness during peak summer ("White Nights")
            if (daylightFactor > 0.65f)
            {
                float summerIntensity = MathHelper.Clamp((daylightFactor - 0.65f) / 0.35f, 0f, 1f);
                float maxDarkness = MathHelper.Lerp(1.0f, 0.35f, summerIntensity);
                darkness = Math.Min(darkness, maxDarkness);
            }

            // Keep nightColor's hue/RGB and modulate alpha with a slight perceptual floor during ramps
            byte alpha = (byte)Math.Clamp(nightColor.A * darkness, 0f, byte.MaxValue);
            Game1.outdoorLight = darkness <= 0.001f
                ? Color.Transparent
                : new Color(nightColor.R, nightColor.G, nightColor.B, alpha);

            Game1.outdoorLight = Color.Lerp(Color.Transparent, nightColor, darkness);
        }

        /// <summary>
        /// Returns the current time in minutes including fractional progress within the active 10-minute tick.
        /// </summary>
        private static float GetContinuousMinutes()
        {
            float baseMinutes = StardewTimeToMinutes(Game1.timeOfDay);
            float intervalMs = Game1.realMilliSecondsPerGameTenMinutes + (Game1.currentLocation?.ExtraMillisecondsPerInGameMinute ?? 0) * 10f;
            if (intervalMs <= 0f)
                return baseMinutes;

            float fraction = Math.Clamp(Game1.gameTimeInterval / intervalMs, 0f, 1f);
            return baseMinutes + (fraction * 10f);
        }

        private static (int SunriseMinutes, int EndMinutes) GetDaylightWindow()
        {
            int seasonIndex = Game1.season switch
            {
                Season.Spring => 0,
                Season.Summer => 1,
                Season.Fall => 2,
                Season.Winter => 3,
                _ => 0
            };

            int dayOfYear = (seasonIndex * 28) + Math.Clamp(Game1.dayOfMonth - 1, 0, 27);

            for (int i = 0; i < Keyframes.Length - 1; i++)
            {
                DaylightKeyframe start = Keyframes[i];
                DaylightKeyframe end = Keyframes[i + 1];

                if (dayOfYear >= start.DayOfYear && dayOfYear <= end.DayOfYear)
                {
                    int span = end.DayOfYear - start.DayOfYear;
                    float t = span == 0 ? 0f : (dayOfYear - start.DayOfYear) / (float)span;
                    float smoothT = MathHelper.SmoothStep(0f, 1f, t);

                    int sunrise = (int)Math.Round(MathHelper.Lerp(start.SunriseMinutes, end.SunriseMinutes, smoothT));
                    int endTime = (int)Math.Round(MathHelper.Lerp(start.EndMinutes, end.EndMinutes, smoothT));
                    return (sunrise, endTime);
                }
            }

            return (Keyframes[0].SunriseMinutes, Keyframes[0].EndMinutes);
        }

        private static float GetDaylightSpanFactor(int sunriseMinutes, int endMinutes)
        {
            const float minSpan = 6 * 60f;
            const float maxSpan = 18 * 60f;
            int span = Math.Max(0, endMinutes - sunriseMinutes);
            return Math.Clamp((span - minSpan) / (maxSpan - minSpan), 0f, 1f);
        }

        private static int StardewTimeToMinutes(int stardewTime)
        {
            int hours = stardewTime / 100;
            int minutes = stardewTime % 100;
            return (hours * 60) + minutes;
        }

        private static int MinutesToStardewTime(int totalMinutes)
        {
            int hours = totalMinutes / 60;
            int minutes = totalMinutes % 60;
            return (hours * 100) + minutes;
        }
    }
}
