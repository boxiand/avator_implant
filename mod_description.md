# Omnipotent Artifact

Omnipotent Artifact is a RimWorld 1.7 mod in development that adds one **Sovereign Archotech Implant** per save. The implant is designed to turn a single player-controlled colonist into an immortal, invulnerable, fully obedient powerhouse.

**Requirements:** RimWorld 1.7, Harmony, and all five DLCs: Royalty, Ideology, Biotech, Anomaly, and Odyssey. Enable them and **Omnipotent Artifact** in RimWorld's Mods menu, then try the mod on a disposable save before using it on an existing colony. To build from source on this Mac, run `dotnet build Source/OmnipotentArtifact.csproj -c Release` with the .NET 10 SDK.

The implant grants its abilities through RimWorld's standard health-effect system, which also handles Superman's timed boost. The mod uses native recruitment, Psylink, and resurrection; custom code enforces bearer-only access, uniqueness, and protections the game does not provide.

## Acquisition and installation

- **Automatic delivery:** About four real-time seconds after loading a new or existing save, an orbital drop pod delivers the implant to the player's home map and triggers a blue notification letter. If no home map is available, delivery waits until there is one.
- **One per world:** The save records the implant's unique ID and delivery status. If the implant is already present or installed, no delivery occurs. Once delivered, it is never replaced, even if the uninstalled item is lost. No other drop, trade, or item creation can produce a second copy.
- **Player-only installation:** Right-click the item with a player-controlled colonist to install it directly into their brain, like a Psylink Neuroformer. Installation is guaranteed to succeed without surgery. Once installed, the implant cannot be removed, dropped, or stolen.

## Permanent effects

| Effect | Behavior |
| --- | --- |
| **True immortality** | Installation caps the colonist's biological age at 30 years: older colonists are immediately reduced to 30, and younger colonists keep their current age. Biological aging then stops. Reverse Age can still lower their age. |
| **Absolute invincibility** | Blocks all incoming damage, death, and involuntary incapacitation, including scripted effects that bypass damage. The colonist cannot be downed, catch fire, or stagger from explosions or heavy hits. |
| **Health and environmental immunity** | Prevents diseases, infections, wounds, scars, addictions, and other harmful hediffs from being applied. Grants 100% Toxic Resistance (Biotech), 100% Vacuum Resistance (Odyssey), and temperature tolerance from −273 °C to 500 °C. |
| **Needs** | Hunger, recreation, comfort, and mood stay at 100%. Rest drains and recovers normally, so the implanted colonist still needs to sleep. |
| **Fast learner** | Grants +75 percentage points to Global Learning Factor, the same bonus as vanilla Fast Learner. The colonist keeps their existing traits. |
| **Absolute obedience** | The implanted colonist stays under player control and never betrays the colony, deserts, turns wild, or switches factions involuntarily. Mental breaks, berserk states, social fights, panic, and EMP or psycast stuns are blocked. Adult carriers ignore work refusals, including backstory restrictions, but still need normal sleep and cannot execute impossible orders. Player-directed travel and routine job requirements such as reaching a target still apply. |
| **Map preservation** | With Odyssey, the implanted colonist acts like a grav anchor only if they stay behind on the launch map. If they leave aboard the ship, normal tile destruction rules apply. |
| **Infinite psychic power** | With Royalty, grants level 6 Psylink, keeps Psyfocus at 100%, and keeps Neural Heat at zero. |
| **Hauling and caravan capacity** | Grants at least 100 kg of carrying capacity both for on-map hauling and in world-map caravans. |
| **Mechanitor support** | Grants +30 Mech Bandwidth to support controlled mechanoids when the colonist is a Mechanitor (Biotech). |

## Absolute invincibility requirements

The protection applies to the base game and all five supported DLCs, including Anomaly. From installation onward, the same pawn must stay alive and under player control. Prevent harmful effects before they take hold; reviving, respawning, or replacing the pawn afterward does not count.

- **Damage and direct effects:** Block damage from any source, direct calls that kill or down the pawn, and harmful effects that bypass damage. Prevent forced unconsciousness, paralysis, and loss of control immediately.
- **Anomaly:** Block effects such as revenant hypnosis, metalhorror implantation and emergence, forced possession, and forced transformation or replacement. The pawn cannot be killed, taken over, or incapacitated even when an entity, event, or ritual applies the effect directly rather than dealing damage.
- **Forced removal:** Prevent hostile or scripted abduction, disappearance, and permanent removal, including when an event or map cleanup would otherwise discard the pawn. Voluntary caravan travel, ship launches, and World Teleport still work.
- **Persistence:** Protection remains active after save and reload, on surface and orbital maps, and while traveling. It applies only to the implanted pawn; other pawns are still affected normally.
- **Emergency self-resurrection:** If something bypasses the death protection and leaves a recoverable corpse on an active map, revive the same pawn at that location automatically on the next game tick, without resurrection sickness or a replacement pawn. This is a last resort, not a passing result for an invincibility test. It cannot recover a pawn whose body and game record have been destroyed.
- **Harmony and other mods:** Protection applies to effects from other mods, including Harmony patches, if they go through a protected game method. Harmony itself does not add effects. No universal immunity is guaranteed against mods that bypass those methods, write game state directly, or replace or remove the protection patches. Verify compatibility with the player's actual mod list.

