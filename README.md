<p align="center">
  <img src="logo.jpg" alt="Grand Theft Idiots" width="640">
</p>

<h1 align="center">Grand Theft Idiots - Mod SDK</h1>

<p align="center">
  <b>A chaotic free-for-all heist game where you backstab your friends for the biggest payout.</b><br>
  Trigger fire alarms, tase your rivals, and steal their loot right out of their hands.<br>
  Race to the getaway van before the cops arrive, because until you extract, nothing you stole is truly yours.
</p>

<p align="center">
  <a href="https://store.steampowered.com/app/4919380/Grand_Theft_Idiots/">
    <img src="https://img.shields.io/badge/Steam-Wishlist%20Now-1b2838?style=for-the-badge&logo=steam&logoColor=white" alt="Steam">
  </a>
  <a href="https://discord.gg/azsScpGF5p">
    <img src="https://img.shields.io/badge/Discord-Join%20the%20Idiots-5865F2?style=for-the-badge&logo=discord&logoColor=white" alt="Discord">
  </a>
  <a href="https://unity.com/products/unity-personal">
    <img src="https://img.shields.io/badge/Unity-6000.3.14f1-000000?style=for-the-badge&logo=unity&logoColor=white" alt="Unity 6000.3.14f1">
  </a>
  <img src="https://img.shields.io/badge/BepInEx-6.0.0--be.755-a05a2c?style=for-the-badge" alt="BepInEx">
  <img src="https://img.shields.io/badge/License-MIT-4c9a2a?style=for-the-badge" alt="MIT License">
</p>

---

If you only want to build a map, skip straight to section 8. You will need Unity installed first (see "Requirements for building maps" at the start of that section).

<p align="center">
  <b>⚠️ Demo Compatibility ⚠️</b><br>
  The Grand Theft Idiots Demo is not compatible with the Mod SDK.
</p>

---

## 1. Install the correct BepInEx version

Grand Theft Idiots is built on **Unity 6 (6000.x), Mono, 64-bit**, so it requires a compatible BepInEx build.

Use **BepInEx-Unity.Mono-win-x64-6.0.0-be.755+3fab71a**:

https://builds.bepinex.dev/projects/bepinex_be/755/BepInEx-Unity.Mono-win-x64-6.0.0-be.755%2B3fab71a.zip

### Setup steps

1. Download BepInEx
2. Extract all files into the game root folder (where the `.exe` is located)
3. Launch the game once to generate required folders (`BepInEx`, `plugins`, configs, etc.)

---

## 2. Installing mods (manual method)

Mods are compiled as `.dll` files created from a BepInEx plugin project.

1. Build the mod project in Visual Studio
2. Find the output `.dll`, usually in `bin/Release` or `bin/Debug`
3. Place the `.dll` into the plugins folder:

```
C:\Program Files (x86)\Steam\steamapps\common\Grand Theft Idiots\BepInEx\plugins
```

4. Start the game
5. Mods load automatically on startup if installed correctly

---

## 3. Installing mods (Thunderstore / r2modman)

Mods can also be installed using a mod manager, either **Thunderstore Mod Manager** or **r2modman**.

1. Install either manager
2. Create a profile for **Grand Theft Idiots**
3. Install mods directly through the manager
4. Click **Start Modded** to launch the game with mods enabled

This method handles installation paths and dependencies automatically, making it easier than manual setup.

---

<details>
<summary><b>4. Folder structure reference</b></summary>

<br>

After installing BepInEx correctly, your game directory should look like this:

```
Grand Theft Idiots/
├── BepInEx/
│   ├── config/
│   ├── plugins/   <- mods and maps go here
│   ├── LogOutput.log
├── doorstop_config.ini
├── winhttp.dll
├── Grand Theft Idiots.exe
```

</details>

---

## 5. Accessing game code: reflection vs DLL reference

There are two ways to interact with the game's code from a mod.

**Reflection** finds and accesses types and fields at runtime without any direct reference to the game's assemblies. It compiles with just BepInEx and UnityEngine, so your mod will not break if the game updates and the DLLs change. The tradeoff is more boilerplate and no compiler help if a field name changes. See `ReflectionExample` for a working demonstration.

