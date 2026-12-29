#if ARTIFACT_SMOKE_TEST
using System;
using System.Diagnostics;
using System.Linq;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI.Group;

namespace OmnipotentArtifact;

public sealed class ImplantSmokeTests : GameComponent
{
    private const string ReloadSaveName = "autostart";
    private static Pawn otherModEffectTarget;
    private static bool otherModEffectRan;
    private long started;
    private bool finished;
    private bool checkingReload;

    public ImplantSmokeTests(Game game) { }

    public override void StartedNewGame()
    {
        if (GenCommandLine.CommandLineArgPassed("artifactSmokeTest"))
            started = Stopwatch.GetTimestamp();
    }

    public override void LoadedGame()
    {
        checkingReload = GenCommandLine.CommandLineArgPassed("artifactSmokeReload");
        if (checkingReload)
            started = Stopwatch.GetTimestamp();
    }

    public override void GameComponentUpdate()
    {
        if (started == 0 || finished)
            return;

        if (checkingReload)
        {
            finished = true;
            try
            {
                TestReload();
                Console.WriteLine("ARTIFACT_SMOKE_PASS: implant protections, emergency resurrection, and bearer-only abilities across save/reload");
                Environment.Exit(0);
            }
            catch (Exception error)
            {
                Fail(error);
            }
            return;
        }

        Thing item = Find.Maps.Where(map => map.IsPlayerHome)
            .SelectMany(map => map.listerThings.ThingsOfDef(ArtifactDefOf.OA_SovereignImplant))
            .SingleOrDefault();
        if (item == null && Stopwatch.GetElapsedTime(started).TotalSeconds < 25)
            return;

        finished = true;
        try
        {
            Require(item != null, "Delivery did not produce exactly one implant.");
            Run(item);
            GameDataSaveLoader.SaveGame(ReloadSaveName);
            Console.WriteLine("ARTIFACT_SMOKE_FRESH_PASS: implant protections, emergency resurrection, and all eight abilities");
            Environment.Exit(0);
        }
        catch (Exception error)
        {
            Fail(error);
        }
    }

    private static void Fail(Exception error)
    {
        Console.Error.WriteLine($"ARTIFACT_SMOKE_FAIL: {error}");
        Environment.Exit(1);
    }

