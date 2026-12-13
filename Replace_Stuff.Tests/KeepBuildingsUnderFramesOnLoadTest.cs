using System.Linq;
using DevTools.Testing;
using HarmonyLib;
using RimWorld;
using Verse;

namespace Replace_Stuff.Tests;

// On load, Map.FinalizeLoading respawns buildings via GenSpawn.SpawnBuildingAsPossible in saved list order.
// A building that loads after the frame replacing it must stay, not be refunded.
[TestFixture(TestType.Playing)]
public class KeepBuildingsUnderFramesOnLoadTest
{
	private Map map = null!;
	private IntVec3 cell;
	private Thing? wall;
	private Thing? frame;

	[SetUp]
	public void Setup()
	{
		map = Find.CurrentMap;
		cell = map.AllCells.First(c =>
			!c.OnEdge(map) &&
			c.Standable(map) &&
			!c.Fogged(map) &&
			c.GetThingList(map).Count == 0 &&
			c.GetTerrain(map).affordances.Contains(TerrainAffordanceDefOf.Heavy));
	}

	[Test]
	public void WallLoadedAfterNewThingFrameStays()
	{
		// A door frame over a wall: Replace Stuff's new-thing replacement (same path as NANAME walls over walls)
		CheckWallSurvivesLoad(ThingMaker.MakeThing(ThingDefOf.Door.frameDef, ThingDefOf.WoodLog));
	}

	[Test]
	public void WallLoadedAfterReplaceFrameStays()
	{
		// A stuff replacement frame over a wall
		var replaceFrameDef = ThingDefGenerator_ReplaceFrame.ReplaceFrameDefFor(ThingDefOf.Wall);
		Expect.IsNotNull(replaceFrameDef, "Walls should have a replace frame def");
		var replaceFrame = ThingMaker.MakeThing(replaceFrameDef, DefDatabase<ThingDef>.GetNamed("BlocksMarble"));
		CheckWallSurvivesLoad(replaceFrame);
	}

	[Test]
	public void FramesStillWipeOutsideOfLoading()
	{
		// The fix only applies while loading: vanilla wiping stays as it was during play
		Expect.IsTrue(GenSpawn.SpawningWipes(ThingDefOf.Wall, ThingDefOf.Door.frameDef),
			"Outside of loading, a wall spawned onto a door frame should still wipe it");
	}

	private void CheckWallSurvivesLoad(Thing replacementFrame)
	{
		wall = ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.BlocksGranite);
		wall.SetFactionDirect(Faction.OfPlayer);
		GenSpawn.Spawn(wall, cell, map);

		frame = replacementFrame;
		frame.SetFactionDirect(Faction.OfPlayer);
		if (frame.GetType().Name == "ReplaceFrame")
			Traverse.Create(frame).Field("oldThing").SetValue(wall);
		GenSpawn.Spawn(frame, cell, map);
		Expect.IsTrue(wall.Spawned && frame.Spawned, "The wall and its replacement frame should share the cell before the reload");

		// Simulate the load order that destroyed the walls: frame first, then the wall
		frame.DeSpawn();
		wall.DeSpawn();
		GenSpawn.SpawnBuildingAsPossible((Building)frame, map, respawningAfterLoad: true);
		GenSpawn.SpawnBuildingAsPossible((Building)wall, map, respawningAfterLoad: true);

		Expect.IsTrue(wall.Spawned, "The wall should still be on the map after loading after its replacement frame");
		Expect.IsFalse(wall.Destroyed, "The wall should not be refunded when it loads after its replacement frame");
		Expect.IsTrue(frame.Spawned, "The replacement frame should still be on the map after the wall loads");
		Expect.AreEqual(cell, wall.Position, "The wall should keep its cell");
	}

	[TearDown]
	public void TearDown()
	{
		if (frame is { Destroyed: false })
			frame.Destroy(DestroyMode.Vanish);
		if (wall is { Destroyed: false })
			wall.Destroy(DestroyMode.Vanish);
		frame = null;
		wall = null;
		foreach (var thing in cell.GetThingList(map).ToList())
			thing.Destroy(DestroyMode.Vanish);
	}
}
