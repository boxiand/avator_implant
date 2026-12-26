using System;
using System.Linq;
using RimWorld;
using Verse;

namespace OmnipotentArtifact;

internal static class DropRobotLoadout
{
    private static readonly Func<Pawn, bool>[] Upgrades = [TryInstallImplant, TryAddXenogene, TryGrantPsylink];

    internal static void Generate(Pawn robot)
    {
        int upgradesLeft = Rand.RangeInclusive(1, 2);
        foreach (Func<Pawn, bool> upgrade in Upgrades.InRandomOrder())
        {
            if (upgrade(robot) && --upgradesLeft == 0)
                break;
        }

        foreach (SkillRecord skill in robot.skills.skills.Where(skill => !skill.TotallyDisabled)
                     .InRandomOrder().Take(Rand.RangeInclusive(1, 2)))
        {
            skill.Level = Math.Max(skill.Level, Rand.RangeInclusive(8, SkillRecord.MaxLevel));
            if (skill.passion == Passion.None)
                skill.passion = Rand.Bool ? Passion.Minor : Passion.Major;
        }

        Equip(robot);
    }

    private static void Equip(Pawn robot)
    {
        robot.equipment.DestroyAllEquipment();
        robot.apparel.DestroyAll();
        var gear = DefDatabase<ThingDef>.AllDefsListForReading.Where(def => def.category == ThingCategory.Item
            && def != ArtifactDefOf.OA_SovereignImplant && !def.destroyOnDrop);

        foreach (ThingDef def in gear.Where(def => def.IsWeapon && def.equipmentType == EquipmentType.Primary
                     && typeof(ThingWithComps).IsAssignableFrom(def.thingClass)
                     && (!def.IsRangedWeapon || !robot.WorkTagIsDisabled(WorkTags.Shooting))).InRandomOrder())
        {
            if (TryMakeGear(def, robot) is not ThingWithComps weapon)
                continue;
            robot.equipment.AddEquipment(weapon);
            break;
        }

        foreach (ThingDef def in gear.Where(def => def.IsApparel && typeof(Apparel).IsAssignableFrom(def.thingClass)
                     && def.apparel.PawnCanWear(robot) && ApparelUtility.HasPartsToWear(robot, def)).InRandomOrder())
        {
            if (!robot.apparel.WornApparel.All(worn => ApparelUtility.CanWearTogether(worn.def, def, robot.RaceProps.body))
                || TryMakeGear(def, robot) is not Apparel apparel)
                continue;
            robot.apparel.Wear(apparel);
            if (robot.apparel.WornApparel.Count == 3)
                break;
        }

        if (robot.equipment.Primary == null || robot.apparel.WornApparelCount == 0)
            Log.Warning("[Omnipotent Artifact] Could not generate a complete auxiliary robot loadout from the enabled gear.");
    }

    private static Thing TryMakeGear(ThingDef def, Pawn robot)
    {
        if (!GenStuff.TryRandomStuffFor(def, out ThingDef stuff))
            return null;

        Thing gear = ThingMaker.MakeThing(def, stuff);
        if (!EquipmentUtility.CanEquip(gear, robot))
        {
            gear.Destroy();
            return null;
        }

        var quality = (QualityCategory)Rand.RangeInclusive((int)QualityCategory.Normal, (int)QualityCategory.Excellent);
        gear.TryGetComp<CompQuality>()?.SetQuality(quality, ArtGenerationContext.Outsider);
        return gear;
    }

    private static bool TryInstallImplant(Pawn robot)
    {
        var recipes = robot.def.AllRecipes.Where(recipe => recipe.addsHediff is { isBad: false } implant
            && implant != ArtifactDefOf.OA_SovereignImplantHediff
            && (recipe.workerClass == typeof(Recipe_InstallImplant)
                || recipe.workerClass == typeof(Recipe_InstallArtificialBodyPart))
            && !robot.health.hediffSet.HasHediff(implant));
        foreach (RecipeDef recipe in recipes.InRandomOrder())
        {
            if (recipe.Worker.GetPartsToApplyOn(robot, recipe)
                .Where(part => recipe.Worker.AvailableOnNow(robot, part)
                    && !robot.health.hediffSet.PartOrAnyAncestorHasDirectlyAddedParts(part))
                .TryRandomElement(out BodyPartRecord part))
            {
                robot.health.AddHediff(recipe.addsHediff, part);
                return true;
            }
        }
        return false;
    }

    private static bool TryAddXenogene(Pawn robot)
    {
        if (!DefDatabase<GeneDef>.AllDefsListForReading.Where(gene => !gene.abilities.NullOrEmpty()
                && (gene.prerequisite == null || robot.genes.HasActiveGene(gene.prerequisite))
                && gene.minAgeActive <= robot.ageTracker.AgeBiologicalYears
                && !gene.HasDefinedGraphicProperties && !gene.skinColorOverride.HasValue && !gene.skinColorBase.HasValue
                && gene.forcedHair == null && gene.forcedHeadTypes.NullOrEmpty() && !gene.bodyType.HasValue
                && !robot.genes.GenesListForReading.Any(existing => existing.def == gene || existing.def.ConflictsWith(gene))
                && gene.abilities.All(ability => !typeof(SovereignAbility).IsAssignableFrom(ability.abilityClass)))
            .TryRandomElement(out GeneDef selected))
            return false;

        robot.genes.AddGene(selected, xenogene: true);
        return true;
    }

    private static bool TryGrantPsylink(Pawn robot)
    {
        int level = Rand.Chance(0.75f) ? Rand.RangeInclusive(1, 3) : Rand.RangeInclusive(4, 6);
        return ArtifactPsylink.TryRaiseTo(robot, level);
    }
}