**DLL reference** means adding `Assembly-CSharp.dll` (and any others you need) directly to your project. You get full IntelliSense, compile-time checks, and much simpler code. The tradeoff is that your mod will fail to compile if those DLLs change between game updates. A plain reference only exposes what the game marks `public`, and most of the game's tuning values are `private` (the player's walk, run and sprint speeds are, for example). The fix is to **publicize** the reference, which makes every private and internal member of the game's code accessible from your code. It is a compile-time change only and does not touch the game. See the "Publicizing" step below, and `DllExample` for a working demonstration.

For simple local mods, or anything that only touches a few fields, reflection is fine. For larger mods that interact with many game systems, a DLL reference is usually easier to work with.

### Setting up a DLL reference

The game DLLs are in:

```
Grand Theft Idiots/Grand Theft Idiots_Data/Managed/
```

The ones you will most commonly need:

| DLL | Contains |
|-----|----------|
| `Assembly-CSharp.dll` | All game-specific code (PlayerController, GTINetworkManager, etc.) |
| `Mirror.dll` | Networking (NetworkBehaviour, NetworkServer, etc.) |
| `UnityEngine.CoreModule.dll` | Core Unity types |

Add them to your `.csproj` like this, with `Private=false` so they are not bundled into your output DLL:

```xml
<Reference Include="Assembly-CSharp">
  <HintPath>$(ManagedDir)\Assembly-CSharp.dll</HintPath>
  <Private>false</Private>
</Reference>
<Reference Include="Mirror">
  <HintPath>$(ManagedDir)\Mirror.dll</HintPath>
  <Private>false</Private>
</Reference>
```

`Private=false` is important. The game already has these DLLs at runtime, and bundling them into your mod would cause conflicts.

### Publicizing (reach private fields and methods)

Add the `BepInEx.AssemblyPublicizer.MSBuild` package and mark the game reference with `Publicize="true"`:

```xml
<Reference Include="Assembly-CSharp" Publicize="true">
  <HintPath>$(ManagedDir)\Assembly-CSharp.dll</HintPath>
  <Private>false</Private>
</Reference>

<ItemGroup>
  <PackageReference Include="BepInEx.AssemblyPublicizer.MSBuild" Version="0.4.3" PrivateAssets="all" />
</ItemGroup>
```

After that, code like `player._walkSpeed = 8f;` compiles even though the field is private in the game, and the same goes for private methods, properties and nested types. It works at runtime too, because Unity's Mono does not enforce member access between assemblies. Do the same for any other game assembly you reference.

Things to know:

* You are touching internals, so a game update can rename or remove them. The compiler tells you at build time (the reflection approach only tells you at runtime). Prefer a member the game exposes publicly when one exists.
* The repository includes a `nuget.config` that restores from nuget.org only. If your own machine has a stale or missing local NuGet source, restore fails without it.
* Changing a private value on your own client is fine. Anything that other players must agree on needs the mod on every machine (leave `GTICompat` at `Everyone`, section 6).

---

## 6. Host and client mod matching

Grand Theft Idiots checks mods during the join handshake. By default, **a mod must be installed on the host and every client at the same version**. If you join a host whose mods you do not have, or the other way around, you are rejected with a list of what to fix.

A mod can relax that by declaring a compatibility level. Add a single `const string` named `GTICompat` to your plugin class:

```csharp
[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public class Plugin : BaseUnityPlugin
{
    public const string GTICompat = "ClientOnly";
}
```

| Value | Meaning | Use for |
|-------|---------|---------|
| `Everyone` *(default if omitted)* | Host and every client must have it, versions must match | New content, gameplay changes, anything that syncs |
| `ClientOnly` | Purely local, never checked by the join gate | FOV, keybinds, speed mods, cosmetic-only UI |
| `ServerOnly` | Only the host needs it, clients do not | Host-side economy and spawn tweaks with no client code |

Notes:

* The value is case-insensitive, so `"client"`, `"server"` and `"all"` also work.
* Omitting `GTICompat`, or typing it wrong, is treated as `Everyone`, which is the safe default.
* When in doubt, leave it as `Everyone`. Only mark a mod `ClientOnly` if it genuinely has no effect on anyone else's game.
* **Custom maps are not mods and never touch this gate.** Missing a map does not stop you joining a lobby. The game runs its own availability check once a host actually picks the map, covered in section 8.

