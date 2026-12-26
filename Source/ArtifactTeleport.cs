using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;

namespace OmnipotentArtifact;

public sealed class TeleportTargetEffect : CompAbilityEffect
{
    public override bool Valid(GlobalTargetInfo target, bool throwMessages = false) =>
        WorldTeleportAbility.IsDestination(target);
}

public sealed class WorldTeleportAbility : SovereignAbility
{
    public WorldTeleportAbility(Pawn pawn) : base(pawn) { }

    public WorldTeleportAbility(Pawn pawn, AbilityDef def) : base(pawn, def) { }

    public override bool CanApplyOn(GlobalTargetInfo target) => IsDestination(target);

    public override bool Activate(GlobalTargetInfo target) => TryTeleport(pawn, target);

    public override void QueueCastingJob(GlobalTargetInfo target)
    {
        if (!CanUse(pawn))
            return;
        LongEventHandler.QueueLongEvent(() => Activate(target), "GeneratingMap", doAsynchronously: false, null);
    }

    internal static bool IsDestination(GlobalTargetInfo target)
    {
        if (!target.Tile.Valid)
            return false;
        if (target.WorldObject is MapParent || Find.WorldObjects.MapParentAt(target.Tile) != null)
            return true;
        return target.Tile.Layer.IsRootSurface && !Find.World.Impassable(target.Tile);
    }

    internal static bool TryTeleport(Pawn caster, GlobalTargetInfo target)
    {
        Caravan caravan = caster.GetCaravan();
        if (!CanUse(caster) || !IsDestination(target)
            || (!caster.Spawned && caravan == null))
            return Reject("OA_InvalidDestination");

        MapParent parent = target.WorldObject as MapParent ?? Find.WorldObjects.MapParentAt(target.Tile);
        if (parent == null)
        {
            parent = (MapParent)WorldObjectMaker.MakeWorldObject(WorldObjectDefOf.Camp);
            parent.Tile = target.Tile;
            parent.SetFaction(Faction.OfPlayer);
            Find.WorldObjects.Add(parent);
        }

        Map destination = parent.HasMap ? parent.Map : GetOrGenerateMapUtility.GetOrGenerateMap(parent.Tile,
            parent.def.overrideMapSize ?? Find.World.info.initialMapSize, parent.def);
        if (destination == null)
            return Reject("OA_InvalidDestination");
        if (!CellFinder.TryFindRandomSpawnCellForPawnNear(destination.Center, destination, out IntVec3 cell)
            && !CellFinder.TryFindRandomCell(destination, candidate => candidate.Standable(destination)
                && candidate.GetFirstPawn(destination) == null, out cell))
            return Reject("OA_InvalidDestination");

        caster.jobs?.EndCurrentJob(JobCondition.InterruptForced, startNewJob: false);
        caster.jobs?.ClearQueuedJobs();
        if (caster.Spawned)
            caster.DeSpawn();
        else
            caravan.RemovePawn(caster);

        if (caster.IsWorldPawn())
            Find.WorldPawns.RemovePawn(caster);
        GenSpawn.Spawn(caster, cell, destination);
        CameraJumper.TryJumpAndSelect(caster);
        return true;
    }

    private static bool Reject(string key)
    {
        Messages.Message(key.Translate(), MessageTypeDefOf.RejectInput, historical: false);
        return false;
    }
}
