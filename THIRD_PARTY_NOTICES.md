# Third-party notices

The release embeds the following open-source components. License text is retained under `licenses/`.

| Component | Version / source | Purpose |
| --- | --- | --- |
| Json.NET | [13.0.3, official NuGet](https://www.nuget.org/packages/Newtonsoft.Json/13.0.3) | Local JSON and ES3 property parsing |
| AssetsTools.NET | [3.0.5, official NuGet](https://www.nuget.org/packages/AssetsTools.NET/3.0.5) | Read the user's local Unity bundles |
| BepInEx | [5.4.23.6, official release](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.6) | Optional local runtime synchronization |
| Harmony / HarmonyX | [Harmony](https://github.com/pardeike/Harmony), [HarmonyX](https://github.com/BepInEx/HarmonyX) | Dependency bundled by the BepInEx release |
| MonoMod | [upstream](https://github.com/MonoMod/MonoMod) | Dependency bundled by the BepInEx release |
| Mono.Cecil | [upstream](https://github.com/jbevain/cecil) | Dependency bundled by the BepInEx release |
| UnityDoorstop | [4.6.0 upstream](https://github.com/NeighTools/UnityDoorstop/tree/v4.6.0), LGPL-2.1 | Native loader bundled by the BepInEx release |

UnityDoorstop is distributed unmodified. Its corresponding upstream source archive is included at `third-party-source/UnityDoorstop-4.6.0-source.zip`, alongside the LGPL-2.1 license. The loader is installed as a separate, replaceable native DLL. This application imposes no additional restriction on replacing or modifying that loader.

The game and its assets are not distributed. The application reads required tables from each user's installed game at runtime. Do not commit locally generated caches, game assemblies, saves, or research/decompilation output.