### The Mods screen

The main menu has a **Mods** button that lists every installed plugin: its name, version, who needs it (from `GTICompat`) and a description. Each mod has an ON/OFF switch that takes effect **immediately**, with no restart, and the choice is remembered for next launch. A mod that is switched off is left out of the host and client mod check above, since it is inert.

Nothing is renamed or deleted: your DLL stays in `BepInEx/plugins` and keeps loading as normal. When the player switches a mod off, the game makes it inert while it stays in memory:

1. Your `OnGTIModDisabled()` runs, if you wrote one (see below).
2. Every Harmony patch whose patch method lives in your assembly is removed. This is matched on the code, not on your Harmony ID, so it works whatever ID you used. Other mods' patches on the same method are untouched.
3. Your plugin component is disabled and its coroutines stopped, so `Update`, `OnGUI` and friends go quiet.

Switching it back on reverses all three: the patches are re-applied, the component is re-enabled and `OnGTIModEnabled()` runs.

**What the game cannot undo for you.** It has no way of knowing about things your mod did on its own: objects it spawned, events it subscribed to, values it changed, static state. If your mod does any of that, clean it up in `OnGTIModDisabled()` and redo it in `OnGTIModEnabled()`. Both are optional, public or private, take no parameters, and a mod without them is simply silenced and unpatched. Also, a mod that is switched off at launch has already run its `Awake` by the time the game can switch it off, so anything done only in `Awake` needs the hook to be undone.

```csharp
// Runs when the player switches the mod off.
public void OnGTIModDisabled() { RestoreMySettings(); }

// Runs when the player switches it back on.
public void OnGTIModEnabled() { ApplyMySettings(); }
```

To give your mod a description on that screen, add one more `const string` next to `GTICompat`:

```csharp
public const string GTIDescription = "Press F1 to move 4x faster.";
```

---

## 7. Example mods

Two example projects are included, showing the same mod written both ways.

### ReflectionExample

A local player speed boost toggled with F1. It demonstrates how to access game types and fields at runtime without referencing any game DLLs directly. The mod compiles with only BepInEx and UnityEngine, making it resilient to game updates.

Declared as `ClientOnly` because it only affects the local player's movement and nothing is synced over the network.

### DllExample

The same speed boost, rewritten using a direct `Assembly-CSharp.dll` reference. `PlayerController` and Mirror's `NetworkClient.localPlayer` are used as normal typed code, so you get IntelliSense and compile-time checks and no scene search. The speed fields are private in the game, so the project publicizes `Assembly-CSharp` (see "Publicizing" in section 5) and the code just writes `player._walkSpeed`. If the game renames a field, the project stops compiling and tells you which line. Compare this side by side with `ReflectionExample` to understand the tradeoff.

Both examples keep the boost on when you move between the garage and a heist, because the player object is recreated each time.

Also declared `ClientOnly`.

---

## 8. Custom maps

A map is **data**, not code. It ships as an AssetBundle plus a small JSON manifest sitting next to it, with no plugin and no DLL involved:

```
BepInEx/plugins/CoolMapPack/
├── demomap_map              <- your exported bundle
└── demomap_map.gtimap.json  <- the manifest
```

```json
{
    "id": "com.yourname.demomap",
    "name": "Demo Map",
    "version": "1.0.0",
    "bundle": "demomap_map"
}
```

The SDK's exporter writes both files for you, so you never hand-edit the JSON. At startup the game scans `BepInEx/plugins` (including subfolders) for `*.gtimap.json` and registers every map it finds, then handles the rest at runtime: listing it in the lobby's Match Settings map picker, warning players who do not have it, loading the bundle on every machine, baking the NavMesh, turning your dummy markers into real cameras, vans and loot, and injecting all the heist managers.

| Field | Required | Purpose |
|---|---|---|
| `id` | yes | Unique, reverse-domain, and **never changes** between versions. Games match maps by this. |
| `name` | no | Shown in the lobby picker. Defaults to the id. |
| `version` | no | Defaults to `1.0.0`. Players on different versions count as missing the map. |
| `bundle` | yes | Bundle filename, relative to the manifest. Must stay inside the manifest's own folder. |

