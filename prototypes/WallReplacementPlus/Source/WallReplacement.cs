using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace WallReplacementPlus
{
    [DefOf]
    public static class WallPlusDefs
    {
        public static DesignationDef WallPlus_Replace;
        public static JobDef WallPlus_Deliver;
        public static JobDef WallPlus_Upgrade;

        static WallPlusDefs() => DefOfHelper.EnsureInitializedInCtor(typeof(WallPlusDefs));
    }

    public sealed class Designator_UpgradeWall : Designator
    {
        private ThingDef selectedMaterial;
        public override DrawStyleCategoryDef DrawStyleCategory => DrawStyleCategoryDefOf.Orders;

        public Designator_UpgradeWall()
        {
            defaultLabel = "WallPlus.Designator".Translate();
            defaultDesc = "WallPlus.DesignatorDesc".Translate();
            icon = ContentFinder<Texture2D>.Get("WallPlus/ChangeWallMaterial");
            useMouseIcon = true;
            soundSucceeded = SoundDefOf.Designate_PlaceBuilding;
        }

        public override void ProcessInput(Event ev)
        {
            if (!CheckCanInteract())
                return;

            var map = Map;
            var choices = new List<FloatMenuOption>();
            foreach (var material in GenStuff.AllowedStuffsFor(ThingDefOf.Wall)
                .OrderBy(material => material.LabelCap.ToString()))
            {
                var stacks = map.listerThings.ThingsOfDef(material);
                if (stacks.Count == 0)
                    continue;

                var cost = WallOrder.MaterialCost(material);
                if (!HasEnoughMaterial(map, stacks, cost))
                    continue;

                choices.Add(new FloatMenuOption(
                    "WallPlus.MaterialOption".Translate(material.LabelCap, cost),
                    () =>
                    {
                        selectedMaterial = material;
                        Find.DesignatorManager.Select(this);
                    },
                    shownItemForIcon: material));
            }

            if (choices.Count == 0)
            {
                Messages.Message("WallPlus.NoAvailableMaterial".Translate(), MessageTypeDefOf.RejectInput, false);
                return;
            }
            Find.WindowStack.Add(new FloatMenu(choices));
        }

        private static bool HasEnoughMaterial(Map map, List<Thing> stacks, int required)
        {
            foreach (var stack in stacks)
            {
                if (!stack.Spawned || stack.Position.Fogged(map) || stack.IsForbidden(Faction.OfPlayer)
                    || !map.reachability.CanReachColony(stack.Position))
                    continue;

                required -= stack.stackCount;
                if (required <= 0)
                    return true;
            }
            return false;
        }

        public override AcceptanceReport CanDesignateCell(IntVec3 cell)
        {
            if (!cell.InBounds(Map) || cell.Fogged(Map) || selectedMaterial == null)
                return false;

            var wall = cell.GetEdifice(Map);
            if (!WallOrder.CanTarget(wall, Map))
                return "WallPlus.NeedOwnedWall".Translate();
            if (wall.Stuff == selectedMaterial)
                return "WallPlus.AlreadyMaterial".Translate();
            if (Map.GetComponent<WallOrders>().HasOrder(wall))
                return "WallPlus.AlreadyOrdered".Translate();
            return true;
        }

        public override void DesignateSingleCell(IntVec3 cell)
        {
            if (CanDesignateCell(cell).Accepted)
                Map.GetComponent<WallOrders>().Add(cell.GetEdifice(Map), selectedMaterial);
        }
    }

    public sealed class WallOrder : IExposable
    {
        public Building Wall;
        public IntVec3 Cell;
        public ThingDef Material;
        public int Required;
        public int Delivered;
        public float WorkRequired;
        public float WorkDone;

        public int Needed => Math.Max(0, Required - Delivered);
        public float Progress => WorkRequired > 0f ? Mathf.Clamp01(WorkDone / WorkRequired) : 0f;

        public static int MaterialCost(ThingDef material)
        {
            return Math.Max(1, CostListCalculator.CostListAdjusted(ThingDefOf.Wall, material)
                .Where(entry => entry.thingDef == material).Sum(entry => entry.count));
        }

        internal static bool CanTarget(Building wall, Map map)
        {
            if (wall == null || !wall.Spawned || wall.Map != map
                || wall.def != ThingDefOf.Wall || wall.Faction != Faction.OfPlayer || wall.Stuff == null)
                return false;
            if (map.designationManager.DesignationOn(wall, DesignationDefOf.Deconstruct) != null)
                return false;

            // A tile can already have a blueprint or frame from another construction system.
            return !wall.Position.GetThingList(map).Any(thing => thing.def.IsBlueprint || thing.def.IsFrame);
        }

        public void ExposeData()
        {
            Scribe_References.Look(ref Wall, "wall");
            Scribe_Values.Look(ref Cell, "cell");
            Scribe_Defs.Look(ref Material, "material");
            Scribe_Values.Look(ref Required, "required");
            Scribe_Values.Look(ref Delivered, "delivered");
            Scribe_Values.Look(ref WorkRequired, "workRequired");
            Scribe_Values.Look(ref WorkDone, "workDone");
        }
    }

    public sealed class WallOrders : MapComponent
    {
        private readonly Dictionary<Building, WallOrder> byWall = new Dictionary<Building, WallOrder>();
        private List<WallOrder> orders = new List<WallOrder>();

        public WallOrders(Map map) : base(map) { }

        public bool HasOrder(Building wall) => byWall.ContainsKey(wall);

        public void Add(Building wall, ThingDef material)
        {
            if (!WallOrder.CanTarget(wall, map) || wall.Stuff == material || HasOrder(wall))
                return;

            var order = new WallOrder
            {
                Wall = wall,
                Cell = wall.Position,
                Material = material,
                Required = WallOrder.MaterialCost(material),
                WorkRequired = Math.Max(1f, wall.def.GetStatValueAbstract(StatDefOf.WorkToBuild, material))
            };
            map.designationManager.AddDesignation(new Designation(wall, WallPlusDefs.WallPlus_Replace));
            orders.Add(order);
            byWall.Add(wall, order);
        }

        public WallOrder ActiveOrder(Building wall)
        {
            if (wall == null || !byWall.TryGetValue(wall, out var order) || !IsActive(order))
                return null;
            return order;
        }

        private bool IsActive(WallOrder order)
        {
            return order.Material != null && WallOrder.CanTarget(order.Wall, map)
                && order.Wall.Stuff != order.Material
                && map.designationManager.DesignationOn(order.Wall, WallPlusDefs.WallPlus_Replace) != null;
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref orders, "wallReplacementOrders", LookMode.Deep);
            if (Scribe.mode != LoadSaveMode.PostLoadInit)
                return;

            orders ??= new List<WallOrder>();
            byWall.Clear();
            foreach (var order in orders)
            {
                if (order?.Wall != null)
                    byWall[order.Wall] = order;
            }
        }

        public override void MapComponentTick()
        {
            if (orders.Count == 0 || Find.TickManager.TicksGame % 60 != 0)
                return;

            for (var i = orders.Count - 1; i >= 0; i--)
            {
                var order = orders[i];
                if (order == null)
                {
                    orders.RemoveAt(i);
                    continue;
                }
                if (!IsActive(order) && TryRefund(order))
                    Remove(order);
            }
        }

        private bool TryRefund(WallOrder order)
        {
            if (order.Delivered <= 0 || order.Material == null)
                return true;

            // Keep any unplaced materials in the order for the next retry.
            while (order.Delivered > 0)
            {
                var stack = ThingMaker.MakeThing(order.Material);
                stack.stackCount = Math.Min(order.Delivered, order.Material.stackLimit);
                var count = stack.stackCount;
                var placed = 0;
                if (!GenPlace.TryPlaceThing(stack, order.Cell, map, ThingPlaceMode.Near,
                    placedAction: (_, amount) => placed += amount))
                {
                    order.Delivered -= Math.Min(placed, count);
                    if (!stack.Destroyed && !stack.Spawned)
                        stack.Destroy();
                    return false;
                }
                order.Delivered -= count;
            }
            return true;
        }

        private void Remove(WallOrder order)
        {
            if (order.Wall != null)
            {
                if (order.Wall.Map == map)
                    map.designationManager.TryRemoveDesignationOn(order.Wall, WallPlusDefs.WallPlus_Replace);
                byWall.Remove(order.Wall);
            }
            orders.Remove(order);
        }

        public bool Complete(WallOrder order)
        {
            if (!IsActive(order) || order.Needed > 0 || order.WorkDone < order.WorkRequired)
                return false;

            var wall = order.Wall;
            var oldHealth = (float)wall.HitPoints / Math.Max(1, wall.MaxHitPoints);
            var oldMaterials = new WallOrder
            {
                Cell = wall.Position,
                Material = wall.Stuff,
                Delivered = WallOrder.MaterialCost(wall.Stuff)
            };
            wall.SetStuffDirect(order.Material);
            order.Delivered = 0;
            // An order with no associated wall only holds materials to return.
            orders.Add(oldMaterials);
            Remove(order);
            if (TryRefund(oldMaterials))
                orders.Remove(oldMaterials);

            foreach (var stat in DefDatabase<StatDef>.AllDefsListForReading)
                stat.Worker.ClearCacheForThing(wall);
            wall.HitPoints = Mathf.Clamp(Mathf.RoundToInt(wall.MaxHitPoints * oldHealth), 1, wall.MaxHitPoints);
            wall.Notify_ColorChanged();
            wall.Position.GetRoom(map)?.Notify_ContainedThingSpawnedOrDespawned(wall);
            return true;
        }
    }

    public sealed class WorkGiver_UpgradeWall : WorkGiver_Scanner
    {
        public override PathEndMode PathEndMode => PathEndMode.Touch;

        public override bool ShouldSkip(Pawn pawn, bool forced = false)
        {
            return !pawn.Map.designationManager.AnySpawnedDesignationOfDef(WallPlusDefs.WallPlus_Replace);
        }

        public override IEnumerable<Thing> PotentialWorkThingsGlobal(Pawn pawn)
        {
            foreach (var designation in pawn.Map.designationManager.SpawnedDesignationsOfDef(WallPlusDefs.WallPlus_Replace))
                yield return designation.target.Thing;
        }

        public override Job JobOnThing(Pawn pawn, Thing target, bool forced = false)
        {
            if (target is not Building wall || wall.IsForbidden(pawn) || !pawn.CanReserve(wall, ignoreOtherReservations: forced))
                return null;

            var order = pawn.Map.GetComponent<WallOrders>().ActiveOrder(wall);
            if (order == null)
                return null;
            if (order.Needed == 0)
                return JobMaker.MakeJob(WallPlusDefs.WallPlus_Upgrade, wall);
            if (pawn.carryTracker == null || !pawn.health.capacities.CapableOf(PawnCapacityDefOf.Moving))
                return null;

            var supply = GenClosest.ClosestThingReachable(pawn.Position, pawn.Map,
                ThingRequest.ForDef(order.Material), PathEndMode.ClosestTouch,
                TraverseParms.For(pawn, MaxPathDanger(pawn)),
                validator: item => !item.IsForbidden(pawn)
                    && pawn.CanReserve(item, stackCount: 1, ignoreOtherReservations: forced));
            if (supply == null)
                return null;

            var job = JobMaker.MakeJob(WallPlusDefs.WallPlus_Deliver, wall, supply);
            job.count = Math.Min(order.Needed, supply.stackCount);
            return job;
        }
    }

    public sealed class JobDriver_UpgradeWall : JobDriver
    {
        private Building Wall => job.GetTarget(TargetIndex.A).Thing as Building;
        private WallOrders Orders => pawn.Map?.GetComponent<WallOrders>();
        private WallOrder Order => Orders?.ActiveOrder(Wall);
        private bool IsDelivery => job.def == WallPlusDefs.WallPlus_Deliver;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            if (!pawn.Reserve(Wall, job, errorOnFailed: errorOnFailed))
                return false;
            return !IsDelivery || pawn.Reserve(job.GetTarget(TargetIndex.B), job,
                stackCount: job.count, errorOnFailed: errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDestroyedNullOrForbidden(TargetIndex.A);
            this.FailOn(() => Order == null);

            if (IsDelivery)
            {
                yield return Toils_Goto.GotoThing(TargetIndex.B, PathEndMode.ClosestTouch)
                    .FailOnDespawnedNullOrForbidden(TargetIndex.B);
                yield return Toils_Haul.StartCarryThing(TargetIndex.B, reserve: false)
                    .FailOnDespawnedNullOrForbidden(TargetIndex.B);
            }

            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);
            if (IsDelivery)
            {
                yield return Toils_General.Do(Deliver);
                yield break;
            }

            var work = ToilMaker.MakeToil("WallPlus.UpgradeWall");
            work.defaultCompleteMode = ToilCompleteMode.Never;
            work.activeSkill = () => SkillDefOf.Construction;
            work.tickIntervalAction = interval =>
            {
                var order = Order;
                if (order == null || order.Needed > 0)
                {
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }

                pawn.rotationTracker.FaceTarget(Wall);
                pawn.skills?.Learn(SkillDefOf.Construction, 0.08f * interval);
                order.WorkDone += pawn.GetStatValue(StatDefOf.ConstructionSpeed) * interval;
                if (order.WorkDone >= order.WorkRequired)
                    EndJobWith(Orders.Complete(order) ? JobCondition.Succeeded : JobCondition.Incompletable);
            };
            yield return work.WithProgressBar(TargetIndex.A, () => Order?.Progress ?? 0f);
        }

        private void Deliver()
        {
            var order = Order;
            var carried = pawn.carryTracker.CarriedThing;
            if (order == null || carried == null || carried.def != order.Material || order.Needed == 0)
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }

            var count = Math.Min(carried.stackCount, order.Needed);
            var deposited = pawn.carryTracker.innerContainer.Take(carried, count);
            if (deposited == null)
            {
                EndJobWith(JobCondition.Incompletable);
                return;
            }
            deposited.Destroy();
            order.Delivered += count;
        }
    }
}
