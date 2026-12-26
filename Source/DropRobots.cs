using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace OmnipotentArtifact;

public sealed class DeployDropRobotEffect : CompAbilityEffect
{
    public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
    {
        Map map = parent.pawn.Map;
        if (map != null && target.Cell.InBounds(map) && target.Cell.Standable(map)
            && target.Cell.GetRoof(map)?.isThickRoof != true)
            return true;
        if (throwMessages)
            Messages.Message("OA_NoDropSpace".Translate(), MessageTypeDefOf.RejectInput, historical: false);
        return false;
    }

    public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
    {
        if (Valid(target, true))
            Verse.Current.Game.GetComponent<DropRobotService>().Deploy(parent.pawn.Map, target.Cell);
    }
}

public sealed class DropRobotService : GameComponent
{
    private const int Lifetime = 7 * GenDate.TicksPerDay;
    private List<DropRobotDeployment> deployments = new();

    public DropRobotService(Game game) { }

    internal static bool IsRobot(Pawn pawn) => pawn != null && pawn.kindDef == ArtifactDefOf.OA_AuxiliaryRobot;

    internal int? GetRemainingTicks(Pawn robot)
    {
        foreach (DropRobotDeployment deployment in deployments)
        {
            if (deployment.Pawn == robot)
                return deployment.RetireAt < 0 ? Lifetime : Math.Max(0, deployment.RetireAt - Find.TickManager.TicksGame);
        }
        return null;
    }

    internal static string GetCountdown(Pawn pawn) =>
        IsRobot(pawn) && Verse.Current.Game?.GetComponent<DropRobotService>().GetRemainingTicks(pawn) is int ticks
            ? "OA_RobotServiceRemaining".Translate(ticks.ToStringTicksToPeriod(allowSeconds: true, allowYears: false)).ToString()
            : null;

    public override void ExposeData()
    {
        Scribe_Collections.Look(ref deployments, "deployments", LookMode.Deep);
        deployments ??= new List<DropRobotDeployment>();
    }

    internal Pawn Deploy(Map map, IntVec3 cell)
    {
        var request = new PawnGenerationRequest(ArtifactDefOf.OA_AuxiliaryRobot, Faction.OfPlayer,
            tile: map.Tile, forceGenerateNewPawn: true, allowAddictions: false, allowPregnant: false,
            mustBeCapableOfViolence: true, forcedXenotype: ArtifactDefOf.OA_AuxiliaryXenoform,
            developmentalStages: DevelopmentalStage.Adult);
        Pawn robot = PawnGenerator.GeneratePawn(request);
        robot.Name = new NameSingle("OA_AuxiliaryName".Translate(robot.thingIDNumber));
        robot.story.hairDef = HairDefOf.Bald;
        if (robot.style != null)
            robot.style.beardDef = BeardDefOf.NoBeard;
        DropRobotLoadout.Generate(robot);
        foreach (Need need in robot.needs.AllNeeds)
        {
            if (ArtifactRestoration.IsProtectedNeed(need) || need is Need_Rest)
                need.CurLevel = need.MaxLevel;
        }

        var pod = new ActiveTransporterInfo { openDelay = 30 };
        pod.innerContainer.TryAddOrTransfer(robot);
        DropPodUtility.MakeDropPodAt(cell, map, pod, Faction.OfPlayer);
        deployments.Add(new DropRobotDeployment { Pawn = robot, RetireAt = -1 });
        return robot;
    }

    public override void GameComponentTick()
    {
        for (int index = deployments.Count - 1; index >= 0; index--)
        {
            DropRobotDeployment deployment = deployments[index];
            Pawn robot = deployment.Pawn;
            if (robot == null || robot.Dead || robot.Destroyed)
            {
                deployments.RemoveAt(index);
                continue;
            }

            if (deployment.RetireAt < 0 && robot.Spawned)
                deployment.RetireAt = Find.TickManager.TicksGame + Lifetime;
            if (deployment.RetireAt < 0 || Find.TickManager.TicksGame < deployment.RetireAt)
                continue;

            Retire(robot);
            deployments.RemoveAt(index);
        }
    }

    internal static void Retire(Pawn robot)
    {
        Map map = robot.MapHeld;
        IntVec3 cell = robot.PositionHeld;
        Caravan caravan = robot.GetCaravan();
        Thing slag = ThingMaker.MakeThing(ThingDefOf.ChunkSlagSteel);
        if (map != null && cell.IsValid && GenPlace.TryPlaceThing(slag, cell, map, ThingPlaceMode.Near))
        {
            Messages.Message("OA_RobotShutdown".Translate(robot.LabelShortCap), new TargetInfo(cell, map),
                MessageTypeDefOf.NeutralEvent, historical: false);
        }
        else if (caravan != null && caravan.PawnsListForReading.Exists(pawn => pawn != robot))
        {
            caravan.RemovePawn(robot);
            caravan.AddPawnOrItem(slag, addCarriedPawnToWorldPawnsIfAny: false);
        }
        else
        {
            slag.Destroy();
            Log.Warning("[Omnipotent Artifact] An auxiliary robot shut down without a map or caravan inventory for its salvage.");
        }
        if (robot.IsWorldPawn())
            Find.WorldPawns.RemovePawn(robot);
        robot.Destroy();
    }
}

[HarmonyPatch(typeof(Pawn), nameof(Pawn.GetInspectString))]
internal static class RobotServiceInspect
{
    private static void Postfix(Pawn __instance, ref string __result)
    {
        if (DropRobotService.GetCountdown(__instance) is string line)
            __result = string.IsNullOrEmpty(__result) ? line : __result.TrimEnd() + "\n" + line;
    }
}

[HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
internal static class RobotServiceGizmos
{
    private static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> values, Pawn __instance)
    {
        foreach (Gizmo gizmo in values)
            yield return gizmo;

        if (DropRobotService.GetCountdown(__instance) != null)
            yield return new RobotServiceCountdown(__instance);
    }
}

internal sealed class RobotServiceCountdown : Gizmo
{
    private readonly Pawn robot;

    internal RobotServiceCountdown(Pawn robot)
    {
        this.robot = robot;
        Order = -99f;
    }

    internal string Label => DropRobotService.GetCountdown(robot);

    public override float GetWidth(float maxWidth) => Math.Min(150f, maxWidth);

    public override GizmoResult GizmoOnGUI(Vector2 topLeft, float maxWidth, GizmoRenderParms parms)
    {
        Rect rect = new(topLeft.x, topLeft.y, GetWidth(maxWidth), 75f);
        Widgets.DrawWindowBackground(rect);

        GameFont font = Text.Font;
        TextAnchor anchor = Text.Anchor;
        Text.Font = GameFont.Small;
        Text.Anchor = TextAnchor.MiddleCenter;
        Widgets.Label(rect.ContractedBy(6f), Label ?? "");
        Text.Anchor = anchor;
        Text.Font = font;
        return new GizmoResult(GizmoState.Clear);
    }
}

public sealed class DropRobotDeployment : IExposable
{
    public Pawn Pawn;
    public int RetireAt;

    public void ExposeData()
    {
        Scribe_References.Look(ref Pawn, "pawn");
        Scribe_Values.Look(ref RetireAt, "retireAt", -1);
    }
}
