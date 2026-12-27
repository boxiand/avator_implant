using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace OmnipotentArtifact;

public sealed class Command_ArtifactMap(Ability ability, Pawn pawn) : Command_Ability(ability, pawn)
{
    public override void ProcessInput(Event ev) => ((ArtifactMapAbility)Ability).BeginDestinationTargeting();
}

public abstract class ArtifactMapAbility : SovereignAbility
{
    protected ArtifactMapAbility(Pawn pawn) : base(pawn) { }

    protected ArtifactMapAbility(Pawn pawn, AbilityDef def) : base(pawn, def) { }

    protected virtual bool CanCreateCamp => false;
    protected abstract string CellPromptKey { get; }
    protected abstract string InvalidCellKey { get; }
    private static Rect WorldMapButton => new(UI.screenWidth / 2f - 80f, UI.screenHeight - 86f, 160f, 30f);

    internal void BeginDestinationTargeting()
    {
        if (!CheckCaster())
            return;

        SoundDefOf.Tick_Tiny.PlayOneShotOnCamera();
        Find.DesignatorManager.Deselect();
        Find.WorldTargeter.StopTargeting();
        Map map = pawn.Map ?? Find.CurrentMap;
        if (map != null)
            FocusAndPickCell(map, pawn.Map == map ? pawn.Position : map.Center);
        else
            BeginWorldTargeting();
    }

    internal void BeginWorldTargeting()
    {
        Find.Targeter.StopTargeting();
        CameraJumper.TryShowWorld();
        CameraJumper.TryJump(CameraJumper.GetWorldTarget(pawn));
        Find.WorldTargeter.BeginTargeting(Activate, canTargetTiles: true, mouseAttachment: def.uiIcon,
            extraLabelGetter: target => (CanApplyOn(target) ? "OA_PickDestinationMap" : "OA_InvalidDestinationMap").Translate(),
            showCancelButton: true);
    }

    private static MapParent GetMapParent(GlobalTargetInfo target) =>
        target.WorldObject as MapParent ?? Find.WorldObjects.MapParentAt(target.Tile);

    public override bool CanApplyOn(GlobalTargetInfo target) => target.Tile.Valid
        && (GetMapParent(target) != null || (CanCreateCamp && target.Tile.Layer.IsRootSurface && !Find.World.Impassable(target.Tile)));

    public override bool Activate(GlobalTargetInfo target)
    {
        if (!CheckCaster())
            return false;
        if (!CanApplyOn(target))
            return Reject("OA_InvalidDestinationMap");

        MapParent parent = GetMapParent(target);
        if (parent?.Map is Map map)
        {
            FocusAndPickCell(map, map.Center);
            return true;
        }

        LongEventHandler.QueueLongEvent(() => GenerateAndPickCell(target), "GeneratingMap", doAsynchronously: false, null);
        return true;
    }

    internal void GenerateAndPickCell(GlobalTargetInfo target)
    {
        if (!CheckCaster())
            return;
        if (!CanApplyOn(target))
        {
            Reject("OA_InvalidDestinationMap");
            return;
        }

        MapParent parent = GetMapParent(target);
        if (parent == null)
        {
            parent = (MapParent)WorldObjectMaker.MakeWorldObject(WorldObjectDefOf.Camp);
            parent.Tile = target.Tile;
            parent.SetFaction(Faction.OfPlayer);
            Find.WorldObjects.Add(parent);
        }

        Map destination = parent.Map ?? GetOrGenerateMapUtility.GetOrGenerateMap(parent.Tile,
            parent.def.overrideMapSize ?? Find.World.info.initialMapSize, parent.def);
        if (destination == null)
        {
            Reject("OA_InvalidDestinationMap");
            return;
        }

        LongEventHandler.ExecuteWhenFinished(() =>
        {
            // Unvisited maps can be removed on the next tick until a colonist arrives.
            Find.TickManager.Pause();
            FocusAndPickCell(destination, destination.Center);
        });
    }

    public override void QueueCastingJob(GlobalTargetInfo target) => Activate(target);

    private void FocusAndPickCell(Map map, IntVec3 focus)
    {
        Find.Targeter.StopTargeting();
        CameraJumper.TryJump(focus, map);
        var cells = new TargetingParameters { canTargetLocations = true, canTargetPawns = false, canTargetBuildings = false };
        Find.Targeter.BeginTargeting(cells,
            target => TryUseCell(map, target.Cell),
            highlightAction: null,
            targetValidator: target => !Mouse.IsOver(WorldMapButton.ExpandedBy(4f))
                && Find.CurrentMap == map && IsValidCell(map, target.Cell),
            mouseAttachment: def.uiIcon,
            onGuiAction: target =>
            {
                Rect button = WorldMapButton;
                if (!Mouse.IsOver(button.ExpandedBy(4f)))
                    Widgets.MouseAttachedLabel((target.IsValid && !IsValidCell(map, target.Cell)
                        ? InvalidCellKey : CellPromptKey).Translate());
                Widgets.DrawWindowBackground(button.ExpandedBy(4f));
                if (Widgets.ButtonText(button, "OA_SwitchToWorldMap".Translate()))
                    BeginWorldTargeting();
            });
    }

    public override bool CanApplyOn(LocalTargetInfo target) => pawn.Map is Map map && IsValidCell(map, target.Cell);

    public override bool Activate(LocalTargetInfo target, LocalTargetInfo dest) => TryUseCell(pawn.Map, target.Cell);

    internal bool TryUseCell(Map map, IntVec3 cell)
    {
        if (!CheckCaster())
            return false;
        if (map == null || !Find.Maps.Contains(map))
            return Reject("OA_InvalidDestinationMap");
        if (!IsValidCell(map, cell))
            return Reject(InvalidCellKey);

        if (cell.Fogged(map))
            FloodFillerFog.FloodUnfog(cell, map);
        ApplyToCell(map, cell);
        return true;
    }

    private bool CheckCaster()
    {
        if (!CanUse(pawn))
            return Reject("OA_OnlyBearerCanCast");
        return pawn.Spawned || pawn.GetCaravan() != null || Reject("OA_CasterUnavailable");
    }

    private static bool Reject(string key)
    {
        Messages.Message(key.Translate(), MessageTypeDefOf.RejectInput, historical: false);
        return false;
    }

    protected abstract bool IsValidCell(Map map, IntVec3 cell);
    protected abstract void ApplyToCell(Map map, IntVec3 cell);
}
