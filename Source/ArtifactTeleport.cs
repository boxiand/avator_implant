using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;

namespace OmnipotentArtifact;

public sealed class WorldTeleportAbility : ArtifactMapAbility
{
    public WorldTeleportAbility(Pawn pawn) : base(pawn) { }

    public WorldTeleportAbility(Pawn pawn, AbilityDef def) : base(pawn, def) { }

    protected override bool CanCreateCamp => true;
    protected override string CellPromptKey => "OA_PickTeleportCell";
    protected override string InvalidCellKey => "OA_InvalidDestination";

    protected override bool IsValidCell(Map map, IntVec3 cell) => cell.InBounds(map) && cell.Standable(map)
        && (cell.GetFirstPawn(map) is not Pawn occupant || occupant == pawn);

    protected override void ApplyToCell(Map map, IntVec3 cell)
    {
        pawn.jobs?.EndCurrentJob(JobCondition.InterruptForced, startNewJob: false);
        pawn.jobs?.ClearQueuedJobs();
        if (pawn.Map == map)
        {
            pawn.Position = cell;
            pawn.Notify_Teleported(endCurrentJob: false);
        }
        else
        {
            if (pawn.Spawned)
                pawn.DeSpawn();
            else
                pawn.GetCaravan().RemovePawn(pawn);

            if (pawn.IsWorldPawn())
                Find.WorldPawns.RemovePawn(pawn);
            GenSpawn.Spawn(pawn, cell, map);
        }
        CameraJumper.TryJumpAndSelect(pawn);
    }
}
