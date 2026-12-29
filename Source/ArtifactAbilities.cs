using System;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace OmnipotentArtifact;

public class SovereignAbility : Ability
{
    public SovereignAbility(Pawn pawn) : base(pawn) { }

    public SovereignAbility(Pawn pawn, AbilityDef def) : base(pawn, def) { }

    internal static bool CanUse(Pawn actor) => SovereignImplantState.Protects(actor) && !actor.Dead
        && actor.health.hediffSet.HasHediff(ArtifactDefOf.OA_SovereignImplantHediff);

    public override AcceptanceReport CanCast => CanUse(pawn)
        ? base.CanCast : new AcceptanceReport("OA_OnlyBearerCanCast".Translate().ToString());

    public override bool CanQueueCast => CanUse(pawn) && base.CanQueueCast;

    public override bool Activate(LocalTargetInfo target, LocalTargetInfo dest) =>
        CanUse(pawn) && base.Activate(target, dest);

    public override bool Activate(GlobalTargetInfo target) =>
        CanUse(pawn) && base.Activate(target);

    public override IEnumerable<Command> GetGizmos() => CanUse(pawn)
        ? base.GetGizmos() : Array.Empty<Command>();
}

public abstract class ArtifactPawnEffect : CompAbilityEffect
{
    protected virtual bool CanTargetPawn(Pawn target) => !target.Dead;

    public override bool Valid(LocalTargetInfo target, bool throwMessages = false)
    {
        if (target.Pawn is Pawn pawn && CanTargetPawn(pawn))
            return true;
        if (throwMessages)
            Messages.Message("OA_InvalidPawnTarget".Translate(), MessageTypeDefOf.RejectInput, historical: false);
        return false;
    }
}

public sealed class AbsoluteParalysisEffect : ArtifactPawnEffect
{
    protected override bool CanTargetPawn(Pawn target) => base.CanTargetPawn(target)
        && (target.RaceProps.Humanlike || target.RaceProps.Animal || target.RaceProps.IsMechanoid)
        && !target.IsEntity && !SovereignImplantState.Protects(target) && !target.kindDef.forceDeathOnDowned
        && !(target.RaceProps.alwaysAwake && target.RaceProps.doesntMove);

    public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
    {
        if (Valid(target, true))
            target.Pawn.health.AddHediff(ArtifactDefOf.OA_AbsoluteParalysis);
    }
}

public sealed class ConvertAllegianceEffect : ArtifactPawnEffect
{
    protected override bool CanTargetPawn(Pawn target) => base.CanTargetPawn(target) && target.HostileTo(Faction.OfPlayer)
        && (target.RaceProps.Humanlike || target.RaceProps.Animal || target.RaceProps.IsMechanoid);

    public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
    {
        if (!Valid(target, true))
            return;

        Pawn pawn = target.Pawn;
        Pawn caster = parent.pawn;
        pawn.MentalState?.RecoverFromState();
        RecruitUtility.Recruit(pawn, Faction.OfPlayer, caster);

        if (pawn.RaceProps.Humanlike && Faction.OfPlayer.ideos?.PrimaryIdeo is Ideo colonyIdeo)
            pawn.ideo?.SetIdeo(colonyIdeo);

        if (pawn.RaceProps.IsMechanoid && MechanitorUtility.IsMechanitor(caster))
        {
            Pawn previousOverseer = pawn.GetOverseer();
            if (previousOverseer != caster)
            {
                if (previousOverseer != null)
                    previousOverseer.relations.TryRemoveDirectRelation(PawnRelationDefOf.Overseer, pawn);
                caster.relations.AddDirectRelation(PawnRelationDefOf.Overseer, pawn);
            }
        }
    }
}

public sealed class CompleteRestorationEffect : ArtifactPawnEffect
{
    public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
    {
        if (Valid(target, true))
            ArtifactRestoration.Restore(target.Pawn, restoreRest: !SovereignImplantState.Protects(target.Pawn));
    }
}

public sealed class ReverseAgeEffect : ArtifactPawnEffect
{
    protected override bool CanTargetPawn(Pawn target) => base.CanTargetPawn(target) && target.RaceProps.IsFlesh;

    public override void Apply(LocalTargetInfo target, LocalTargetInfo dest)
    {
        if (!Valid(target, true))
            return;

        Pawn pawn = target.Pawn;
        Pawn_AgeTracker tracker = pawn.ageTracker;
        long floor = pawn.RaceProps.Humanlike ? 18L * GenDate.TicksPerYear : tracker.AdultMinAgeTicks;
        if (tracker.AgeBiologicalTicks > floor)
            tracker.AgeBiologicalTicks = Math.Max(floor, tracker.AgeBiologicalTicks - 10L * GenDate.TicksPerYear);
        if (pawn.RaceProps.Humanlike)
            tracker.ResetAgeReversalDemand(Pawn_AgeTracker.AgeReversalReason.ViaTreatment);
    }
}