A map never blocks the lobby. Players without it can still join and gather. When the host selects your map, anyone missing it sees an on-screen "MISSING MAP" notice below the timer, and the host cannot start the round until everyone has installed it.

### Why maps do not use plugins

A BepInEx plugin is arbitrary code with full access to the machine it runs on. That is fine and necessary for gameplay mods, but a map does not need any of it, and if maps shipped as plugins too, players would have no way to tell the two apart. So they do not:

> A map is a bundle and a JSON file. If something calling itself a map ships a DLL, that DLL is doing something other than being a map.

**Maps carry no scripts.** When the game loads a custom map it strips every behaviour component from the scene, along with UnityEvent hooks and animation events, keeping only geometry, colliders, lights, audio, particles, renderers and the SDK's own marker components. This is enforced at runtime, so it holds regardless of what ends up in your bundle. The exporter warns you at export time if your scene contains anything that will be removed. Build gameplay out of the SDK's markers and NpcZones, and movement out of Animator or Animation.

None of this makes installing mods risk-free. A gameplay mod is still code you are choosing to run, and you should get mods from sources you trust. It just means installing a *map* is not that.

### Requirements for building maps

Maps are built in **Unity**, so you need the editor installed before you can open the Map SDK.

* **Download Unity (free Personal plan is fine):** https://unity.com/products/unity-personal
* **Required version: Unity `6000.3.14f1`.** The Map SDK and the game are built on this exact version. Install it through the Unity Hub (the download page above installs the Hub), and if the Hub only offers a newer release, pick `6000.3.14f1` from the [Unity download archive](https://unity.com/releases/editor/archive). Using a different version can cause the SDK project to upgrade itself or export bundles the game cannot load.

### Building a custom map (GTI_MapSDK)

Maps are built in the separate **GTI_MapSDK** Unity project, not the full game project. It runs the same Unity version (**6000.3.14f1**, see above) and is preconfigured so you can start immediately. It ships the dummy prefabs, the marker and zone scripts, and the exporter, plus an example scene at `Project/Scenes/demomap` that demonstrates dummy placement, NpcZones, and a layout you can copy. The SDK mirrors the game's folder layout, so `Project/Scenes/`, `Project/Scripts/` and the rest line up with the real project.

1. Open `GTI_MapSDK` in Unity `6000.3.14f1` and open `Project/Scenes/demomap` for reference, or start a new scene.
2. Build your level. Import your own assets (3D models, materials, textures) and lay it out.
3. Place the dummy prefabs where things should appear in-game. Each carries an `GTIMapMarker`:

   | Dummy prefab | Becomes in-game |
   |---|---|
   | `Dummy_PlayerSpawn` | Where players spawn (place at least one, ideally at least 12) |
   | `Dummy_Van_Standard` | Extraction van (place one or two) |
   | `Dummy_LootSpawn` | A random sellable loot item |
   | `Dummy_Camera` | A security camera, aimed along the object's forward arrow |
   | `Dummy_GarbageBin` | A small dumpster: hides one player at a time. A newcomer boots the current occupant out |
   | `Dummy_GarbageBin_Large` | A large dumpster: hides any number of players. Same marker as the small one with **Bin Type** set to Large, and the dummy changes shape if you flip it |
   | `Dummy_StoreAlarm` | A shop's anti-theft scanner gate. Put it in a shop doorway and walk through along Z. Carrying or throwing loot through the violet field rings the alarm and sends staff and security. It needs a **Store** NpcZone around it, and players can sneak up and disable it for a while. Note that its pivot is 1.78 m behind the two posts, so check the posts, not the origin, against the doorway |
   | `Dummy_CardboardBox` | A cardboard box players can pick up and throw. It smashes on a hard throw and pops out a random item or nothing. Pick one of the four real sizes with **Box Variant**, or leave it on Random. The box is laid flat on whatever is under the marker |
   | `Dummy_CardboardPallet` | A pallet of boxes. It is a two-player haul that smashes the same way |
| `Dummy_VendingMachine` | A vending machine players spend their money at: pockets stock and backpacks. The front, with the stock window, faces +Z. It is dropped onto the floor under the marker, and NPCs path around it |
| `Dummy_ShoppingCart` | One working shopping cart sitting there from the round start. The handle end is -Z, so the arrow points the way it rolls. Use this when you want carts in fixed spots |
| `Dummy_Trolley` | A warehouse trolley: slower than a cart, takes haul items, and its load can slide off the deck. Same orientation as the cart |
| `Dummy_ShoppingCartSpawner` | A cart corral. The pivot is at its closed back wall and the open mouth faces +Z. Each round the game rolls up to two real carts into its lanes, mostly broken ones, and no more than 4 working carts are handed out across the whole map. Use this for a rolled cart supply, or use the single cart and trolley markers for carts that are always there |
   | `Dummy_DetainedChair` | The chair an arrested player is sat in |
   | `Dummy_Computer` | The CCTV monitor desk |
   | `Dummy_FireAlarm` | A wall-mounted fire alarm pull switch |

   **Facing.** The game places the real object with exactly your dummy's rotation and never flips it, and each dummy is modelled with the real object's own orientation, so the dummy and the real thing always face the same way. The arrow in the Scene view points the way the object faces. For most things that is the blue (Z) axis, but a **fire alarm** and a **dumpster** were modelled the other way round, so their arrow points out of the wall along the negative Z axis: the alarm's handle and the dumpster's open front face the arrow, and the dumpster's lids hinge at the back. Put the arrow where you want people standing.

   Each dummy is drawn at the real object's size, with its pivot where the real one's pivot is, so what you see is what the game will put there (the van's amber slab is the outside haul zone, keep it clear). Only the dummy's position and rotation are used in-game, never its scale, so do not resize them. Vans, chairs and dumpsters are dropped onto the floor below the dummy, and players spawn on the floor too. Cameras, monitors and fire alarms are placed exactly where the dummy is, so put those on the wall or desk.

4. Add `NpcZone` components for the crowd. **Public** zones go in walkable and hallway areas, where customers and police spawn, and **Store** zones go over shops. No zones means no NPCs.
5. Optionally, add one `GTIMapConfig` to a root object to tune the loot budget.
6. Save the scene, then run **GTI > Export Current Map**. Fill in your map's **ID**, **display name** and **version**, which are remembered per scene so re-exporting is one click, then hit Export. It validates your markers, warns about any scripts the game will strip, excludes the default camera and light, and writes both files to `MapExports/`.

The bundle is named `<scene>` lower-cased plus `_map`, so a scene called `Demo` exports `demo_map`, and the manifest is that name plus `.gtimap.json`.

### Installing the map

Deployment is manual on purpose, so re-exporting a map is just dropping in the new files. Put both in the plugins folder together. A subfolder is fine and keeps things tidy:

```
BepInEx/plugins/
└── DemoMap/
    ├── demomap_map
    └── demomap_map.gtimap.json
```

The map then appears in the lobby's Match Settings map picker on every machine that has it.

To publish on Thunderstore, package that folder as normal. No DLL, and no dependency on BepInEx beyond the folder it lives in.

---

<details>
<summary><b>9. Troubleshooting</b></summary>

<br>

* The mod sdk is not compatible with the Grand Theft Idiots Demo
* Ensure mods match the game version.
* Check `BepInEx/LogOutput.log` for errors.
* Some mods require dependencies, which mod managers handle automatically.
* For maps, confirm the `bundle` value in the `.gtimap.json` exactly matches the bundle file sitting next to it. A name mismatch logs "bundle ... not found" and is the most common reason a map will not load. Copy both files together, since neither works alone.
* If a map loads but is missing things you placed, check `LogOutput.log` for `[GTI.Maps] Sanitizer: removed ...` lines. Custom maps may not carry script components, and the SDK exporter warns about this before you export.
* If the GTI_MapSDK project prompts you to upgrade or behaves oddly on open, check you are using Unity `6000.3.14f1` exactly (see "Requirements for building maps" in section 8).

</details>

---

<p align="center">
  <a href="https://store.steampowered.com/app/4919380/Grand_Theft_Idiots/"><b>Wishlist on Steam</b></a>
  &nbsp;&bull;&nbsp;
  <a href="https://discord.gg/azsScpGF5p"><b>Join the Discord</b></a>
</p>