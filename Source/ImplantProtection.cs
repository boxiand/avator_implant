using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;

namespace OmnipotentArtifact;

public sealed class ArtifactMod : Mod
{
    public ArtifactMod(ModContentPack content) : base(content)
    {
        new Harmony("box10199.omnipotentartifact").PatchAll(typeof(ArtifactMod).Assembly);
    }
}

[HarmonyPatch(typeof(Thing), nameof(Thing.TakeDamage))]
internal static class DamageProtection
{
    private static bool Prefix(Thing __instance, ref DamageWorker.DamageResult __result)
    {
        if (__instance is not Pawn pawn || !SovereignImplantState.Protects(pawn))
            return true;

        __result = new DamageWorker.DamageResult();
        return false;
    }
}

[HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
internal static class DeathProtection
{
    private static bool Prefix(Pawn __instance) => !SovereignImplantState.Protects(__instance);
}

[HarmonyPatch(typeof(Pawn_HealthTracker), "MakeDowned")]
internal static class DowningProtection
{
    private static bool Prefix(Pawn ___pawn) => !SovereignImplantState.Protects(___pawn);
}

[HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.AddHediff),
    typeof(Hediff), typeof(BodyPartRecord), typeof(DamageInfo?), typeof(DamageWorker.DamageResult))]
internal static class HealthEffectProtection
{
    private static bool Prefix(Pawn ___pawn, Hediff hediff) =>
        !SovereignImplantState.Protects(___pawn) || !ArtifactRestoration.IsHarmful(hediff);
}

[HarmonyPatch(typeof(Pawn_HealthTracker), nameof(Pawn_HealthTracker.RemoveHediff))]
internal static class ImplantRemovalProtection
{
    private static bool Prefix(Pawn ___pawn, Hediff hediff) =>
        !SovereignImplantState.Protects(___pawn) || hediff.def != ArtifactDefOf.OA_SovereignImplantHediff;
}

[HarmonyPatch(typeof(Pawn), nameof(Pawn.Destroy))]
internal static class DestructionProtection
{
    private static bool Prefix(Pawn __instance) => !SovereignImplantState.Protects(__instance);
}

[HarmonyPatch(typeof(Pawn), nameof(Pawn.Discard))]
internal static class DiscardProtection
{
    private static bool Prefix(Pawn __instance) => !SovereignImplantState.Protects(__instance);
}

[HarmonyPatch(typeof(WorldPawns), nameof(WorldPawns.PassToWorld))]
internal static class WorldPawnProtection
{
    private static void Prefix(Pawn pawn, ref PawnDiscardDecideMode discardMode)
    {
        if (SovereignImplantState.Protects(pawn))
            discardMode = PawnDiscardDecideMode.KeepForever;
    }
}

[HarmonyPatch(typeof(WorldPawns), nameof(WorldPawns.RemoveAndDiscardPawnViaGC))]
internal static class WorldPawnGcProtection
{
    private static bool Prefix(Pawn p) => !SovereignImplantState.Protects(p);
}

[HarmonyPatch(typeof(KidnappedPawnsTracker), nameof(KidnappedPawnsTracker.Kidnap))]
internal static class KidnappingProtection
{
    private static bool Prefix(Pawn pawn) => !SovereignImplantState.Protects(pawn);
}

[HarmonyPatch(typeof(Pawn), nameof(Pawn.SetFaction))]
internal static class FactionProtection
{
    private static bool Prefix(Pawn __instance, Faction newFaction) =>
        !SovereignImplantState.Protects(__instance) || newFaction?.IsPlayer == true;
}

[HarmonyPatch(typeof(Pawn_GuestTracker), nameof(Pawn_GuestTracker.SetGuestStatus))]
internal static class GuestStatusProtection
{
    private static bool Prefix(Pawn ___pawn, Faction newHost) =>
        newHost == null || !SovereignImplantState.Protects(___pawn);
}

[HarmonyPatch(typeof(Pawn), nameof(Pawn.GetDisabledWorkTypes))]
internal static class WorkRefusalProtection
{
    private static bool Prefix(Pawn __instance, ref List<WorkTypeDef> __result)
    {
        if (!SovereignImplantState.Protects(__instance) || !__instance.ageTracker.Adult)
            return true;

        __result = new List<WorkTypeDef>();
        return false;
    }
}

[HarmonyPatch(typeof(Pawn), nameof(Pawn.CombinedDisabledWorkTags), MethodType.Getter)]
internal static class WorkTagProtection
{
    private static bool Prefix(Pawn __instance, ref WorkTags __result)
    {
        if (!SovereignImplantState.Protects(__instance) || !__instance.ageTracker.Adult)
            return true;

        __result = WorkTags.None;
        return false;
    }
}

[HarmonyPatch(typeof(MutantUtility), nameof(MutantUtility.SetPawnAsMutantInstantly))]
internal static class ForcedMutationProtection
{
    private static bool Prefix(Pawn pawn) => !SovereignImplantState.Protects(pawn);
}

[HarmonyPatch(typeof(Pawn_MutantTracker), nameof(Pawn_MutantTracker.Turn))]
internal static class DelayedMutationProtection
{
    private static bool Prefix(Pawn ___pawn) => !SovereignImplantState.Protects(___pawn);
}

[HarmonyPatch(typeof(MentalStateHandler), nameof(MentalStateHandler.TryStartMentalState))]
internal static class MentalStateProtection
{
    private static bool Prefix(Pawn ___pawn) => !SovereignImplantState.Protects(___pawn);
}

