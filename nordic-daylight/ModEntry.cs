using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;

namespace StardewValley.Vikings
{
    public sealed class ModEntry : Mod
    {
        internal static IMonitor ModMonitor = null!;

        public override void Entry(IModHelper helper)
        {
            ModMonitor = this.Monitor;

            var harmony = new Harmony(this.ModManifest.UniqueID);
            DaylightPatches.Apply(harmony);

            this.Monitor.Log("Nordic Daylight patches applied.", LogLevel.Debug);
        }
    }
}
