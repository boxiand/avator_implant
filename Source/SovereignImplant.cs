using System.Diagnostics;
using System.Linq;
using RimWorld;
using Verse;

namespace OmnipotentArtifact;

[DefOf]
public static class ArtifactDefOf
{
    public static ThingDef OA_SovereignImplant;
    public static HediffDef OA_SovereignImplantHediff;
    public static HediffDef OA_AbsoluteParalysis;
    public static HediffDef OA_SupermanBoost;
    public static AbilityDef OA_DeployDropRobot;
    public static PawnKindDef OA_AuxiliaryRobot;
    public static XenotypeDef OA_AuxiliaryXenoform;

    static ArtifactDefOf() => DefOfHelper.EnsureInitializedInCtor(typeof(ArtifactDefOf));
}

public sealed class SovereignImplantState : GameComponent
{
    private const int RestorationInterval = GenDate.TicksPerDay / 2;
    private bool delivered;
    private Thing authorizedImplant;
    private Pawn bearer;
    private int nextRestorationTick;
    private float lastLivingRest = -1f;
    private long loadTimestamp;
    private bool reportedResurrectionFailure;

    public SovereignImplantState(Game game) { }

    internal static SovereignImplantState Current => Verse.Current.Game?.GetComponent<SovereignImplantState>();

    internal static bool Protects(Pawn pawn) => pawn != null && Current?.bearer == pawn;

    internal Map BearerMap => bearer?.MapHeld;

    public override void StartedNewGame() => loadTimestamp = Stopwatch.GetTimestamp();

    public override void LoadedGame()
    {
        loadTimestamp = Stopwatch.GetTimestamp();
        // Older saves serialized Drop Robot as a plain SovereignAbility.
        AbilityDef drop = ArtifactDefOf.OA_DeployDropRobot;
        if (bearer?.abilities?.GetAbility(drop)?.GetType() == typeof(SovereignAbility))
        {
            bearer.abilities.RemoveAbility(drop);
            bearer.abilities.GainAbility(drop);
        }
        if (bearer is { Dead: false })
            RestorePsylink(bearer);
    }

    public override void ExposeData()
    {
        Scribe_Values.Look(ref delivered, "delivered");
        Scribe_References.Look(ref authorizedImplant, "authorizedImplant");
        Scribe_References.Look(ref bearer, "bearer");
        Scribe_Values.Look(ref nextRestorationTick, "nextRestorationTick");
        Scribe_Values.Look(ref lastLivingRest, "lastLivingRest", -1f);
    }

    public override void GameComponentUpdate()
    {
        if (delivered || loadTimestamp == 0 || Stopwatch.GetElapsedTime(loadTimestamp).TotalSeconds < 4)
            return;

        Map map = Find.Maps.FirstOrDefault(m => m.IsPlayerHome);
        if (map == null)
            return;

        IntVec3 cell = DropCellFinder.TradeDropSpot(map);
        if (!cell.IsValid)
            return;

        authorizedImplant = ThingMaker.MakeThing(ArtifactDefOf.OA_SovereignImplant);
        DropPodUtility.DropThingsNear(cell, map, new[] { authorizedImplant }, forbid: false);
        delivered = true;
        Find.LetterStack.ReceiveLetter("OA_DeliveryLabel".Translate(), "OA_DeliveryText".Translate(),
            LetterDefOf.PositiveEvent, new TargetInfo(cell, map));
    }

    public override void GameComponentTick()
    {
        if (bearer == null)
            return;

        if (bearer.Dead)
        {
            TryRecoverBearer();
            return;
        }

        bearer.psychicEntropy?.RechargePsyfocus();
        RememberRest();
        reportedResurrectionFailure = false;
        if (Find.TickManager.TicksGame >= nextRestorationTick)
        {
            ArtifactRestoration.Restore(bearer);
            nextRestorationTick = Find.TickManager.TicksGame + RestorationInterval;
        }
    }

    private void RememberRest()
    {
        if (bearer.needs?.rest is Need_Rest restNeed)
            lastLivingRest = restNeed.CurLevel;
    }

    private void TryRecoverBearer()
    {
        if (bearer.Corpse is { SpawnedOrAnyParentSpawned: true } and not UnnaturalCorpse
            && !bearer.Discarded
            && ResurrectionUtility.TryResurrect(bearer, new ResurrectionParams { removeDiedThoughts = true }))
        {
            if (lastLivingRest >= 0f && bearer.needs?.rest is Need_Rest restNeed)
                restNeed.CurLevel = lastLivingRest;
            ArtifactRestoration.Restore(bearer);
            RestorePsylink(bearer);
            reportedResurrectionFailure = false;
            Messages.Message("OA_Resurrected".Translate(bearer.LabelShortCap), bearer, MessageTypeDefOf.PositiveEvent);
            return;
        }

        if (!reportedResurrectionFailure)
        {
            Log.Warning("[Omnipotent Artifact] Could not revive the implant bearer: no recoverable corpse on an active map.");
            reportedResurrectionFailure = true;
        }
    }

