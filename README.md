# Courtly Profit 1.0.0
A read-only market assistant for Final Fantasy XIV / Dalamud API 15, targeting .NET 10 and Patch 7.5x. Defaults to Primal / Leviathan.

## Install via Dalamud custom repository
1. Open `/xlsettings` in FFXIV.
2. In **Experimental → Custom Plugin Repositories**, paste this URL:
   
   ```text
   https://raw.githubusercontent.com/mjtaylor31666/CourtlyProfit/main/pluginmaster.json
   ```
3. Click the **+** button, make sure the repository is enabled, and save/apply.
4. Open `/xlplugins`, search for **Courtly Profit**, and select Install.
5. Type `/cprofit` to open the plugin.

The custom repository uses the compiled [latest.zip](https://raw.githubusercontent.com/mjtaylor31666/CourtlyProfit/main/latest.zip) from the main branch. If you previously installed a local dev build, remove the dev plugin location before switching to the custom repository to avoid duplicate plugin instances.

## Alternative: manual local install (compiled release)
1. Extract latest.zip to a permanent folder, for example `C:\FFXIVPlugins\CourtlyProfit`. Keep the DLL, JSON manifest and deps.json together. Do not run or try to open the DLL directly.
2. In FFXIV with XIVLauncher/Dalamud active, enter `/xlsettings`.
3. Open **Experimental → Dev Plugin Locations** and add the absolute path to `CourtlyProfit.dll` from the extracted folder. Save/apply settings.
4. In `/xlplugins`, look for the dev plugin **Courtly Profit** and enable it if necessary.
5. Enter `/courtlyprofit` or `/cprofit`. On first open, prices load automatically. You can click **Refresh prices** any time.

If Dalamud warns that this is an incompatible API level, check that your installed Dalamud is API 15. Development plugins are not reviewed by the official repository. This plugin is provided as a personal-use local build, not an official release. Third-party tools are not officially permitted by Square Enix.

## Use
- Ranking: all ten Courtly Lover weapons crafted with Master Blacksmith XII (i770): Sword, Baghnakhs, Labrys, Daggers, Greatsword, Pistol, Blade, Gunblade, War Scythe, Twinfangs.
- Pick any Primal selling world; Leviathan is default. Source ingredients from all eight worlds, or choose local-only purchases for convenience.
- Use the craft quantity control (1–20); each row reflects the full batch, not per-weapon costs. Tick **HQ crafting materials** if you need starting quality from HQ inputs. Only tick **Use owned clusters** if you have enough clusters for the entire batch.
- Choose a weapon row. The shopping table specifies exact entire stacks, quantity, world, normal or high quality, unit price, buyer-tax-inclusive cost, and data age. A surplus indicator identifies leftover items.
- Copy shopping list groups stacks by world. Material and weapon buttons open the corresponding Universalis item page. Use the checkboxes as a temporary shopping checklist.
- The main rank uses a conservative sale target: the lower of the recent seven-day local HQ median and the lowest local HQ ask minus one gil. If no HQ ask exists, it uses the median. No median or stale home-world market data means no conservative estimate.
- Asking-price upside is separate and deliberately speculative. A weapon currently listed at 500,000 may normally sell for far less.
- The engine uses all listings returned by the Universalis DC endpoint and a 0/1 whole-stack minimum-cost optimizer. Buyer taxes use the API stack tax if available, otherwise estimated 5%; the seller fee defaults to 5% (adjustable).
- Stale material listings are excluded, based on each world's upload time where available. A missing stack is shown explicitly and an incomplete recipe isn't assigned a zero cost.

## Limitations
Universalis is crowdsourced, not a direct feed from Square Enix. Uploaded listings may already be unavailable. The API limits recent history to at most 200 entries; actual demand may be greater than observed. Profit assumes successful HQ synthesis; materials selected at normal quality may not be sufficient for your rotation. It does not model crafting food, medicine, time, teleport charges, actual inventory, retainer inventory, or raw-material subcraft alternatives; no value is assigned to leftovers. It does not inspect or automate in-game market purchases or crafting. It queries public market data only. The vendor-exchange routes are not included; this is a market-board comparison tool.

## Build
Requires .NET 10 SDK and installed Dalamud API 15 assemblies. Set the `DALAMUD_HOME` environment variable to the current Dalamud Hooks/dev directory (contains Dalamud.dll). Then run:
```powershell
dotnet build .\CourtlyProfit\CourtlyProfit.csproj -c Release
```
Output: `CourtlyProfit/bin/Release/net10.0-windows/`. Keep the DLL and adjacent manifest. No other third-party libraries need to be distributed.

## Tests
```powershell
dotnet run --project .\Tests\Tests.csproj -c Release
dotnet run --project .\Tests\Tests.csproj -c Release -- --live
```
The second command fetches real market listings and recent local HQ sales. A network outage or empty/stale market can make that optional smoke test fail. Tested offline optimizer and live Universalis API; not tested in a running FFXIV/Dalamud game client.

## Data references
- Recipe quantities: https://na.finalfantasyxiv.com/lodestone/topics/detail/06944d892fd98cc00b2a28ff77edbafa4f7eef54 (Patch 7.4 official crafting recipe table)
- Market data: https://universalis.app and https://docs.universalis.app/
- Dalamud development docs: https://dalamud.dev/