To verify the implementation, test ordinary damage, a direct scripted kill, Anomaly hypnosis and metalhorror effects, and forced removal. In each case, confirm the original pawn stays alive and controllable without the blocked effect taking hold. Repeat representative tests after saving and reloading, and confirm that voluntary travel still works.

## Automatic restoration

- **On installation and every half in-game day (30,000 game ticks) thereafter**, restore only the implanted colonist. The schedule carries across save/reload and continues during travel.
- **Restore health and needs:** Regrow missing limbs and organs, heal wounds and scars, clear diseases, infections, addictions, and other harmful conditions, end existing mental breaks, clear negative mood memories, and refill hunger, recreation, comfort, and mood to 100%. Leave Rest unchanged so normal sleep remains necessary.
- **Preserve beneficial changes:** Keep the implant, other beneficial implants and prosthetics, positive memories, and active buffs such as Superman. Restoration does not change the pawn's age or interrupt voluntary travel.
- **Restoration is a backup, not the defense.** Clear pre-existing conditions safely on installation, without triggering harmful removal side effects. The periodic pass can repair leftover conditions, but damage, downing, loss of control, Anomaly effects, and forced removal must still be blocked immediately rather than left for the next pass.

To verify the implementation, install on a pawn with existing injuries and a beneficial prosthetic, then confirm immediate healing without losing the prosthetic. Test the half-day interval across save/reload and travel, and verify that the scheduled pass does not clear active buffs or affect other pawns.

## Abilities and tools

Only the colonist carrying the implant can see or use these eight abilities. They do not transfer to allies, converted pawns, or drop robots. All are free to use and have no cooldown. **Create Anything** opens a selection menu rather than a targeting cursor.

World Teleport and Deploy Drop Robot reveal fog around the chosen cell after you confirm it, before the pawn arrives or the pod lands. Opening the destination map alone does not reveal fog.

1. **World Teleport:** Starts on the current local map. Click an unoccupied, standable cell to teleport there, including under constructed roofs and overhead mountain. To travel farther, click **Switch to world map** and pick a colony, enemy base, quest site, or Odyssey orbital site. The ability opens that local map so you can choose the exact cell before traveling. A passable empty surface tile opens a temporary camp map. Newly generated maps pause while you choose a cell; right-click or press Esc to cancel.
2. **Absolute Paralysis:** Downs a human, animal, or mechanoid for 60 in-game seconds without dealing damage, regardless of psychic sensitivity. Eligible targets can be captured or executed through RimWorld's normal orders. Recasting refreshes the timer. The implant bearer and creatures that cannot survive being downed are not valid targets.
3. **Convert Allegiance:** Instantly joins a hostile human, animal, or mechanoid to the player's faction, stopping hostile raid AI and active mental breaks. With Ideology, human converts adopt the colony's ideoligion. With Biotech, mechanoid converts bind to the implanted colonist if that colonist is a Mechanitor.
4. **Complete Restoration (Full Heal):** Restores missing limbs and organs, cures diseases, wounds, scars, and addictions, ends mental breaks, clears negative mood memories, and refills hunger, rest, and recreation to 100%. Can target any pawn, including the implanted colonist, other colonists, prisoners, allies, and animals. The implanted colonist's Rest is the exception: targeting them does not refill it.
5. **Reverse Age:** Rewinds a target pawn's biological age by 10 years per cast without reducing it below 18 for humans or the species' adult age for animals. Counts toward Transhumanist age-reversal demands (Ideology).
6. **Deploy Drop Robot:** Sends a temporary **Auxiliary Xenoform** to the cell you pick on the current map. Use **Switch to world map** to select another site and then choose the pod's landing cell on its local map without moving the bearer. Pods still cannot land under thick roofs. Each new robot rolls a weapon, up to three compatible pieces of apparel, and one or two strong skill specialties. It also rolls one or two different upgrades: a compatible surgical implant or bionic part, an ability-granting xenogene, or a level 1-6 Psylink (usually 1-3) with normal psycasts and starting Psyfocus. The pools include compatible definitions from enabled mods and DLCs, not abilities that must be unlocked by a separate race, resource, or class system. The Sovereign Implant and its eight abilities are never part of the loadout. The robot retains its silver-gray chassis and needs no food, rest, recreation, or mech bandwidth. Select it to see **Time remaining** beside its action buttons, including when RimHUD replaces the vanilla inspect panel. Seven in-game days after landing, it shuts down and leaves steel slag without a colonist-death mood penalty. Gear still on the robot at shutdown vanishes; gear removed earlier stays.
7. **Superman:** Empowers the implanted colonist for one in-game minute. Adds 60 melee DPS, multiplies melee damage by 5, boosts melee hit and dodge chances, increases Consciousness, and doubles Moving, Manipulation, and Sight.
8. **Create Anything:** Opens a searchable item-selection menu. Selecting an item spawns a full stack at the implanted colonist's feet or in the nearest available space. Weapons, armor, and art with a quality stat spawn at Legendary quality. The catalog lists spawnable item definitions from the base game, enabled DLCs, and loaded mods. It excludes the unique implant and special containers such as corpses and minified objects, which need an existing pawn or object to wrap.
