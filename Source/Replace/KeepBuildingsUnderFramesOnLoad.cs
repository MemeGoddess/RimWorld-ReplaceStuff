using System;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Replace_Stuff
{
	// Frames can share a cell with the building they replace (see NoWipeFrame), but on load
	// Map.FinalizeLoading respawns buildings in saved list order via GenSpawn.SpawnBuildingAsPossible.
	// When a frame comes first, SpawningWipes(wall, frame) is true (the frame builds an edifice),
	// so the old building is refunded instead of spawned and vanishes from the map.
	// While a building is respawned after load, frames in its cells don't count as wiped.
	[HarmonyPatch(typeof(GenSpawn), nameof(GenSpawn.SpawnBuildingAsPossible))]
	public static class KeepBuildingsUnderFramesOnLoad
	{
		[ThreadStatic]
		public static bool respawningBuilding;

		//public static void SpawnBuildingAsPossible(Building building, Map map, bool respawningAfterLoad = false)
		public static void Prefix(bool respawningAfterLoad, out bool __state)
		{
			__state = respawningBuilding;
			if (respawningAfterLoad)
				respawningBuilding = true;
		}

		public static void Postfix(bool __state)
		{
			respawningBuilding = __state;
		}
	}

	[HarmonyPatch(typeof(GenSpawn), nameof(GenSpawn.SpawningWipes))]
	public static class LoadedBuildingsDontWipeFrames
	{
		//public static bool SpawningWipes(BuildableDef newEntDef, BuildableDef oldEntDef, bool ignoreDestroyable = false)
		public static void Postfix(BuildableDef oldEntDef, ref bool __result)
		{
			if (__result && KeepBuildingsUnderFramesOnLoad.respawningBuilding && oldEntDef is ThingDef oldDef && oldDef.IsFrame)
				__result = false;
		}
	}
}