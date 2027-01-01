using System.Collections;
using System.Linq;
using DevTools.Testing;
using DevTools.Testing.Utils;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace Replace_Stuff.Tests;

/// <summary>
/// ReserveSharing redirects reservations of a ReplaceFrame to the building it replaces, so a frame that lost its
/// building can't be reserved by anyone. Those frames should be cancelled and give their materials back.
/// </summary>
[TestFixture(TestType.Playing)]
public class CancelOrphanedFramesTest
{
	private const int StuffInFrame = 3;
	// The check runs every 250 ticks
	private const int WaitForCheck = 260;

	private Map map = null!;
	private IntVec3 cell;
	private ThingDef frameStuff = null!;
	private Building wall = null!;
	private Frame frame = null!;
	private Pawn? builder;

	[SetUp]
	public void Setup()
	{
		map = Find.CurrentMap;
		cell = TestCells.FreeRect(map, new IntVec2(3, 3)) + new IntVec3(1, 0, 1);
		frameStuff = DefDatabase<ThingDef>.GetNamed("BlocksMarble");

		wall = (Building)ThingMaker.MakeThing(ThingDefOf.Wall, ThingDefOf.BlocksGranite);
		wall.SetFactionDirect(Faction.OfPlayer);
		GenSpawn.Spawn(wall, cell, map);

		frame = (Frame)ThingMaker.MakeThing(ThingDefGenerator_ReplaceFrame.ReplaceFrameDefFor(ThingDefOf.Wall), frameStuff);
		frame.SetFactionDirect(Faction.OfPlayer);
		SetOldThing(wall);
		GenSpawn.Spawn(frame, cell, map);

		var stuff = ThingMaker.MakeThing(frameStuff);
		stuff.stackCount = StuffInFrame;
		frame.resourceContainer.TryAdd(stuff);

		Expect.IsTrue(wall.Spawned && frame.Spawned, "The wall and its replacement frame should share the cell");
	}

	[Test]
	public void FrameOfDestroyedBuildingCantBeReserved()
	{
		builder = TestPawns.Worker.WithName("Builder").WithLocation(cell + IntVec3.West).WithMap(map).Spawn();
		Expect.IsTrue(builder.CanReserve(frame), "The frame should be reservable while the wall is there");

		wall.Destroy(DestroyMode.Vanish);

		Expect.IsFalse(builder.CanReserve(frame), "The frame should not be reservable once the wall is gone");
	}

	[Test]
	public IEnumerator FrameOfDestroyedBuildingIsCancelled()
	{
		wall.Destroy(DestroyMode.Vanish);
		yield return new WaitTicks(WaitForCheck);
		ExpectCancelled();
	}

	[Test]
	public IEnumerator FrameWithoutOldThingIsCancelled()
	{
		// What a save looks like after the wall was lost: the reference loads as null
		SetOldThing(null);
		wall.Destroy(DestroyMode.Vanish);
		yield return new WaitTicks(WaitForCheck);
		ExpectCancelled();
	}

	[Test]
	public IEnumerator FrameOfMovedBuildingIsCancelled()
	{
		wall.DeSpawn();
		GenSpawn.Spawn(wall, cell + IntVec3.East, map);
		yield return new WaitTicks(WaitForCheck);
		ExpectCancelled();
		Expect.IsTrue(wall.Spawned, "The moved wall should be left alone");
	}

	[Test]
	public IEnumerator FrameWithItsBuildingStays()
	{
		yield return new WaitTicks(WaitForCheck);
		Expect.IsTrue(frame.Spawned, "A frame whose building is still there should stay");
		Expect.AreEqual(StuffInFrame, frame.resourceContainer.TotalStackCountOfDef(frameStuff), "The frame should keep its materials");
	}

	private void ExpectCancelled()
	{
		Expect.IsTrue(frame.Destroyed, "The frame should be cancelled once its building is gone");
		Expect.AreEqual(StuffInFrame, StuffOnGround().Sum(thing => thing.stackCount), "The frame should drop all its materials");
	}

	private Thing[] StuffOnGround() =>
		map.listerThings.ThingsOfDef(frameStuff).Where(thing => thing.Position.InHorDistOf(cell, 5f)).ToArray();

	// ReplaceFrame is internal
	private void SetOldThing(Thing? thing) => AccessTools.Field(frame.GetType(), "oldThing").SetValue(frame, thing);

	[TearDown]
	public void TearDown()
	{
		if (!frame.Destroyed)
			frame.Destroy(DestroyMode.Vanish);
		if (!wall.Destroyed)
			wall.Destroy(DestroyMode.Vanish);
		if (builder is { Destroyed: false })
			builder.Destroy();
		builder = null;
		foreach (var thing in StuffOnGround())
			thing.Destroy(DestroyMode.Vanish);
	}
}
