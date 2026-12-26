using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace OmnipotentArtifact;

public sealed class Command_ArtifactCatalog(Ability ability, Pawn pawn) : Command_Ability(ability, pawn)
{
    public override void ProcessInput(Event ev)
    {
        if (ArtifactCatalog.CanCreate(Ability.pawn))
            Find.WindowStack.Add(new ArtifactCatalog(Ability.pawn));
        else
            Messages.Message("OA_RequiresMap".Translate(), MessageTypeDefOf.RejectInput, historical: false);
    }
}

internal sealed class ArtifactCatalog : Window
{
    private const float RowHeight = 31f;
    private readonly Pawn caster;
    private readonly List<ThingDef> catalog;
    private List<ThingDef> visible;
    private string query = "";
    private Vector2 scroll;

    internal ArtifactCatalog(Pawn caster)
    {
        this.caster = caster;
        catalog = DefDatabase<ThingDef>.AllDefsListForReading.Where(IsCatalogItem)
            .OrderBy(def => def.LabelCap.ToString(), StringComparer.CurrentCultureIgnoreCase).ToList();
        visible = catalog;
        doCloseX = true;
        absorbInputAroundWindow = true;
        forcePause = true;
    }

    public override Vector2 InitialSize => new(720f, 680f);

    public override void DoWindowContents(Rect inRect)
    {
        Widgets.Label(new Rect(0f, 0f, inRect.width, 30f), "OA_CatalogTitle".Translate());
        string newQuery = Widgets.TextField(new Rect(0f, 35f, inRect.width, 30f), query);
        if (newQuery != query)
        {
            query = newQuery;
            string search = query.Trim();
            visible = catalog.Where(def => def.label.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                || def.defName.Contains(search, StringComparison.OrdinalIgnoreCase)).ToList();
            scroll = Vector2.zero;
        }

        Widgets.Label(new Rect(0f, 69f, inRect.width, 26f), "OA_CatalogCount".Translate(visible.Count));
        Rect output = new(0f, 100f, inRect.width, inRect.height - 100f);
        Rect content = new(0f, 0f, output.width - 18f, visible.Count * RowHeight);
        Widgets.BeginScrollView(output, ref scroll, content);
        int first = Mathf.Max(0, Mathf.FloorToInt(scroll.y / RowHeight));
        int end = Mathf.Min(visible.Count, Mathf.CeilToInt((scroll.y + output.height) / RowHeight));
        for (int i = first; i < end; i++)
        {
            ThingDef def = visible[i];
            Rect row = new(0f, i * RowHeight, content.width, RowHeight);
            Widgets.DrawHighlightIfMouseover(row);
            Widgets.ThingIcon(new Rect(3f, row.y + 2f, 27f, 27f), def);
            Widgets.Label(new Rect(37f, row.y + 4f, row.width - 131f, 26f), def.LabelCap);
            Widgets.Label(new Rect(row.width - 84f, row.y + 4f, 84f, 26f), $"×{def.stackLimit}");
            TooltipHandler.TipRegion(row, def.defName);
            if (Widgets.ButtonInvisible(row))
                TrySpawn(caster, def);
        }
        Widgets.EndScrollView();
    }

    internal static bool CanCreate(Pawn pawn) => SovereignAbility.CanUse(pawn) && pawn.Spawned;

    internal static bool IsCatalogItem(ThingDef def) => def.category == ThingCategory.Item
        && def != ArtifactDefOf.OA_SovereignImplant && !def.IsCorpse
        && !typeof(MinifiedThing).IsAssignableFrom(def.thingClass)
        && (!def.MadeFromStuff || GenStuff.DefaultStuffFor(def) != null);

    internal static Thing MakeItem(ThingDef def, bool legendary)
    {
        Thing thing = ThingMaker.MakeThing(def, def.MadeFromStuff ? GenStuff.DefaultStuffFor(def) : null);
        if (legendary && (def.IsWeapon || def.IsApparel || thing.TryGetComp<CompArt>() != null))
            thing.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Legendary, ArtGenerationContext.Outsider);
        return thing;
    }

    internal static bool TrySpawn(Pawn pawn, ThingDef def)
    {
        if (!CanCreate(pawn) || !IsCatalogItem(def))
        {
            Messages.Message("OA_CatalogUnavailable".Translate(), MessageTypeDefOf.RejectInput, historical: false);
            return false;
        }

        Thing stack = MakeItem(def, legendary: true);
        stack.stackCount = def.stackLimit;
        if (GenPlace.TryPlaceThing(stack, pawn.Position, pawn.Map, ThingPlaceMode.Near))
            return true;

        stack.Destroy();
        Messages.Message("OA_NoSpawnSpace".Translate(), pawn, MessageTypeDefOf.RejectInput, historical: false);
        return false;
    }
}
