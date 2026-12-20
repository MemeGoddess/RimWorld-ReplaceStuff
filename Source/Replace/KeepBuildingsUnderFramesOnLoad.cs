using HarmonyLib;
using System;
using Verse;

namespace Replace_Stuff.Replace
{
	
	[HarmonyPatch(typeof(GenSpawn), nameof(GenSpawn.SpawnBuildingAsPossible))]
	public static class KeepBuildingsUnderFramesOnLoad
	{
		[ThreadStatic] 
		public static bool respawningBuilding;

		public static void Prefix(bool respawningAfterLoad) => 
			respawningBuilding = respawningAfterLoad;
		
		public static void Postfix() =>
			respawningBuilding = false;
	}

	[HarmonyPatch(typeof(GenSpawn), nameof(GenSpawn.SpawningWipes))]
	public static class LoadedBuildingsDontWipeFrames
	{
		public static void Postfix(BuildableDef oldEntDef, ref bool __result)
		{
			if (__result && KeepBuildingsUnderFramesOnLoad.respawningBuilding && oldEntDef is ThingDef { IsFrame: true })
				__result = false;
		}
	}
}