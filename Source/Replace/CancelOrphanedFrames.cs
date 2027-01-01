using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Replace_Stuff.Replace
{
	// Reserving a ReplaceFrame reserves its oldThing instead (see ReserveSharing).
	// Once oldThing is gone, nobody can reserve the frame, so it can't be filled or finished and stays on the map.
	// Cancel those frames, which drops the materials they hold.
	[HarmonyPatch(typeof(Map), nameof(Map.MapPostTick))]
	public static class CancelOrphanedFrames
	{
		private const int CheckInterval = 250;

		//public void MapPostTick()
		public static void Postfix(Map __instance)
		{
			if ((Find.TickManager.TicksGame + __instance.uniqueID) % CheckInterval == 0)
				CancelAll(__instance);
		}

		private static bool IsOrphaned(ReplaceFrame frame)
		{
			Thing oldThing = frame.oldThing;
			// An uninstalled or moved building still exists, but not under this frame
			return oldThing == null || !oldThing.Spawned || oldThing.Map != frame.Map || oldThing.Position != frame.Position;
		}

		private static void CancelAll(Map map)
		{
			List<Thing> orphans = null;
			foreach (Thing thing in map.listerThings.ThingsInGroup(ThingRequestGroup.BuildingFrame))
			{
				if (thing is ReplaceFrame frame && IsOrphaned(frame))
					(orphans ??= new List<Thing>()).Add(frame);
			}
			if (orphans == null) return;

			var cells = new List<TargetInfo>();
			foreach (Thing frame in orphans)
			{
				cells.Add(new TargetInfo(frame.Position, map));
				frame.Destroy(DestroyMode.Cancel);
			}
			Messages.Message("TD.OrphanedFramesCancelled".Translate(cells.Count), new LookTargets(cells), MessageTypeDefOf.CautionInput);
		}
	}
}