[HarmonyPatch(typeof(StunHandler), nameof(StunHandler.StunFor))]
internal static class StunProtection
{
    private static bool Prefix(StunHandler __instance) =>
        __instance.parent is not Pawn pawn || !SovereignImplantState.Protects(pawn);
}

[HarmonyPatch(typeof(FireUtility), nameof(FireUtility.CanEverAttachFire))]
internal static class FireProtection
{
    private static void Postfix(Thing t, ref bool __result)
    {
        if (t is Pawn pawn && SovereignImplantState.Protects(pawn))
            __result = false;
    }
}

[HarmonyPatch(typeof(Pawn_AgeTracker), "TickBiologicalAge")]
internal static class AgingProtection
{
    private static bool Prefix(Pawn ___pawn) => !SovereignImplantState.Protects(___pawn);
}

[HarmonyPatch(typeof(Need), nameof(Need.CurLevel), MethodType.Getter)]
internal static class ProtectedNeedLevel
{
    private static void Postfix(Need __instance, Pawn ___pawn, ref float __result)
    {
        if (ArtifactNeedProtection.IsLocked(__instance, ___pawn))
            __result = __instance.MaxLevel;
    }
}

[HarmonyPatch(typeof(Need), nameof(Need.CurLevel), MethodType.Setter)]
internal static class ProtectedNeedChange
{
    private static void Prefix(Need __instance, Pawn ___pawn, ref float value)
    {
        if (ArtifactNeedProtection.IsLocked(__instance, ___pawn))
            value = __instance.MaxLevel;
    }
}

internal static class ArtifactNeedProtection
{
    internal static bool IsLocked(Need need, Pawn pawn) =>
        (SovereignImplantState.Protects(pawn) && ArtifactRestoration.IsProtectedNeed(need))
        || (DropRobotService.IsRobot(pawn) && (ArtifactRestoration.IsProtectedNeed(need) || need is Need_Rest));
}

[HarmonyPatch(typeof(VerbProperties), nameof(VerbProperties.AdjustedMeleeDamageAmount), typeof(Verb), typeof(Pawn))]
internal static class SupermanMeleeDamage
{
    private static void Postfix(VerbProperties __instance, Verb ownerVerb, Pawn attacker, ref float __result)
    {
        if (!SovereignImplantState.Protects(attacker) || !attacker.health.hediffSet.HasHediff(ArtifactDefOf.OA_SupermanBoost))
            return;
        float chance = Math.Max(0.01f, attacker.GetStatValue(StatDefOf.MeleeHitChance));
        int cooldown = __instance.AdjustedCooldownTicks(ownerVerb, attacker);
        __result = __result * 5f + cooldown / chance;
    }
}

[HarmonyPatch(typeof(MassUtility), nameof(MassUtility.Capacity))]
internal static class CaravanCapacity
{
    private static void Postfix(Pawn p, ref float __result)
    {
        if (SovereignImplantState.Protects(p))
            __result = Math.Max(100f, __result);
    }
}

[HarmonyPatch(typeof(StatWorker), nameof(StatWorker.GetValue), typeof(StatRequest), typeof(bool))]
internal static class ImplantStats
{
    private static void Postfix(StatDef ___stat, StatRequest req, ref float __result)
    {
        if (req.Thing is not Pawn pawn || !SovereignImplantState.Protects(pawn))
            return;
        if (___stat == StatDefOf.CarryingCapacity)
            __result = Math.Max(100f, __result);
        else if (___stat == StatDefOf.MechBandwidth && MechanitorUtility.IsMechanitor(pawn))
            __result += 30f;
    }
}

[HarmonyPatch(typeof(CompRevenant), nameof(CompRevenant.Hypnotize))]
internal static class RevenantProtection
{
    private static bool Prefix(Pawn victim) => !SovereignImplantState.Protects(victim);
}

[HarmonyPatch(typeof(MetalhorrorUtility), nameof(MetalhorrorUtility.CanBeInfected))]
internal static class MetalhorrorInfectionProtection
{
    private static void Postfix(Pawn pawn, ref bool __result)
    {
        if (SovereignImplantState.Protects(pawn))
            __result = false;
    }
}

[HarmonyPatch(typeof(Hediff_MetalhorrorImplant), nameof(Hediff_MetalhorrorImplant.Emerge))]
internal static class MetalhorrorEmergenceProtection
{
    private static bool Prefix(Hediff_MetalhorrorImplant __instance) =>
        !SovereignImplantState.Protects(__instance.pawn);
}

[HarmonyPatch(typeof(WorldComponent_GravshipController), "RemoveGravshipFromMap")]
internal static class GravAnchorProtection
{
    private static void Postfix(Gravship __result, Map ___map, ref bool ___mapHasGravAnchor)
    {
        if (__result != null && ___map != null && SovereignImplantState.Current?.BearerMap == ___map)
            ___mapHasGravAnchor = true;
    }
}

[HarmonyPatch(typeof(Pawn_PsychicEntropyTracker), nameof(Pawn_PsychicEntropyTracker.TryAddEntropy))]
internal static class PsychicEntropyProtection
{
    private static bool Prefix(Pawn_PsychicEntropyTracker __instance, ref bool __result)
    {
        if (!SovereignImplantState.Protects(__instance.Pawn))
            return true;

        __instance.RemoveAllEntropy();
        __result = true;
        return false;
    }
}

[HarmonyPatch(typeof(Pawn_PsychicEntropyTracker), nameof(Pawn_PsychicEntropyTracker.OffsetPsyfocusDirectly))]
internal static class PsyfocusProtection
{
    private static void Prefix(Pawn_PsychicEntropyTracker __instance, ref float offset)
    {
        if (SovereignImplantState.Protects(__instance.Pawn))
            offset = 1f;
    }
}
