using HarmonyLib;
using RimWorld;
using Verse;

namespace Replace_Stuff.NewThing
{
	[HarmonyPatch(typeof(RestUtility), nameof(RestUtility.KickOutOfBed))]
	static class KickOutOfReplacedBed
	{
		//public static void KickOutOfBed(Pawn pawn, Building_Bed bed)
		public static void Prefix(Pawn pawn, ref Building_Bed bed)
		{
			if (bed is { Spawned: false } && pawn?.CurrentBed() is { } currentBed)
				bed = currentBed;
		}
	}
}