    private static void Run(Thing item)
    {
        Pawn pawn = item.Map.mapPawns.FreeColonistsSpawned.First();
        Pawn other = item.Map.mapPawns.FreeColonistsSpawned.First(candidate => candidate != pawn);
        Pawn_HealthTracker health = pawn.health;
        float originalLearning = pawn.GetStatValue(StatDefOf.GlobalLearningFactor);
        pawn.ageTracker.AgeBiologicalTicks = 60L * GenDate.TicksPerYear;
        BackstoryDef restrictiveBackstory = DefDatabase<BackstoryDef>.AllDefsListForReading.First(story => story.DisabledWorkTypes.Any());
        pawn.story.Childhood = restrictiveBackstory;
        pawn.Notify_DisabledWorkTypesChanged();
        WorkTypeDef refusedWork = restrictiveBackstory.DisabledWorkTypes.First();
        Require(pawn.WorkTypeIsDisabled(refusedWork), "Test backstory did not disable work before installation.");
        pawn.needs.rest.CurLevel = 0.42f;
        HediffDef flu = DefDatabase<HediffDef>.GetNamed("Flu");
        health.AddHediff(flu, health.hediffSet.GetBrain());

        var effect = item.TryGetComp<CompInstallSovereignImplant>();
        Require(effect.CanBeUsedBy(pawn).Accepted, "Player colonist cannot use the delivered implant.");
        effect.DoEffect(pawn);
        Require(item.Destroyed && SovereignImplantState.Protects(pawn), "Installation did not consume the item and bind to the pawn.");
        Require(pawn.abilities.AllAbilitiesForReading.Count(ability => ability is SovereignAbility) == 8,
            "Installation did not grant exactly eight Sovereign abilities.");
        Require(!health.hediffSet.HasHediff(flu), "Installation did not clear pre-existing illness.");
        Require(pawn.ageTracker.AgeBiologicalTicks == 30L * GenDate.TicksPerYear, "Installation did not enforce the age cap.");
        pawn.ageTracker.AgeTickInterval(600);
        Require(pawn.ageTracker.AgeBiologicalTicks == 30L * GenDate.TicksPerYear, "Age advanced after installation.");
        Require(Math.Abs(pawn.needs.rest.CurLevel - 0.42f) < 0.001f, "Installation filled Rest.");
        pawn.needs.rest.CurLevel = 0.36f;
        pawn.needs.food.CurLevel = 0.25f;
        Require(Math.Abs(pawn.needs.rest.CurLevel - 0.36f) < 0.001f, "The implant locked Rest.");
        Require(pawn.needs.food.CurLevelPercentage == 1f, "The implant failed to lock Hunger.");
        Require(Math.Abs(pawn.GetStatValue(StatDefOf.GlobalLearningFactor) - originalLearning - 0.75f) < 0.001f,
            "Learning factor did not increase by 0.75.");
        Require(MassUtility.Capacity(pawn) >= 100f, "Caravan capacity is under 100 kg.");
        Require(!pawn.WorkTypeIsDisabled(refusedWork), "The pawn still refused work because of a backstory.");
        Require(pawn.GetPsylinkLevel() == 6, $"The bearer gained Psylink level {pawn.GetPsylinkLevel()} instead of six.");
        pawn.psychicEntropy.OffsetPsyfocusDirectly(-0.25f);
        Require(pawn.psychicEntropy.CurrentPsyfocus == 1f, "The bearer lost Psyfocus on direct drain.");
        Require(pawn.psychicEntropy.TryAddEntropy(20f) && pawn.psychicEntropy.EntropyValue == 0f,
            "The bearer gained Neural Heat.");
        Require(pawn.GetStatValue(StatDefOf.VacuumResistance) >= 1f,
            "The implant did not grant full vacuum resistance.");

        var hit = new DamageInfo(DamageDefOf.Blunt, 20f, hitPart: health.hediffSet.GetBrain());
        Require(pawn.TakeDamage(hit).totalDamageDealt == 0f, "Damage penetrated the implant.");
        Require(other.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 10f)).totalDamageDealt > 0f, "Damage to an unprotected colonist was blocked.");
        pawn.Kill(null);
        Require(!pawn.Dead && !pawn.Downed && pawn.IsColonistPlayerControlled, "A direct kill bypassed protection.");
        pawn.SetFaction(Faction.OfEntities);
        pawn.guest.SetGuestStatus(Faction.OfEntities, GuestStatus.Prisoner);
        Faction.OfEntities.kidnapped.Kidnap(pawn, null);
        Require(!pawn.mindState.mentalStateHandler.TryStartMentalState(MentalStateDefOf.Berserk, forced: true),
            "A forced mental state bypassed protection.");
        Require(pawn.Faction == Faction.OfPlayer && pawn.IsColonistPlayerControlled && pawn.Spawned && !pawn.IsPrisoner,
            "The pawn changed faction or lost player control.");

        health.AddHediff(HediffDefOf.RevenantHypnosis);
        MetalhorrorUtility.Infect(pawn);
        Require(!health.hediffSet.HasHediff(HediffDefOf.RevenantHypnosis) && !MetalhorrorUtility.IsInfected(pawn),
            "Anomaly hypnosis or metalhorror implantation penetrated protection.");

        TestOtherHarmonyPatch(pawn, other);

        SovereignImplantState.Current.GameComponentTick();
        var kill = AccessTools.Method(typeof(Pawn), nameof(Pawn.Kill));
        new Harmony("box10199.omnipotentartifact").Unpatch(kill, HarmonyPatchType.Prefix, "box10199.omnipotentartifact");
        pawn.Kill(null);
        Require(pawn.Dead && pawn.Corpse != null, "Failed to arrange a recoverable corpse for the emergency test.");
        SovereignImplantState.Current.GameComponentTick();
        Require(!pawn.Dead && pawn.Spawned && SovereignImplantState.Protects(pawn), "Emergency resurrection did not revive the same protected pawn.");
        Require(Math.Abs(pawn.needs.rest.CurLevel - 0.36f) < 0.001f, "Revival filled Rest.");

        TestGravshipLaunch(pawn);
        TestAbilities(pawn, other);
    }

    private static void TestGravshipLaunch(Pawn bearer)
    {
        Map map = bearer.Map;
        IntVec3 originalPosition = bearer.Position;
        WorldComponent_GravshipController controller = Find.GravshipController;
        var hasAnchor = AccessTools.FieldRefAccess<WorldComponent_GravshipController, bool>("mapHasGravAnchor");
        var separateShip = AccessTools.Method(typeof(WorldComponent_GravshipController), "RemoveGravshipFromMap");
        var resetCutscene = AccessTools.Method(typeof(WorldComponent_GravshipController), "ResetCutscene");
        var capture = AccessTools.Method(typeof(GravshipCapturer), nameof(GravshipCapturer.BeginGravshipRender));
        var smoke = new Harmony("box10199.omnipotentartifact.smoke.gravship");
        smoke.Patch(capture, prefix: new HarmonyMethod(typeof(ImplantSmokeTests), nameof(SkipGravshipRender)));
        try
        {
            Require(!map.listerThings.AnyThingWithDef(ThingDefOf.GravAnchor), "The launch fixture already has a grav anchor.");
            foreach (bool aboard in new[] { true, false })
            {
                Require(CellFinder.TryFindRandomCell(map, center => center.InBounds(map, 6)
                    && CellRect.CenteredOn(center, 5).Cells.All(cell => cell.Standable(map)
                        && cell.GetEdifice(map) == null && cell.GetFirstPawn(map) == null && !cell.Roofed(map)),
                    out IntVec3 center), "No clear area for a test gravship.");
                foreach (IntVec3 cell in CellRect.CenteredOn(center, 4))
                    map.terrainGrid.SetFoundation(cell, TerrainDefOf.Substructure);
                var engine = (Building_GravEngine)GenSpawn.Spawn(ThingDefOf.GravEngine, center, map);
                GenSpawn.Spawn(ThingDefOf.PilotConsole, center + IntVec3.East * 3, map);
                bearer.Position = center + IntVec3.North * (aboard ? 3 : 5);

                controller.InitiateTakeoff(engine, map.Tile);
                var ship = (Gravship)separateShip.Invoke(controller, new object[] { engine });
                Require(ship.ContainsPawn(bearer) == aboard, "RimWorld did not separate the test ship as arranged.");
                Require(hasAnchor(controller) == !aboard, aboard
                    ? "The launch tile would be preserved even though the implant bearer left aboard the ship."
                    : "The launch tile would be destroyed even though the implant bearer stayed on the ground.");

                if (aboard)
                    GenSpawn.Spawn(bearer, originalPosition, map);
                else
                    bearer.Position = originalPosition;
                Current.Game.Gravship = null;
            }
        }
        finally
        {
            resetCutscene.Invoke(controller, null);
            smoke.Unpatch(capture, HarmonyPatchType.Prefix, smoke.Id);
        }
    }

    private static bool SkipGravshipRender() => false;

    private static void TestAbilities(Pawn pawn, Pawn other)
    {
        Ability Get(string name) => pawn.abilities.GetAbility(DefDatabase<AbilityDef>.GetNamed("OA_" + name));
        Ability catalog = Get("CreateAnything");
        Require(catalog.GetGizmos().OfType<Command_ArtifactCatalog>().Any(), "Create Anything does not have a menu command.");
        catalog.GetGizmos().OfType<Command_ArtifactCatalog>().Single().ProcessInput(null);
        ArtifactCatalog window = Find.WindowStack.WindowOfType<ArtifactCatalog>();
        Require(window != null, "Create Anything did not open a selection window.");
        window.Close(doCloseSound: false);

        Map map = pawn.Map;
        ThingDef steel = ThingDefOf.Steel;
        int before = map.listerThings.ThingsOfDef(steel).Sum(thing => thing.stackCount);
        Require(ArtifactCatalog.TrySpawn(pawn, steel)
            && map.listerThings.ThingsOfDef(steel).Sum(thing => thing.stackCount) == before + steel.stackLimit,
            "Create Anything did not place a full stack.");
        ThingDef rifle = DefDatabase<ThingDef>.GetNamed("Gun_BoltActionRifle");
        Require(ArtifactCatalog.TrySpawn(pawn, rifle) && map.listerThings.ThingsOfDef(rifle)
            .Any(thing => thing.TryGetComp<CompQuality>().Quality == QualityCategory.Legendary),
            "A catalog weapon did not spawn with Legendary quality.");
        Require(!ArtifactCatalog.IsCatalogItem(ArtifactDefOf.OA_SovereignImplant), "The catalog included the unique implant.");

        Ability paralysis = Get("AbsoluteStun");
        other.abilities ??= new Pawn_AbilityTracker(other);
        Require(other.abilities.GetAbility(paralysis.def) == null && !ArtifactCatalog.CanCreate(other),
            "An unimplanted colonist received an implant ability.");
        other.abilities.GainAbility(paralysis.def);
        Ability unauthorized = other.abilities.GetAbility(paralysis.def);
        Require(!unauthorized.CanCast && !unauthorized.GetGizmos().Any()
            && !unauthorized.Activate(other, LocalTargetInfo.Invalid), "A debug-granted ability was usable without the implant.");
        other.abilities.RemoveAbility(paralysis.def);
        TestParalysis(paralysis, other);

        other.needs.rest.CurLevel = 0.25f;
        Ability heal = Get("CompleteRestoration");
        Require(heal.Activate(other, LocalTargetInfo.Invalid) && other.needs.rest.CurLevelPercentage == 1f,
            "Complete Restoration did not refill the target's Rest.");
        Require(heal.Activate(pawn, LocalTargetInfo.Invalid) && Math.Abs(pawn.needs.rest.CurLevel - 0.36f) < 0.001f,
            "Complete Restoration did not preserve the bearer's normal Rest.");
        other.ageTracker.AgeBiologicalTicks = 25L * GenDate.TicksPerYear;
        Require(Get("ReverseAge").Activate(other, LocalTargetInfo.Invalid)
            && other.ageTracker.AgeBiologicalTicks == 18L * GenDate.TicksPerYear, "Reverse Age did not clamp to adulthood.");

        float baseDps = pawn.GetStatValue(StatDefOf.MeleeDPS);
        Ability superman = Get("Superman");
        Require(superman.Activate(pawn, LocalTargetInfo.Invalid)
            && pawn.health.hediffSet.HasHediff(ArtifactDefOf.OA_SupermanBoost)
            && pawn.GetStatValue(StatDefOf.MeleeDPS) >= baseDps * 5f + 59.9f, "Superman did not apply the melee boost.");
        Hediff GetBoost() => pawn.health.hediffSet.GetFirstHediffOfDef(ArtifactDefOf.OA_SupermanBoost);
        Require(GetBoost().TryGetComp<HediffComp_Disappears>().ticksToDisappear == 3600,
            "Superman did not last one in-game minute.");
        for (int i = 0; i < 150; i++)
            Find.TickManager.DoSingleTick();
        Require(pawn.psychicEntropy.CurrentPsyfocus == 1f, "The bearer's Psyfocus decayed during normal game ticks.");
        Require(GetBoost().TryGetComp<HediffComp_Disappears>().ticksToDisappear < 3600
            && superman.Activate(pawn, LocalTargetInfo.Invalid)
            && GetBoost().TryGetComp<HediffComp_Disappears>().ticksToDisappear == 3600
            && pawn.health.hediffSet.hediffs.Count(hediff => hediff.def == ArtifactDefOf.OA_SupermanBoost) == 1,
            "Recasting Superman did not refresh the full minute without stacking.");
        Faction enemy = Find.FactionManager.AllFactionsListForReading.First(faction => faction.def.humanlikeFaction
            && faction.HostileTo(Faction.OfPlayer));
        other.SetFaction(enemy);
        LordMaker.MakeNewLord(enemy, new LordJob_AssaultColony(enemy), map, new[] { other });
        Require(other.HostileTo(Faction.OfPlayer), "The test target was not hostile before conversion.");
        Require(Get("ConvertAllegiance").Activate(other, LocalTargetInfo.Invalid)
            && other.Faction == Faction.OfPlayer && other.GetLord() == null
            && other.Ideo == Faction.OfPlayer.ideos.PrimaryIdeo,
            "Convert Allegiance did not recruit the target, remove its raid AI, and align its Ideoligion.");

        var drop = (DeployDropRobotAbility)Get("DeployDropRobot");
        Require(CellFinder.TryFindRandomCell(map, candidate => drop.CanApplyOn(candidate), out IntVec3 cell),
            "The home map has no valid drop cell.");
        Require(drop.Activate(cell, LocalTargetInfo.Invalid), "Deploy Drop Robot could not be cast.");
        Pawn robot = null;
        for (int i = 0; i < 250 && robot == null; i++)
        {
            Find.TickManager.DoSingleTick();
            robot = map.mapPawns.AllPawnsSpawned.FirstOrDefault(DropRobotService.IsRobot);
        }
        Require(robot != null && robot.Faction == Faction.OfPlayer && robot.equipment.Primary != null
            && robot.apparel.WornApparel.Count > 0, "A geared auxiliary did not arrive by drop pod.");
        Require(robot.genes.Xenotype.defName == "OA_AuxiliaryXenoform"
            && robot.genes.HasActiveGene(DefDatabase<GeneDef>.GetNamed("Skin_LightGray"))
            && robot.genes.HasActiveGene(DefDatabase<GeneDef>.GetNamed("Eyes_Gray"))
            && robot.story.hairDef == HairDefOf.Bald && robot.style.beardDef == BeardDefOf.NoBeard,
            "The deployed auxiliary does not have its intended xenoform appearance.");
        robot.needs.rest.CurLevel = 0.25f;
        Require(robot.needs.rest.CurLevelPercentage == 1f && !ArtifactCatalog.CanCreate(robot),
            "The auxiliary's needs or ability permissions are incorrect.");
        Require(robot.equipment.TryDropEquipment(robot.equipment.Primary, out ThingWithComps removedGear, robot.Position)
            && removedGear?.Spawned == true, "The auxiliary's original gear could not be removed.");
        var replacement = (ThingWithComps)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("Gun_Revolver"));
        robot.equipment.AddEquipment(replacement);
        int slag = map.listerThings.ThingsOfDef(ThingDefOf.ChunkSlagSteel).Count;
        DropRobotService service = Current.Game.GetComponent<DropRobotService>();
        service.GameComponentTick();
        int now = Find.TickManager.TicksGame;
        int? remaining = service.GetRemainingTicks(robot);
        Require(remaining >= 7 * GenDate.TicksPerDay - 1, "The auxiliary did not start with seven days of service.");
        int retirement = now + remaining.Value;
        try
        {
            Find.TickManager.DebugSetTicksGame(retirement - GenDate.TicksPerHour);
            string oneHour = GenDate.TicksPerHour.ToStringTicksToPeriod(allowSeconds: true, allowYears: false);
            string expectedLine = "OA_RobotServiceRemaining".Translate(oneHour);
            Require(robot.GetInspectString().Contains(expectedLine) && !pawn.GetInspectString().Contains(expectedLine),
                "The selection inspector did not show the remaining service time only on the robot.");
            RobotServiceCountdown countdown = robot.GetGizmos().OfType<RobotServiceCountdown>().SingleOrDefault();
            Require(countdown?.Label == expectedLine && !pawn.GetGizmos().OfType<RobotServiceCountdown>().Any(),
                "The selection bar did not show the remaining service time only on the robot.");
            Find.TickManager.DebugSetTicksGame(retirement - 1);
            service.GameComponentTick();
            Require(!robot.Destroyed && countdown.Label != expectedLine,
                "The selection countdown did not update or the robot shut down before its timer expired.");
            Find.TickManager.DebugSetTicksGame(retirement);
            service.GameComponentTick();
        }
        finally
        {
            Find.TickManager.DebugSetTicksGame(now);
        }
        Require(robot.Destroyed && !robot.Dead && map.listerThings.ThingsOfDef(ThingDefOf.ChunkSlagSteel).Count == slag + 1,
            "The auxiliary did not shut down cleanly or leave slag.");
        Require(removedGear.Spawned && !removedGear.Destroyed && replacement.Destroyed,
            "Retirement did not preserve dropped gear and destroy replacement gear still on the robot.");
        TestRobotLoadouts(service, map, cell);

        TestMapDestinations(pawn, other, (WorldTeleportAbility)Get("WorldTeleport"), drop);
    }

    private static void TestParalysis(Ability ability, Pawn target)
    {
        HediffDef paralysis = ArtifactDefOf.OA_AbsoluteParalysis;
        var effect = ability.EffectComps.OfType<AbsoluteParalysisEffect>().Single();
        Require(!effect.Valid(new LocalTargetInfo(ability.pawn)), "The bearer was eligible for paralysis.");

        int injuries = target.health.hediffSet.hediffs.Count(hediff => hediff is Hediff_Injury);
        Require(ability.Activate(target, LocalTargetInfo.Invalid) && target.Downed && !target.Dead
            && !target.health.CanCrawl && !target.stances.stunner.Stunned
            && target.health.hediffSet.hediffs.Count(hediff => hediff is Hediff_Injury) == injuries,
            "Absolute Paralysis did not safely down and immobilize the target.");

        target.health.HealthTick();
        Require(ability.Activate(target, LocalTargetInfo.Invalid)
            && target.health.hediffSet.hediffs.Count(hediff => hediff.def == paralysis) == 1,
            "Recasting Absolute Paralysis stacked health effects.");
        for (int i = 0; i < 3599; i++)
            target.health.HealthTick();
        Require(target.Downed && target.health.hediffSet.HasHediff(paralysis),
            "Absolute Paralysis expired before 60 seconds after recasting.");
        target.health.HealthTick();
        Require(!target.Downed && !target.Dead && !target.health.hediffSet.HasHediff(paralysis),
            "The target did not recover when the 60-second paralysis expired.");

        Map map = target.Map;
        foreach (var (kind, faction) in new[] { ("Hare", (Faction)null), ("Mech_Militor", Faction.OfMechanoids) })
        {
            Pawn extra = PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed(kind), faction);
            GenSpawn.Spawn(extra, CellFinder.RandomClosewalkCellNear(target.Position, map, 10), map);
            try
            {
                Require(ability.verb.ValidateTarget(new LocalTargetInfo(extra), showMessages: false)
                    && ability.Activate(extra, LocalTargetInfo.Invalid) && extra.Downed && !extra.Dead,
                    $"Absolute Paralysis did not safely down the {kind} target.");
            }
            finally
            {
                extra.Destroy();
            }
        }
    }

    private static void TestMapDestinations(Pawn pawn, Pawn other, WorldTeleportAbility teleport, DeployDropRobotAbility drop)
    {
        Map map = pawn.Map;
        foreach (ArtifactMapAbility ability in new ArtifactMapAbility[] { teleport, drop })
        {
            CameraJumper.TryShowWorld();
            ability.GetGizmos().OfType<Command_ArtifactMap>().Single().ProcessInput(null);
            Require(Find.CurrentMap == map && WorldRendererUtility.DrawingMap && Find.Targeter.IsTargeting,
                $"{ability.def.label} did not start by picking a cell on the current map.");
            ability.BeginWorldTargeting();
            Require(WorldRendererUtility.WorldSelected && Find.WorldTargeter.IsTargeting && !Find.Targeter.IsTargeting,
                $"{ability.def.label} did not switch from local to world targeting.");
            IntVec3 origin = pawn.Position;
            Require(ability.Activate(new GlobalTargetInfo(map.Parent)) && WorldRendererUtility.DrawingMap
                && Find.CurrentMap == map && Find.Targeter.IsTargeting && pawn.Position == origin,
                $"{ability.def.label} did not reopen the loaded map for cell selection without moving the bearer.");
            Find.WorldTargeter.StopTargeting();
            Find.Targeter.StopTargeting();
        }

        Require(!teleport.Activate(other.Position, LocalTargetInfo.Invalid), "Teleport accepted an occupied cell.");
        foreach (RoofDef roof in new[] { RoofDefOf.RoofConstructed, RoofDefOf.RoofRockThick })
        {
            IntVec3 covered = map.AllCells.First(cell => cell.Standable(map) && cell.GetFirstPawn(map) == null);
            RoofDef originalRoof = covered.GetRoof(map);
            try
            {
                map.roofGrid.SetRoof(covered, roof);
                map.fogGrid.Refog(CellRect.SingleCell(covered));
                if (roof.isThickRoof)
                    Require(!drop.Activate(covered, LocalTargetInfo.Invalid) && covered.Fogged(map),
                        "A rejected drop under overhead mountain revealed fog.");
                Require(teleport.Activate(covered, LocalTargetInfo.Invalid) && pawn.Map == map && pawn.Position == covered
                    && !covered.Fogged(map), $"Teleport did not land on and reveal the exact cell under {roof.label}.");
            }
            finally
            {
                map.roofGrid.SetRoof(covered, originalRoof);
            }
        }

        PlanetTile freeTile = Enumerable.Range(0, Find.WorldGrid.TilesCount)
            .Select(index => new PlanetTile(index, map.Tile.Layer))
            .First(tile => Find.WorldObjects.MapParentAt(tile) == null && teleport.CanApplyOn(new GlobalTargetInfo(tile)));
        Require(!drop.CanApplyOn(new GlobalTargetInfo(freeTile)), "Deployment offered to create a camp on an empty tile.");
        // Run the generation callback directly: headless mode cannot draw the long event's loading dialog.
        teleport.GenerateAndPickCell(new GlobalTargetInfo(freeTile));
        Map camp = Find.CurrentMap;
        Require(camp?.Tile == freeTile && camp.Parent is Camp && pawn.Map == map
            && Find.Targeter.IsTargeting && Find.TickManager.Paused,
            "World Teleport did not open and retain the generated camp while waiting for a cell.");

        Require(CellFinder.TryFindRandomCell(camp, cell => !cell.Roofed(camp) && cell.GetThingList(camp).Count == 0
            && DropCellFinder.IsGoodDropSpot(cell, camp, allowFogged: true, canRoofPunch: true), out IntVec3 landing),
            "The camp has no open cell for the remote pod test.");
        IntVec3 distantCell = camp.AllCells.First(cell => cell.Standable(camp) && cell.DistanceToSquared(landing) > 400f);
        camp.fogGrid.Refog(CellRect.SingleCell(landing));
        camp.fogGrid.Refog(CellRect.SingleCell(distantCell));
        Require(drop.Activate(new GlobalTargetInfo(camp.Parent)) && Find.Targeter.IsTargeting && landing.Fogged(camp),
            "Drop Robot did not open the remote map for cell selection without revealing its fog.");
        Require(drop.TryUseCell(camp, landing), "Drop Robot rejected an open cell on a remote map.");
        Require(!landing.Fogged(camp) && distantCell.Fogged(camp)
            && !camp.mapPawns.AllPawnsSpawned.Any(DropRobotService.IsRobot),
            "Drop Robot did not clear just the landing area's fog before the robot arrived.");
        Find.Targeter.StopTargeting();
        Pawn deployed = null;
        for (int i = 0; i < 250 && deployed == null; i++)
        {
            Find.TickManager.DoSingleTick();
            deployed = camp.mapPawns.AllPawnsSpawned.FirstOrDefault(DropRobotService.IsRobot);
        }
        Require(deployed != null && deployed.Position == landing && pawn.Map == map && Find.Maps.Contains(camp),
            "The pod did not land on the chosen remote cell without moving the bearer.");

        Require(teleport.Activate(new GlobalTargetInfo(camp.Parent)) && Find.Targeter.IsTargeting,
            "Teleport did not return to picking a cell on the camp map.");
        IntVec3 arrival = CellFinder.RandomClosewalkCellNear(landing, camp, 10,
            cell => cell != landing && cell.GetFirstPawn(camp) == null);
        Require(teleport.TryUseCell(camp, arrival) && pawn.Map == camp && pawn.Position == arrival,
            "Teleport did not move the bearer to the exact chosen cell in the camp.");
        Find.Targeter.StopTargeting();
        DropRobotService.Retire(deployed);
    }

    private static bool HasXenogenePower(Pawn robot) => robot.genes.Xenogenes.Any(gene => gene.Active
        && !gene.def.abilities.NullOrEmpty()
        && gene.def.abilities.Any(ability => robot.abilities.GetAbility(ability, includeTemporary: true) != null));

    private static void TestRobotLoadouts(DropRobotService service, Map map, IntVec3 center)
    {
        Pawn[] robots;
        Rand.PushState(251226);
        try
        {
            robots = GenRadial.RadialCellsAround(center, 12f, true)
                .Where(cell => cell.InBounds(map) && cell.Standable(map) && cell.GetRoof(map)?.isThickRoof != true)
                .Take(16).Select(cell => service.Deploy(map, cell)).ToArray();
        }
        finally
        {
            Rand.PopState();
        }

        for (int i = 0; i < 250 && robots.Any(robot => !robot.Spawned); i++)
            Find.TickManager.DoSingleTick();
        Require(robots.Length == 16 && robots.All(robot => robot.Spawned && !robot.Downed),
            "The randomized auxiliaries did not all land in working condition.");

        bool hasImplant = false;
        bool hasXenogene = false;
        bool hasPsylink = false;
        foreach (Pawn robot in robots)
        {
            bool implant = robot.health.hediffSet.hediffs.Any(hediff => hediff is Hediff_Implant && !hediff.def.isBad);
            bool xenogene = HasXenogenePower(robot);
            bool psylink = robot.GetPsylinkLevel() > 0;
            int upgrades = (implant ? 1 : 0) + (xenogene ? 1 : 0) + (psylink ? 1 : 0);
            Require(upgrades is 1 or 2 && !robot.health.hediffSet.HasHediff(ArtifactDefOf.OA_SovereignImplantHediff)
                && robot.abilities.AllAbilitiesForReading.All(ability => ability is not SovereignAbility),
                "A randomized auxiliary had the wrong number or kind of upgrades.");
            Require(robot.skills.skills.Any(skill => !skill.TotallyDisabled && skill.Level >= 8 && skill.passion != Passion.None)
                && robot.equipment.Primary != null && robot.apparel.WornApparel.Count is >= 1 and <= 3,
                "A randomized auxiliary is missing its gear or skill specialty.");
            Require(!psylink || (robot.GetPsylinkLevel() <= 6 && robot.psychicEntropy.CurrentPsyfocus > 0.95f
                && robot.abilities.AllAbilitiesForReading.Any(ability => ability is Psycast)),
                "An auxiliary Psylink did not grant usable starting psycasts and Psyfocus.");
            hasImplant |= implant;
            hasXenogene |= xenogene;
            hasPsylink |= psylink;
        }

        Require(hasImplant && hasXenogene && hasPsylink && robots.Select(robot => robot.equipment.Primary.def).Distinct().Count() > 3,
            "The sampled loadouts did not cover all upgrade types and a broader range of weapons.");
        Require(robots.Any(robot => robot.GetPsylinkLevel() > 1),
            "All sampled auxiliary Psylinks were stuck at level one.");
        Pawn keepForReload = robots.First(HasXenogenePower);
        foreach (Pawn robot in robots.Where(robot => robot != keepForReload))
            DropRobotService.Retire(robot);
    }

    private static void TestReload()
    {
        Pawn bearer = Find.Maps.SelectMany(map => map.mapPawns.FreeColonistsSpawned)
            .Single(SovereignImplantState.Protects);
        AbilityDef create = DefDatabase<AbilityDef>.GetNamed("OA_CreateAnything");
        AbilityDef teleport = DefDatabase<AbilityDef>.GetNamed("OA_WorldTeleport");
        Require(bearer.Map.Parent is Camp && bearer.abilities.GetAbility(teleport) is WorldTeleportAbility
            && bearer.abilities.GetAbility(ArtifactDefOf.OA_DeployDropRobot) is DeployDropRobotAbility
            && bearer.abilities.GetAbility(create)?.GetGizmos().OfType<Command_ArtifactCatalog>().Any() == true,
            "Reload did not preserve the bearer, destination, and custom abilities.");
        Require(bearer.abilities.AllAbilitiesForReading.Count(ability => ability is SovereignAbility) == 8
            && !Find.Maps.Any(map => map.listerThings.AnyThingWithDef(ArtifactDefOf.OA_SovereignImplant)),
            "Reload duplicated or lost implant abilities or items.");
        Require(bearer.GetPsylinkLevel() == 6, "Reload did not initialize the bearer's full Psylink.");
        Pawn robot = Find.Maps.SelectMany(map => map.mapPawns.FreeColonistsSpawned).Single(DropRobotService.IsRobot);
        Require(HasXenogenePower(robot) && robot.equipment.Primary != null
            && Current.Game.GetComponent<DropRobotService>().GetRemainingTicks(robot) > 0
            && robot.GetGizmos().OfType<RobotServiceCountdown>().Any(),
            "Reload did not retain the auxiliary's power, gear, and service timer.");
    }

    private static void TestOtherHarmonyPatch(Pawn bearer, Pawn other)
    {
        var externalMod = new Harmony("box10199.omnipotentartifact.smoke.external");
        var target = AccessTools.Method(typeof(Thing), nameof(Thing.TakeDamage));
        otherModEffectTarget = bearer;
        otherModEffectRan = false;
        externalMod.Patch(target, postfix: new HarmonyMethod(typeof(ImplantSmokeTests), nameof(ApplyOtherModEffect)));
        try
        {
            other.TakeDamage(new DamageInfo(DamageDefOf.Blunt, 1f));
            Require(otherModEffectRan, "The separate Harmony postfix did not run.");
            Require(!bearer.health.hediffSet.HasHediff(HediffDefOf.RevenantHypnosis) && bearer.Faction == Faction.OfPlayer,
                "Effects from a separate Harmony patch bypassed the protected game methods.");
        }
        finally
        {
            externalMod.Unpatch(target, HarmonyPatchType.Postfix, externalMod.Id);
            otherModEffectTarget = null;
        }
    }

    private static void ApplyOtherModEffect()
    {
        otherModEffectRan = true;
        otherModEffectTarget.health.AddHediff(HediffDefOf.RevenantHypnosis);
        otherModEffectTarget.SetFaction(Faction.OfEntities);
    }

    private static void Require(bool passed, string message)
    {
        if (!passed)
            throw new InvalidOperationException(message);
    }
}
#endif