    internal AcceptanceReport CanInstall(Thing item, Pawn pawn)
    {
        if (!pawn.IsColonistPlayerControlled)
            return "OA_InstallColonistOnly".Translate().ToString();
        if (!delivered || bearer != null || authorizedImplant != item)
            return "OA_InstallUnique".Translate().ToString();
        if (pawn.health.hediffSet.GetBrain() == null)
            return "OA_InstallNoBrain".Translate().ToString();
        return true;
    }

    internal void Install(Thing item, Pawn pawn)
    {
        AcceptanceReport report = CanInstall(item, pawn);
        if (!report.Accepted)
        {
            Messages.Message(report.Reason, pawn, MessageTypeDefOf.RejectInput, historical: false);
            return;
        }

        bearer = pawn;
        RememberRest();
        pawn.health.AddHediff(ArtifactDefOf.OA_SovereignImplantHediff, pawn.health.hediffSet.GetBrain());
        pawn.ageTracker.AgeBiologicalTicks = System.Math.Min(pawn.ageTracker.AgeBiologicalTicks, 30L * GenDate.TicksPerYear);
        ArtifactRestoration.Restore(pawn);
        RestorePsylink(pawn);
        pawn.Notify_DisabledWorkTypesChanged();
        nextRestorationTick = Find.TickManager.TicksGame + RestorationInterval;
        authorizedImplant = null;
        item.Destroy();
        Messages.Message("OA_Installed".Translate(pawn.LabelShortCap), pawn, MessageTypeDefOf.PositiveEvent);
    }

    private static void RestorePsylink(Pawn pawn)
    {
        ArtifactPsylink.TryRaiseTo(pawn, 6);
        pawn.psychicEntropy?.RemoveAllEntropy();
    }
}

public sealed class CompInstallSovereignImplant : CompUseEffect
{
    public override AcceptanceReport CanBeUsedBy(Pawn p)
    {
        return SovereignImplantState.Current?.CanInstall(parent, p)
            ?? new AcceptanceReport("OA_InstallUnique".Translate().ToString());
    }

    public override void DoEffect(Pawn usedBy)
    {
        SovereignImplantState.Current.Install(parent, usedBy);
    }
}

internal static class ArtifactRestoration
{
    internal static bool IsHarmful(Hediff hediff) =>
        hediff.def.isBad || hediff.def == HediffDefOf.RevenantHypnosis || hediff.def == HediffDefOf.MetalhorrorImplant;

    internal static void Restore(Pawn pawn, bool restoreRest = false)
    {
        Pawn_HealthTracker health = pawn.health;
        foreach (Hediff_MissingPart missing in health.hediffSet.GetMissingPartsCommonAncestors().ToArray())
            health.RestorePart(missing.Part);

        foreach (Hediff hediff in health.hediffSet.hediffs.Where(IsHarmful).ToArray())
            health.RemoveHediff(hediff);

        pawn.MentalState?.RecoverFromState();
        MemoryThoughtHandler memories = pawn.needs?.mood?.thoughts.memories;
        if (memories != null)
        {
            foreach (Thought_Memory memory in memories.Memories.Where(thought => thought.MoodOffset() < 0).ToArray())
                memories.RemoveMemory(memory);
        }

        if (pawn.needs != null)
        {
            foreach (Need need in pawn.needs.AllNeeds.Where(need => IsProtectedNeed(need) || restoreRest && need is Need_Rest))
                need.CurLevel = need.MaxLevel;
        }
    }

    internal static bool IsProtectedNeed(Need need) =>
        need is Need_Food or Need_Joy or Need_Comfort or Need_Mood;
}

internal static class ArtifactPsylink
{
    internal static bool TryRaiseTo(Pawn pawn, int level)
    {
        int missing = level - pawn.GetPsylinkLevel();
        if (missing > 0)
        {
            pawn.ChangePsylinkLevel(missing, sendLetter: false);
            // With no existing Psylink, RimWorld only installs the first level.
            missing = level - pawn.GetPsylinkLevel();
            if (missing > 0 && pawn.GetMainPsylinkSource() != null)
                pawn.ChangePsylinkLevel(missing, sendLetter: false);
        }

        if (pawn.GetPsylinkLevel() < level)
        {
            Log.Warning($"[Omnipotent Artifact] Could not raise {pawn.LabelShortCap}'s Psylink to level {level}.");
            return false;
        }

        pawn.psychicEntropy?.RechargePsyfocus();
        return true;
    }
}
