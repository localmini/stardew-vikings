using System;
using HarmonyLib;
using Microsoft.Xna.Framework;
using StardewModdingAPI;
using StardewValley;

namespace StardewValley.Vikings
{
    public sealed class ModEntry : Mod
    {
        internal static IMonitor ModMonitor = null!;

        // "(BC)143" = Wooden Brazier, "(BC)149" = Iron Brazier, "(BC)146" = Campfire
        private const string StarterLightId = "(BC)143";
        private string StarterLightPlacedKey => $"{this.ModManifest.UniqueID}/StarterLightPlaced";

        public override void Entry(IModHelper helper)
        {
            ModMonitor = this.Monitor;

            var harmony = new Harmony(this.ModManifest.UniqueID);
            DaylightPatches.Apply(harmony);

            // SaveCreated handles the very first moment of a new game.
            // SaveLoaded handles reloading an unsaved Day 1 file.
            helper.Events.GameLoop.SaveCreated += this.OnSaveCreated;
            helper.Events.GameLoop.SaveLoaded += this.OnSaveLoaded;

            this.Monitor.Log("Nordic Daylight patches applied.", LogLevel.Debug);
        }

        private void OnSaveCreated(object? sender, EventArgs e)
        {
            this.TryPlaceStarterBrazier();
        }

        private void OnSaveLoaded(object? sender, EventArgs e)
        {
            if (Game1.IsMasterGame && Game1.Date.TotalDays == 0)
            {
                this.TryPlaceStarterBrazier();
            }
        }

        private void TryPlaceStarterBrazier()
        {
            Farm farm = Game1.getFarm();
            if (farm is null)
            {
                this.Monitor.Log($"Failed to place starter light, no farm found.", LogLevel.Debug);
                return;
            }

            // Place just to the right of the farmhouse porch steps (adjust as needed)
            Vector2 porchTile = new(farm.GetMainMailboxPosition().X - 2, farm.GetMainMailboxPosition().Y - 1);

            // Avoid overwriting anything if a custom farm map already has something there
            if (farm.Objects.ContainsKey(porchTile))
            {
                porchTile = new Vector2(porchTile.X, porchTile.Y - 2);
                if (farm.Objects.ContainsKey(porchTile))
                {
                    this.Monitor.Log($"Failed to place starter light, both positions occupied by other items.", LogLevel.Debug);
                    return;
                }
            }

            if (ItemRegistry.Create(StarterLightId) is StardewValley.Object brazier)
            {
                int pixelX = (int)porchTile.X * 64;
                int pixelY = (int)porchTile.Y * 64;

                // Runs Stardew's real placement logic (sets TileLocation, toggle state, and LightSource)
                if (brazier.placementAction(farm, pixelX, pixelY, Game1.player))
                {
                    if (farm.Objects.TryGetValue(porchTile, out StardewValley.Object placed))
                    {
                        placed.IsOn = true;
                        placed.initializeLightSource(porchTile);
                    }

                    this.Monitor.Log($"Placed lit starter light ({StarterLightId}) at {porchTile}.", LogLevel.Info);
                }
                else
                {
                    this.Monitor.Log($"placementAction returned false for {StarterLightId} at {porchTile}.", LogLevel.Warn);
                }
            }
            else
            {
                this.Monitor.Log($"Failed to place starter light, brazier not created.", LogLevel.Debug);
            }
        }
    }
}
