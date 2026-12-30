# Outpost

![The Outpost tab on the map](docs/outpost-tab.jpg)

A second shelter that you don't live in, for *Into the Dead: Our Darkest Days*. One survivor works in its garden, water collector or distillery from your map table, the places around it come into reach, and your shelter has room for more survivors.
Works alone in single player, and with two players together with [Dead Together](https://github.com/Alyciazsa/ITD-Dead-Together).

| | |
|---|---|
| Version | 1.0.3 ([changelog](CHANGELOG.md)) |
| Game version | 0.20.1 |
| Download | [ITDOutpost.dll](https://github.com/Alyciazsa/ITD-Outpost/releases/latest) under Releases, or [Nexus Mods](https://www.nexusmods.com/intothedeadourdarkestdays/mods/76) |
| Mod loader | MelonLoader 0.7.5 with the .NET 6 Desktop Runtime x64 |

## How it works

1. **Clear a shelter** the way you do before moving there.
2. **Open the map**, choose that shelter and open the new tab **Outpost**, next to Scavenge and Shelter. Press **Set as outpost**.
   You can have 1 outpost, and 2 when the Map Station is upgraded.
3. **Choose the survivor you want to send**, open the map, and press **Garden**, **Water Collector** or **Distillery** in the tab. The same window opens as at home, with what this survivor can make: a survivor with Green Thumb gets the better plants.
4. They work there for one phase and stand at the map table meanwhile. They don't take a scavenger place. After that they are free, and the work goes on by itself.
5. When it is ready, everything is in your store **at the start of the next phase**, Day or Night. The Day Log shows it.

**Two circles on the map:** you can go scavenging in every place around the outpost, as if you lived there. A shelter without a garden can be an outpost too, for its circle.

**Your outposts:** a card at the top left of the map lists them and shows what happens there. Click on one, and the map shows that shelter with its Outpost tab open. With a gamepad, go to the shelter on the map: the tab of an outpost opens by itself.

**Room for more survivors:** every shelter fits a number of survivors, and more than that brings trouble. Each outpost adds its own number to the shelter you live in. Example: Galaxy Zone Arcade fits 9, with Stanton & Sons Meats as an outpost it fits 17. If you remove the outpost, the room is gone again.

**No zombies:** new zombies don't get into an outpost, however many days pass. Every other shelter gets zombies again with time, as in the plain game, and so does your outpost after you remove it. Only a story mission can still bring its own people there.

**Moving in:** an outpost is empty, so you can move there any time. What grows in its garden goes on growing. It is your home then, and no outpost any more. The home you left gets zombies at once, as in the plain game.

## Keys

The tab uses `R`, `F`, `X` and `C`, or the gamepad buttons that are shown on it.

## Two players, with Dead Together

- Both PCs need the same version of Outpost.
- Only the host sets up and removes outposts.
- Player 2 sees them and can send the survivor they play to work there. After that they watch, or go on with another survivor.

## Install

1. Install the [.NET 6 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/6.0) and [MelonLoader 0.7.5](https://github.com/LavaGang/MelonLoader/releases/tag/v0.7.5). Start the game once and close it.
2. Download `ITDOutpost.dll` from [Releases](https://github.com/Alyciazsa/ITD-Outpost/releases/latest) and put it into the `Mods` folder of the game.
3. For another language than English and Thai, make the folder `Mods\Outpost` and copy [Translation.txt](src/data/Translation.txt) into it, for example as `Translation French.txt`. Change the part after the ` : ` in each line. The file is read again when you open the map.

## Build it yourself

You need:
- the .NET SDK (any version that can build `net6.0`) and the [.NET 6 runtime](https://dotnet.microsoft.com/download/dotnet/6.0) 6.0.36
- the game with [MelonLoader 0.7.5](https://github.com/LavaGang/MelonLoader/releases/tag/v0.7.5), started once. The first start creates `MelonLoader\Il2CppAssemblies`, which the project needs

If your game is not in Steam's standard folder, make a file `Local.props` next to `Directory.Build.props`:

```xml
<Project>
  <PropertyGroup>
    <GameDir>D:\SteamLibrary\steamapps\common\Into the Dead Our Darkest Days</GameDir>
  </PropertyGroup>
</Project>
```

Then:

```
dotnet build src/ITDOutpost.csproj -c Release -o build
```

Close the game and copy `build\ITDOutpost.dll` into its `Mods` folder.

This repository has no files of the game. The test tools are not part of it.

## Folders

| Folder | What |
|---|---|
| `src` | the mod |
| `shared` | parts that [Dead Together](https://github.com/Alyciazsa/ITD-Dead-Together) and [AI Friend](https://github.com/Alyciazsa/ITD-AI-Friend) use too |
| `docs` | the picture above |

## Good to know

- Make a backup of your save before you try the mod. Saves are in Steam's folder: `userdata\<your number>\2239710\remote`
- One survivor fills one slot in a phase, the same as in the garden at home.
- **Call back:** as long as the phase has not begun you get everything back. What is already growing is lost when you cancel it or remove the outpost, as in the game itself.
- If the survivor gets another job, goes scavenging or goes to the other outpost, they leave the first one and the materials come back.
- Before you take the mod out, finish the phase, so that nobody is on the way to an outpost.
- A bug? Copy `MelonLoader\Latest.log` before you start the game again, and write which map it was and what you did

A fan-made mod, not made or supported by PikPok.

## License

[MIT](LICENSE) for the code of this mod. The game, its name and the picture of it belong to its makers.
