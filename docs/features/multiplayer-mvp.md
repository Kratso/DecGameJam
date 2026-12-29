# Humanos vs Palomas multiplayer MVP

**Build one complete three-minute match in El mercado.** A human buys a newspaper, posts a letter and feeds the birds while a wind-up pigeon tries to pick them out of a crowd. The test of the game is whether the pigeon attacks because of a choice the human made.

![The main crossing in the fitted square](mercado/sol/market.jpg)

*The [production market](market-integration.md) uses Sol de azulejo, the painted cast and the live motion library. The earlier market illustrations below document the planning stage.*

**Build first.** Put one friend in the newsstand queue among neighbours. The other watches from a perch and dives into the line. Resolve the first contact once, show the result and draw again. Only the human should know whether buying the paper counted.

**Ship when** friends can join from separate Windows PCs, play both sides without coaching, agree on what happened and rematch without restarting. Keep solo exploration available.

[Issue #37](https://github.com/Kratso/DecGameJam/issues/37) · [Game design](palomas.md) · [Source baseline aa60105](https://github.com/Kratso/DecGameJam/tree/aa601057580ab0bdfee456f4e82e7252f0b0a21e)

**Team checklists** · [UI, modelling and animation](#ui-modelling-and-animation-checklist) · [Mechanics and gameplay](#mechanics-and-gameplay-checklist)

**Jump to** [work split](#workstream-ownership) · [scope](#scope-and-priorities) · [round walkthrough](#one-round-in-el-mercado) · [multiplayer](#online-authority-and-privacy) · [models](#environment-and-props) · [animation](#animation-and-contact-timing) · [sound](#sound-asset-list) · [work estimates](#production-order-and-effort) · [handoffs](#integration-handoffs) · [tests](#automated-checks) · [release](#release-decision)

## Scope and priorities

The MVP is a private Windows x64 playtest for **2 to 12 Steam friends including the host**. Start balance work with **one pigeon, four humans, 36 to 46 neighbours and a shared limit of four innocent deaths**. Two players are enough to exercise the loop. Five are a better test of deception.

### What gets into the build

| Priority | Deliverable | How to recognise it |
| --- | --- | --- |
| First playable | Two players, one kiosk, a small shared crowd, one private task, one lethal dive, a clock, all outcomes and a second draw. | Both screens agree on the person at the counter and the first body hit. A missed dive gives the human time to escape. |
| Required for MVP | All five errands, three per human, population turnover, zoom, shared suspicion marks, dynamic cover, three clothes racks, penalties, private feedback, proximity chat and results. | A human can pass as a neighbour before and after a pursuit. The pigeon can win by watching, and can lose by guessing. |
| Required for handoff | Clear controls and warnings, one coherent wooden market, a tested friend invitation, stable rematches, versioned build, credits, known limits and repeatable tests. | A fresh group can install, host, resolve a round, explain the result and recover from a disconnect. |
| Later | La rotonda and Las gemelas online, map voting, buses, fountain errands, first-person modes, extra cosmetics, perks, currencies and special roles. | Keep these out of the acceptance run. The existing comparison scenes stay intact. |

### Product decisions to confirm

Keep third-person cameras, keyboard and mouse, friends-only hosting and cancellation on departure. Defer mid-round joins, dedicated servers, matchmaking, host migration, ranked progression and a public store launch. Use English instructions and retain the four Spanish place names on signs and in prompts.

The [base design](palomas.md) supplies the rules and trial numbers. **Proposed** decisions here resolve gaps such as exact event order, the eliminated view, timing thresholds and resource estimates. Test them before treating them as commitments. Preserve the distinction between an internal two-player slice and the complete MVP when cutting scope.

## Workstream ownership

Organise the work around two groups. The phase tables shorten **UI + modelling and animation** to **UI** and **Mechanics and gameplay** to **Gameplay**. Each group can have one or more contributors. The audio and networking assignments below are proposed so those tasks have clear owners.

| Area | UI + modelling and animation | Mechanics and gameplay |
| --- | --- | --- |
| First task | Create two matching looks in the kiosk scene, the paper handoff, a private task row, dive warning and simple result panel. Use mocked events while the host work is underway. | Make the host own one crowd. Allow one guest to join an NPC line. Register one pickup, one hit, one result and a clean second round. |
| Characters and level | Own meshes, rigs, painted materials, clothing combinations, animation controllers, visible props, stall motion, readable signs and lighting. | Own collision queries, motor state, navigation, queue slots, interaction anchors, outfit eligibility and the tick when each roof changes. |
| Match and interface | Own screens, keyboard focus, icons, player prompts, HUD binding, accessibility, camera feel, marks and effects. | Own Steam admission, input permissions, assignments, task credit, marks and sight tests, flight, impacts, scoring and rematch. Publish only the fields each view may read. |
| Audio | Produce, license, import, trigger and mix effects. Own captions, mute controls and voice status displays. | Own voice transport, device lifecycle, who can hear whom, mute enforcement and authoritative timing for cues. |
| Verification | Check posing, hand contact, visual disguise, screen sizes, cues, mix and asset provenance. Supply paired screenshots, guide and credits. | Run queued suites and builds, process tests, network faults, timing and performance checks. Supply logs, repro steps and candidate package. |

### How to start together

Agree on the kiosk actor ID, how the handoff is timed and which event checks the private task. UI can replay that event on a temporary stage while Gameplay proves it from a second process. Then compare a real run with the stage. **Both groups play both roles**, swap host and guest, and review the same crossing.

Use the [UI checklist](#ui-modelling-and-animation-checklist), [Gameplay checklist](#mechanics-and-gameplay-checklist) and [effort table](#production-order-and-effort) to assign work. The [handoff checklist](#integration-handoffs) defines what each side gives the other. Assign a single writer to each branch and each shared Unity asset even when both groups contribute.

## What the project already has

This inventory describes [main at aa60105](https://github.com/Kratso/DecGameJam/tree/aa601057580ab0bdfee456f4e82e7252f0b0a21e) on 26 December 2026. A merged prototype is a starting point. The final column is the work that still needs a combined build.

| Area | Reuse from the repository | Missing or unverified |
| --- | --- | --- |
| Session | [Steam playtest](steam-multiplayer.md) and [network notes](../../NETWORKING.md). Friends lobby, invite or ID, team draw, host motors, voice, mute and local test fixtures. | Shared round state, private assignments, scoring, results and proof with two accounts, different PCs and real speech. |
| Movement | [Human and pigeon controls](player-movement.md), third-person orbit, perches, local aim ring and straight dive. | Interact, zoom, mark, resolve hits, enforce recovery classes and remove human-only tells. Every current dive uses miss recovery. |
| Crowd | [Twelve neighbours](market-neighbours.md), [walking plans](plaza-crowds.md), four NPC lines, hand props and street turnover. | One host simulation, shared player tickets, crowd reactions, matching silhouettes, common poses and consistent remote contacts. |
| Art | [Two lead models](character-animations.md), 26 human and 24 pigeon clips, [31 wooden models](wooden-plazas.md), [three layouts](map-layouts.md). | Confirm which pieces are fitted in the actual player. Separate moving canvas, make racks functional and support wearable changes. |
| Presentation | Test menu, roster, mute, role label, controls and bird prompts. Proximity speech uses Opus. | Player-facing HUD, onboarding, accessible threats, effects, environmental audio, interactions and end sounds. No game audio clip library or mixer asset found in this snapshot. |
| Verification | Earlier Steam work records 12 Edit Mode and 5 Play Mode checks, local multi-process trials and one-account Steam diagnostics. The crowd test uses a separate build. | Rerun on the same release candidate. Those results do not establish that simultaneous crowd, combat, voice and objectives work online. |

### Where the prototypes need to connect

[PlazaCrowd](../../Assets/HumanosVsPalomas/Runtime/Crowds/PlazaCrowd.cs) starts on scene load and uses a local camera. [ErrandLine](../../Assets/HumanosVsPalomas/Runtime/Crowds/ErrandLine.cs) accepts only a walker. [PlazaRoom](../../Assets/HumanosVsPalomas/Runtime/Multiplayer/PlazaRoom.cs) spawns player-owned avatars. Resolve those boundaries first. Giving every PC the same random seed still leaves movement, visibility and queues dependent on local timing.

## One round in El mercado

Follow the blue route from 1 to 2 to 3. Use a test seed that keeps the north-central awning open at 02:34 and the south-central rack covered during the change. Times are examples of the remaining clock.

![Overhead design plan of El mercado showing four errands, the pedestrian crossing, perches, cover and a possible dive](planos/plaza-2.png)

*The design drawing shows all six roofs for orientation. Only four are open in play. The dashed route is a neighbour and the red arrow is a possible attack. These paths stay off the HUD.*

| Clock | Human and neighbours | Pigeon and shared evidence |
| --- | --- | --- |
| 03:00 | Join the kiosk line, take the paper and read clear of the counter. Only you see 1 of 3. | Watch from the north. Mark the departing shopper. Another customer repeats the gesture. |
| 02:34 | Pass under the middle canvas and pause at a stall. | Lose sight. The marker stays at the entrance and expires at 02:31 unless sight returns. |
| 02:14 | Let another customer pass and post the letter. | Spot the envelope from the east. It reveals a postal visit, never how many tasks remain. |
| 01:54 | Brake at the crossing as Bruno steps into the flight path. | Commit before the turn. Bruno is the first contact at 01:53. The count becomes 1 of 4 and flight unlocks at 01:43. |
| 01:39 | Finish changing under the south-central canopy, then leave with another shopper. | Flight is available again. Look for the shopper among the changed outfits. A lost mark stays lost. |
| 00:00 | After five seconds of feeding at the bench, blend in until time expires. | A surviving finisher wins for the humans. Show the reason, then return to the same lobby. |

## Lobby and round rules

One host owns the roster, clock and result. Give every draw a new round ID. The following state changes extend the [current lobby](steam-multiplayer.md) with a proposed readiness check, countdown and result screen.

| State | Required behaviour | Exit or failure |
| --- | --- | --- |
| Start and join | Offer Host, Invite, Copy ID, Join, Explore solo, settings and quit. Report Steam, lobby, capacity and version failures in plain language. | Cancel leaves no pending room. Retry by ID if the overlay fails. Solo needs neither Steam nor a microphone. |
| Lobby | Show people, readiness, map, 180 seconds, bird count and shared innocent limit. Default the limit to starting humans. Allow a positive whole number or unlimited. | Require at least one per side. Invalidate readiness after a roster or rule change. Keep an invalid draw disabled and explain the fix. |
| Draw and load | Lock membership and shuffle roles anew. Allocate valid starts, looks, private lists, crowd, cover and one clock. Hold the world behind role cards until all acknowledge loading. | Abort to lobby on departure or proposed 20 s load timeout. Do not expose human spawns before the crowd is visible. |
| Countdown and play | Count down three seconds. Enable control, damage and the clock together. Menus stop local input and transmission while the host simulation continues. | Lock results on the first terminal event. If a host ends play or a guest leaves, cancel the unfinished round. |
| Results and reset | Freeze actions and scores. Show winner or draw, reason, shared mistakes, elapsed time and personal recap. Clear entities before reopening. | Host returns the group to the lobby. Preserve same-lobby mutes. Discard roles, tasks, tickets, marks, costumes, penalties and voice buffers. |

### How to award exactly one result

1. **Before zero**, eliminating the last living human wins for pigeons. Reaching the finite innocent limit immediately wins for humans, even with no lists complete. Unlimited still counts mistakes and applies penalties.
2. **At zero**, humans win if at least one living human finished all three tasks. Otherwise surviving humans without a finisher draw. A dead finisher cannot win on time. Completing a list never ends play early.
3. **Proposed tie rule.** Resolve contacts by host time, then stable attacker ID for exact ties. Process impacts before simultaneous task credit. Ignore subsequent events after a result. The deadline is exclusive, so a contact or completion stamped exactly at zero is too late. A lost host ends the session and returns guests to the menu.

## Human movement and errands

Deal each human three distinct errands from five, in any order. Four are the stops below. The fifth is to [leave by a street and come back](mvp-b-shared-crowd.md). Keep the list, completion cues and progress private. Every pedestrian can perform all five, including decoys and repeats. Use the same movement, queue and prop rules whether or not an action earns credit.

### How to join and leave

Use camera-relative WASD, Shift to run and the mouse to look without turning the body. Start at the current 1.4 m/s walk and 2.85 m/s run. **Proposed rule.** Disable the cosmetic Space jump online unless neighbours can plausibly do it too. Preserve it in solo. Never let a cosmetic jump dodge a hit.

Press E at the back of a line or an empty point. Have the host check proximity, reachability, life, capacity and the absence of another ticket. Start with a 1.5 m interaction radius at the appropriate entry. Show “Line full” or “Move to the back” locally on rejection. Reserve one place, line up and advance in arrival order. Movement cancels a wait or unfinished action.

| Stop and capacity including service | When the host awards credit | What everyone sees |
| --- | --- | --- |
| 1 Quiosco · 4 | When the folded paper reaches the hand at the agreed handoff time. Leaving earlier gives nothing. | Receive, leave the counter, then optionally read in a free spot. Keep reading available as a decoy. |
| 2 Buzón · 3 | When the letter enters the slot. Align the credit time with the envelope disappearing. | Reach, deposit and step clear. Clear the letter on interruption. |
| 3 Banco · 2 | Five continuous seconds of feeding after sitting. Approach, sit and stand time do not count. | Back onto the bench, toss three handfuls and stand. Allow a bounded seated pause like the neighbours. |
| 4 Escaparate · 3 | Four uninterrupted seconds facing the display after alignment. | Browse, linger briefly or walk away. The free camera does not break the pose. |
| 5 Calles · any of the four openings | When the human is back inside. Turning back in view of another player gives nothing. | Walk out behind the facades. Five to ten seconds later somebody walks in by another street, like any new neighbour. |

### Interruptions and abuse

Release the ticket on exit, death, disconnect or reset. Cancel unearned progress on a range break or interruption, then require a fresh attempt. Keep earned credit after leaving. Ignore duplicate requests. A front customer must eventually step aside. Limit holds to the same range as NPCs, give blocked exits a second side and retest after a player obstructs the line. Never award progress merely for standing nearby.

## Pigeon surveillance and attacks

The bird must decide whether to risk a dive. Give it a stable view and a readable prediction. Suspicion never reveals who controls a pedestrian, and the attack never steers after release.

### Watch and mark

- **Fly.** Retain WASD, Space for launch and climb, Ctrl to descend and land, idle circles and ground movement. Start with a 13 m ceiling, 9 m/s flight and E for an unobstructed, unoccupied perch within 6 m. Reserve a perch during approach.
- **Observe.** Hold right mouse for zoom. Middle click a visible pedestrian to replace this bird’s one mark. Assign an alternate keyboard binding. Share marks only with living pigeons. A neighbour and a human must be equally selectable.
- **Lose sight.** Validate from the bird’s eyes. While any pigeon has a clear sightline, update the shared position. Otherwise freeze it at the last seen position for three seconds. Resume on reacquisition within that window. After expiry require a new mark. Remove dead or departed targets. Distinguish stale from live marks by shape.

### Commit and resolve

Hold left mouse in flight or on a perch. Show only that player the first plausible contact on a downward path. On release the host validates origin, direction, clearance, state and range. Start with the current 18 m/s and 40 m limit. Warn the street with a moving shadow and wing rush. Sweep the entire travelled volume each step, including the launch past the roof, and stop at the earliest valid obstacle or pedestrian.

| Contact | World event | Restriction on the attacking bird |
| --- | --- | --- |
| Living human | Eliminate once. Cancel interaction, clear marks and block further input and speech. | Pull up. No attack for 2 s. |
| Ground, obstacle or empty path | No casualty. Show a short, neutral contact effect. Canvas blocks only when deployed. | Recover for 3 s without attacking. |
| Living neighbour | One shared mistake. Scatter nearby walkers, release their tickets and start replacement traffic. | Move to a free roof for 10 s. Allow zoom and marking. Block movement, takeoff and attack. |

Use host time for lockouts, including if a menu opens. A full roster needs a reserved return position. A second dive crossing a fallen body cannot score the same person twice. Test a target stepping out, a bystander stepping in, a roof edge and simultaneous releases.

## Awnings and disguises

Cover must interrupt surveillance long enough to make a choice. A shopper who stays beneath one roof for the whole round should eventually be exposed.

![Cross section showing the street camera, the pigeon eye line and the sightline blocked by open canvas](planos/mercado-corte.png)

*Use the bird’s eye position to validate a mark and its swept body to resolve a dive. The orbit camera can look past an edge without granting either action.*

### Six awnings and three racks

Start with four deployed awnings and two rolled up. Every 20 seconds exchange one of each. Shuffle a rotation that exposes every covered stall before repeating. Five seconds ahead, turn the crank, shake the fabric and play a local rattle at the changing stalls. At the host transition, update the visible cover, collision, sight queries and rack availability together. Finish a round before any change scheduled exactly at zero.

Put working racks under the **northwest, northeast and south-central** awnings. Press E at a free, covered rack for a three-second change. Reserve one user. Mark a successful rack as spent for that human until the next round. Neighbours also use racks. A failed use consumes nothing.

### What changes and what stays

Match another present neighbour’s jacket and hat. Keep build, gait, identity, task list and hit volume. Stow carried paper or letter. A bird watching from the side can keep its mark. A full loss of sight follows the ordinary three-second rule. Clothes alone never remove a mark.

**Proposed conflict rule.** Allow a change during warning if it can finish strictly before retraction. On movement, death, lost cover or loss of the last matching outfit, cancel without changing appearance or use count. Show the reason privately. Test an attempt with 3.1 s and 2.9 s of cover left and a bird standing on the moving roof. Move a displaced bird to a safe flight pose without granting an attack reset.

## Neighbour routines and population

Neighbours are the disguise system. An observer should see the same opportunities to walk, wait, rush, abandon a line, change clothes or leave the counter whether a person is controlled by a player or by the AI.

### Size from the draw

Let H be the starting human count. Roll an inclusive target from **20 + 4H** through **30 + 4H**. Keep H fixed after eliminations. Automatic neighbours take no lobby slots. Keep the target and current count off the HUD.

| Players | Pigeons | Humans | Neighbours | Default mistake limit | Purpose |
| --- | --- | --- | --- | --- | --- |
| 2 | 1 | 1 | 24 to 34 | 1 | Smallest full game |
| 5 | 1 | 4 | 36 to 46 | 4 | First balance session |
| 8 | 2 | 6 | 44 to 54 | 6 | Shared pursuit |
| 12 | 3 | 9 | 56 to 66 | 9 | Design stress case |
| 12 | 1 | 11 | 64 to 74 | 11 | Largest crowd |
| 12 | 11 | 1 | 24 to 34 | 1 | Roof and mark pressure |

### Make the plaza look occupied

- Start mid-routine with different clip phases and a mix of queued, browsing and moving actors. Keep roughly one third for the round. Vary short itineraries from a quick letter to a browse, newspaper and bench. Let some walkers skip a busy line or do three errands in a row.
- Choose another target every 30 to 45 seconds. Aim for roughly 75-second visits among passing neighbours. Feed small groups through all four street openings. With 42 neighbours, 28 passers staying 75 s imply one arrival every 2.7 s at steady state. To test the design’s 1 to 2 s goal, shorten visits or add brief crossings before raising density.
- Hide entry and exit behind permanent bends from every supported view. Avoid basing spawn visibility on the host’s camera. If watched, defer, use another street or turn around. Replace an innocent through normal traffic, tolerating a short deficit.
- On an innocent hit, have nearby neighbours abandon actions, flee around obstacles, mix and resume. Let humans imitate by moving. Try a 6 m reaction radius for 2 to 4 seconds. Measure whether an unreactive bystander or a new arrival becomes a guaranteed identification.

## Online authority and privacy

Keep the existing Steam friends lobby, Steam sockets and Netcode for GameObjects listen server. The host plays too. Retain the 30 Hz network tick and host-run motors. The trusted host can inspect game state. Design ordinary clients and the host’s player view to give the same gameplay information.

| Audience | Send or retain | Keep out of this view |
| --- | --- | --- |
| Host simulation | Roster to actor mapping, roles, private lists, timing, eligibility, random choices, queued tickets, contacts and outcome. | Never take a claimed completion, victim, outfit grant or win from a client. |
| Everyone in play | Phase, end time, rule values, mistake count, public bodies and looks, action phases, visible props, awnings, impacts and result. | No nameplates, controller flags, task flags, NPC count, automatic targeting or successful errand sound in the world. |
| One owner | Own role, control binding, private objective mask and progress, queue response, rack history, elimination and local feedback. | Another player’s progress and the private seed for assignments. |
| Pigeon team | Suspicions, last visible position and expiry. Show personal cooldown and local aim only to that bird. | Hidden target position while unseen. Never show a player or NPC classification on aim or hover. |
| Eliminated player | Personal recap and clock against a neutral backdrop until results. Keep Leave and mute available. | No roaming camera, team markers, new interactions, microphone or live eavesdropping. |

### Check identities and voice before balancing

[PlazaRoom](../../Assets/HumanosVsPalomas/Runtime/Multiplayer/PlazaRoom.cs) currently creates a network player object per connection and [PlazaAvatar](../../Assets/HumanosVsPalomas/Runtime/Multiplayer/PlazaAvatar.cs) exposes its motor type. Use the same public pedestrian presentation for humans and neighbours. Keep owner input and camera binding separate from what other clients render. Inspect remote state for player-only identifiers, different update cadence and camera collisions.

Voice intentionally gives away position when someone talks. Explain this before play. Route audible speech without a floating name, persistent pedestrian association or highlight. Keep roster mutes. Test silent players first, then repeat with voice. This MVP trusts friends and does not promise resistance to modified clients.

## Synchronising the market

A useful first network test is to have one player wait behind a named test actor while the other aims at that same spot. Both machines must show the same actor leaving, the same replacement and the same first contact. Strip diagnostic labels from the normal build.

### Proposed implementation

| Work | Implementation and acceptance |
| --- | --- |
| Start one world | Split [PlazaCrowd](../../Assets/HumanosVsPalomas/Runtime/Crowds/PlazaCrowd.cs) into solo simulation, host simulation and guest presentation. Stop the local crowd before online play. Start from the draw’s human count. Never tick a second guest AI or build two queues. |
| Validate intent | Keep directions sequenced and short lived. Send interaction, cancel, mark and dive release as reliable requests with round and action IDs. Check owner, role, life, finite values, range, line of sight, phase and cooldown. Reject stale or duplicate requests. A menu or focus loss must stop input. |
| Describe actors | Assign opaque round-local actor IDs with a generation on reuse. Publish position, yaw, motion, look, action, start time, prop and ticket pose. Replicate changes in bounded batches. Send reliable lifecycle and state changes plus sequenced motion deltas. Interpolate both kinds of pedestrians consistently. |
| Recover from loss | Send a complete baseline before release from countdown. Repair missed state with periodic snapshots. Discard old generations and late deltas after removal. Keep private objectives separate. Reconstruct the current pose without replaying an old impact or reward. |
| Resolve contacts | [Walker](../../Assets/HumanosVsPalomas/Runtime/Crowds/Walker.cs) puts capsules on layer 2, which [Sweep](../../Assets/HumanosVsPalomas/Runtime/Sweep.cs) normally skips. Use a dedicated query for both pedestrian types and world cover. Exclude self, boundary helpers and cosmetics. Check full hit buffers, overlaps and fast movement. Keep camera queries separate. |
| Reconcile and reset | Use host ticks for transitions and in-flight collisions. Keep local aim predictive. Do not rewind a committed dive in the first test. Clear timers, input, tickets, sounds, pooled actors and subscriptions on reset. Bump the protocol and map compatibility string for wire changes. |

### Evidence to capture

Record a host trace and a guest trace keyed by build, round, event sequence and opaque actor ID. Compare state after the same applied event, allowing for interpolation. Never log voice content, private invitation IDs or account credentials. Test packet loss between a clothing swap, an elimination and a new draw.

## Environment and props

![The wooden newsstand, bench, market goods, mailbox, pigeon and street furniture in the art review](wooden-plazas/workshop.jpg)

*Existing workshop models establish scale and finish. Keep rounded edges, painted grain, enamel colour blocks, brass fittings and readable silhouettes across the market.*

| Package | Reuse | Make or adapt |
| --- | --- | --- |
| Market layout | One 100 × 70 m plaza, north along +Z, four starts, four roof anchors, four entrances and four task poses. | Audit the enabled ElMercado scene, dressing and [wooden fit](wooden-plazas.md). Claim the scene before fitting missing pieces. Check routes, signs, curb support, sightlines, lighting and spawn offsets in the built scene. |
| Moving stalls | Six instances of CoveredStalls. Retain the red and teal overrides, timber posts, frames and counters. | Make one reusable moving assembly with a roll, canvas, valances and crank. Author deployed, warning and rolled poses. Remove static flags only on moving parts. Keep posts solid. |
| Interaction set | Kiosk, mailbox, bench, shop window and three placed clothes racks. | Add four readable sign symbols, queue tail and side exits, service and hand sockets, three rack anchors and covered-state indicators. Test from street and roof. |
| Hand props | FoldedPaper, OpenPaper, StampedLetter and Crumb. | Reuse across the entire cast. Pool crumbs, tune hand offsets, add swap and stow points. Keep props out of contact queries. |

### Acceptance in the player

Walk the numbered route with all four queues full. Fly the same line at roof level. Close each roof, inspect from below, then check low side entry. No floating props, missing materials, trapped players, phantom cover or unreachable stops. Keep other maps and the rehearsal scene unchanged. Do not introduce stationary decorative pigeons that resemble attackers.

## Character modelling and rigging

Use the [twelve existing designs](market-neighbours.md) as the common cast. A player should sometimes look exactly like the next person in line. Assign from the same pool, keep the same material and shadow settings, and avoid a unique player jacket or bag.

![The twelve painted wooden neighbours with shared proportions and distinct clothing](market-neighbours.jpg)

*Cast review from the project. Each variant currently has one skinned mesh. Interchangeable hats and jackets need production work.*

### Work to hand off

- **People.** Retain [Human01](human-character.md) scale, a 1.75 m body, feet at origin, +Z forward and the Human01RoundHands avatar. Preserve the shared skeleton and 0.28 m capsule radius. Test shoulder weights, hand poses, feet and seated hips.
- **Wardrobe.** Prototype two compatible jacket and hat sets on two bodies. Then author a compatibility table for all playable bodies. Use skinned garment variants or pre-baked outfit meshes on the same bones. Hide covered surfaces, preserve hair clearance, and keep a compatible alternative in circulation for every playable body family through turnover.
- **Bird.** Reuse the 0.35 m [Paloma01](paloma-character.md). Preserve Body, head, wing, leg, tail and key pivots. Check feet on perches and gaps under raised wings. Avoid unique team upgrades.
- **Delivery.** Supply editable sources or a documented source location, FBX exports at metre scale, shared materials, prefab variants, thumbnail sheet, import settings and attribution. Preserve vertex RGB and finish alpha. Run pose checks on every legal combination and inspect both cameras during a swap, fall and rematch.

## Animation and contact timing

Use the [50 live market clips](market-motion.md) and [production controllers](live-motion.md). Keep root motion off. The host decides whether an action completed. Animators display that decision at a shared action time, even if a model was off camera or a packet arrived late.

| State group | Reuse and connect | Inspect or author |
| --- | --- | --- |
| Pedestrians | Idle, Walk, Run, Wait and ReadPaper. Drive the blend from actual speed, including stopping against a wall. | Match acceleration, turns, step length, head motion, stopping distance and line advance for humans and neighbours. Add a short turn or stop blend if feet slide. |
| Counter and post | BuyPaper and PostLetter with [ErrandProps](../../Assets/HumanosVsPalomas/Runtime/Crowds/ErrandProps.cs). Start at the current folded-paper lift around 41 to 52% and letter hide at 76% of the clip. | Bake one handoff time per action into data shared by host and presentation. Check both hands on the open paper and exact slot release. Interrupt before and after each contact. |
| Bench and window | SitDown, Seated, Feed, StandUp and WindowShop. Align to bench local Z 0.52 facing out. Scatter at 0.95, 2.40 and 3.92 s of Feed. | Keep five seconds of feeding and four of browsing independent of frame rate. Blend cleanly out of interrupted poses. No hovering, trapped feet or leftover crumbs. |
| Disguise and impact | ChangeOutfit for 3 s, Hit, Fall and Down. Build fleeing from turns and Run. | Swap at completion. Cancel cleanly from every action. Give human and NPC casualties the same brief fall and removal. Do not play GetUp on an eliminated human. |
| Bird | TakeOff, Fly, Glide, Hover, banks, Land, Perch, Scan, Mark, MarkAir, Aim, Dive, PullUp and Stunned. | Match launch and dive to travel. Blend to pull-up, miss or roof penalty. A 3 s stun clip cannot define a 10 s lock. Loop perch and allow observation. |
| Stall | New crank rotation, canvas shiver, retract, extend and end stops on a reusable rig. | Animate a mechanical handle first. Add a vendor reach only if needed. Match the precise blocking change and preserve low side sightlines. |

Run the character and neighbour checks, sample clips on each supported outfit, then film the same action on host and guest at low and high frame rates. A late state update must restore the correct prop exactly once.

## Cameras and visual effects

Design the attack warning from the pavement. If a human watching the shop window cannot detect a dive with sound muted, the effect still needs work.

![Shoppers queuing or crossing in the local crowd playtest with market stalls and the tower in view](plaza-crowds/street.jpg)

*Local crowd review with a separate camera. Recheck the same crossing through the two gameplay cameras in the shipping lighting.*

| Surface | Required work | Acceptance test |
| --- | --- | --- |
| Third person | Keep the current collision-aware orbit. Start at the human’s 1.5 m pivot and 3.5 m distance, bird’s 0.35 m and 1.8 m. Ease zoom and clear obstructions. | Walk beneath low fabric, turn by a wall, land and zoom. No camera through canvas, visible interior mesh or view loss during an outfit change. |
| Dive | Project a moving shadow onto the first relevant surface. Add a directional danger cue near the path and a short feather or wood-chip impact. Use the same effect on all pedestrians. | Test from behind and at the edge of cover. A blocked attack stops at the roof. Never show the owner’s aiming ring to the target. |
| Pursuit | Different shapes for live and last-seen marks, a visible timer, a valid or blocked reticle and a personal recovery indicator. | Observe from above and the side. No tracking through cover, colour-only state or persistent ghost marker. |
| World feedback | Animate awning warnings and rack availability. Pool dust and crumbs, align step effects and give the private checklist a restrained tick. | Crowded queues remain legible. Effects never obscure a warning, signal successful credit to others or outlive a round. |

Provide reduced camera motion, no compulsory shake, readable contrast and a non-flashing alternative. Verify at 1280 × 720 and 1920 × 1080 with shadows reduced. A separate projected warning must remain when real-time shadows are off.

## Menus and match HUD

Extend [PlazaMenu](../../Assets/HumanosVsPalomas/Runtime/PlazaMenu.cs) and its input states before changing the UI framework. Deliver a consistent set of panels, button states, role cards, four landmark symbols and prompts. Keep the centre of the screen clear for reading people.

| Screen | Content and interaction | Edge to test |
| --- | --- | --- |
| Start and join | Steam availability, Host, join field and clipboard paste, pending state, cancel, retry, offline option, settings and exit. | Blank, malformed, incompatible, full, locked and stale lobby. Never interpret typed numbers as solo team shortcuts. |
| Lobby | Invite, copy confirmation, 12 roster slots, host indicator, individual mute, readiness, map, clock, pigeon count and mistake limit. | Long names, departure after ready, limit set to unlimited, unavailable overlay and a second draw. |
| Role reveal | Show one role privately with a short instruction, inputs and a countdown. Hide safe starts until the plaza is populated. | A slow guest cannot lose play time. No other player’s body is labelled. |
| Shared HUD | Remaining time, shared innocent count and limit, menu key, talk and mute state, connection loss, cover and danger warnings. | The clock continues in menus. Show “Unlimited” explicitly. Hide population, routes and private task sounds. |
| Human view | Three named tasks with landmarks and checkmarks, E prompt, queue position, cancel hint, progress and rack state. | An unassigned errand looks identical from outside. After task three show “Stay alive until time runs out.” |
| Pigeon view | Aim validity, perch prompt, zoom, shared marks, recovery countdown and penalty reason. | During a penalty display “Observe and mark” and the exact time until flight returns. |
| Out and results | Neutral eliminated view, winner or draw, reason, personal progress or hits, team mistakes and return status. | A cancelled round has no winner. Clear all private content on role change, including cached UI and sounds. |

### First use and accessibility

Teach “Complete three errands and survive” and “Find every human before time runs out” with one example apiece. Add mouse sensitivity, text scale, alternate mark key, reduced motion, cue captions and audio sliders. Persist settings locally. Support keyboard navigation and visible focus. Test mute, alt-tab, Steam overlay, missing microphone, Escape and cursor recovery from every panel.

## Sound asset list

The first playable needs six sounds. Start with a footstep, paper fold, dive warning, body knock, hard obstacle knock and private task tick. The proposed full list below budgets **48 audio files** including variations. Reuse these first six in the total. Count recordings or rendered clips separately from the mixer events that use them.

| Set | Files to produce | Trigger and audience |
| --- | --- | --- |
| Market · 3 | One seamless stereo square bed, one distant crowd loop, one street loop. | Crossfade with location. Avoid intelligible speech, warning-like flaps or a sound that identifies a human. |
| Feet · 6 | Four paving steps and two faster scuffs. | Ground contact, spatial for both pedestrian types. Vary pitch gently, avoid immediate repeats and limit distant feet. |
| Errands · 7 | Paper fold, page turn, envelope, slot clack, seat creak, crumb scatter and shop tick. | At hand, seat or display contact for everyone nearby. Use the same events for decoys and NPCs. |
| Bird · 7 | Two wing beats, glide loop, key loop, takeoff, perch tap and landing. | Spatial movement. Stop loops with state changes and drop distant repetitive sounds first. |
| Attack · 6 | Two distinct rush variations, pull-up, soft body knock, hard obstacle knock and canvas thump. | On committed dive and resolved contact. Same body sound on both kinds of victim. Keep the warning recognisable in a crowd. |
| Stalls · 5 | Crank, fabric warning, roll, end stop and hanger shuffle. | Spatial at the correct stall. Warning starts five seconds ahead. Rack sound plays on all attempts using the same gesture. |
| Feedback · 8 | Focus, accept, cancel, invalid, private task tick, mark set, mark lost and penalty. | Local menu and owner feedback. Send mark cues to birds only. No private tick on a nearby listener. |
| Match · 6 | Countdown tick, start, final warning, human win, pigeon win and draw. | Synchronous local playback from host state. Use an existing cancel sound when a draw is aborted. |

### Asset handoff

Record or source original or cleared audio. Keep the source, creator, rights, edit notes and credit text for each set. Prepare trimmed 48 kHz WAV masters, spatial mono one-shots and clean loop seams. Check for clicks and excessive tails after import. A new soundtrack, voice acting and extra ambience variations can wait. Use short original non-musical result cues for this build.

## Voice and mixing

Retain the existing [Opus path](../../NETWORKING.md) and make the game fully playable without speech. Both teams hear nearby players. Speaking can give away a location. Explain this before the first press and keep silence an equally usable choice.

### Rules for proximity chat

| Condition | Required behaviour |
| --- | --- |
| Fresh V press while alive and in focus | Start the default input device. Display transmission locally. Use mono 48 kHz Opus, 20 ms frames, the current host checks and bounded queues. |
| Range and direction | Full level through 3 m, fading to silence at 18 m including height. Host filters listeners and each listener rechecks distance and mutes. Pan relative to camera. No on-character speaker label. |
| Mute | M toggles incoming voices. Keep individual mute by account through redraw and reconnect in the same lobby. Flush audio immediately on mute. Preserve outgoing push-to-talk. |
| Release, menu, focus loss or overlay | Stop capture and discard queued local speech. Require a new key press after returning. No stuck transmission on window switches. |
| Elimination, results or disconnect | Stop sending and receiving live speech. Drop stale buffers and remove sources. Verify the next role starts silent. A missing device or codec leaves the game playable with guidance. |

### Make the warnings audible

Create Master, Voice, Threats, World, Ambience and UI buses. Give Voice, World effects, UI and Master user controls. Keep a visual equivalent for every time-critical cue even at zero volume. On a dive, lower the market bed briefly. Limit distant footsteps before cutting any warning. Play sounds locally from event IDs, suppress repeats after loss, and send no raw effects over the network.

Test with headphones and speakers, a talker beside the listener, a bird overhead and several simultaneous attacks. Check peak levels, panning, stale loops and intelligibility. Ask a listener to distinguish a committed dive from idle wings with the display hidden, then run the test muted with visuals alone.

### Data boundary

The trusted host processes incoming packets. Keep speech in memory only. Do not retain recordings, transcriptions or raw voice payloads in diagnostics. Log test timing, sequence gaps and levels only. Use synthetic input for repeatable load tests and real consenting speakers for the hardware check.

## Production order and effort

Budget **11 to 19 person-days for the first two-player match** and **34 to 60 person-days for the complete MVP**, including that first match. These preliminary estimates assume familiarity with this project. Calendar time depends on capacity, dependencies and reviews.

### Estimated person-days per group

| Phase | Deliverable | Needs | UI | Gameplay | Total |
| --- | --- | --- | --- | --- | --- |
| A | Baseline and fixtures | Main | 0 | 1 to 2 | 1 to 2 |
| B | Shared crowd and binding | A | 1 to 2 | 3 to 5 | 4 to 7 |
| C | Kiosk and private credit | B | 1 to 2 | 2 to 3 | 3 to 5 |
| D | Scored match and rematch | C | 1 to 2 | 2 to 3 | 3 to 5 |
| E | Four errands and traffic | D | 1 to 2 | 2 to 3 | 3 to 5 |
| F | Pursuit and reactions | D | 0 | 2 to 4 | 2 to 4 |
| G | Moving art and clothing | A | 4 to 7 | 0 | 4 to 7 |
| H | Cover and disguise rules | E, F, G | 1 to 2 | 2 to 3 | 3 to 5 |
| I | HUD, cameras and effects | D, G | 3 to 5 | 0 | 3 to 5 |
| J | Sounds, mixer and voice | D | 2 to 4 | 1 | 3 to 5 |
| K | Integration and profiling | H, I, J | 1 to 2 | 2 to 4 | 3 to 6 |
| L | Playtests and package | K | 1 to 2 | 1 to 2 | 2 to 4 |
| **A to L** | **Complete MVP** | | **16 to 30** | **18 to 30** | **34 to 60** |

### Parallel work and checkpoints

- **First playable, A through D.** UI spends 3 to 6 days on matching looks, a handoff, prompts, warning, six sounds and result. Gameplay spends 8 to 13 days on a shared simulation, kiosk and outcome. When UI has capacity, start G after A. Charge that time to G.
- **Full loop, E through H.** UI can finish G while Gameplay works through E and F. Integrate both at H. Confirm the full crossing with cover and clothing before calling this playable. Re-estimate after the first shared line and two-body clothing prototype.
- **Candidate, I through L.** I and J can use fixtures while awaiting H. Join all three at K. Both groups sign off the same Windows build at L. A zero means the other group has all planned production effort for that row.

Include normal local checks in each range. Allow separately for review waits, hardware, account access or major redesign. If time runs short, distribute D only as an internal test. Cut variants, vendor acting and optional polish first. Keep identity protection, feedback and recovery in every playable build.

## Integration handoffs

Use a small set of agreed inputs between the groups. Gameplay supplies example events and authoritative values. UI supplies a visible and audible response for each, including cancellation. The examples below describe the proposed behaviour. They do not require a particular API.

| Handoff | Gameplay supplies | UI supplies | Check together |
| --- | --- | --- | --- |
| Lobby and role | Roster, limits, ready flags, phase, end time, rejection reason and private role. | Join and ready panels, private role card, clock and recovery prompts. | Remove a guest during loading. Both views leave the countdown with a useful reason. |
| Queue and props | Actor, station, slot, action, start and contact times. Send credit only to the owner. | Poses, hand sockets, cancel blend, prop visibility, private tick and public paper rustle. | Cancel before and after the paper transfer. Compare both cameras and the next customer. |
| Mark and dive | Allowed aim point, release, trajectory, first contact, mark visibility, last position and recovery end. | Ring, shadow, wing rush, stale marker, impact and lock timer. | Cross with a bystander and block a second dive with canvas. Check first contact and warning time. |
| Cover and change | Stall ID, switch time, rack reservation, completion, compatible outfit ID and cancellation reason. | Crank, valances, clothing set, hidden surfaces, pose and prompt. | Watch above and below. Verify the same frame of exposure and the same changed look on both PCs. |
| Results and teardown | Single result, reason, private recap, microphone stop and a fresh round ID. | Recap, neutral eliminated view, stopped loops and cleared input focus. | Redraw opposite roles. Check no previous task, mark, voice or prop remains. |

### Avoid competing edits

UI owns the visual child prefab, renderers, animation assets, mixer and menu layout. Gameplay owns the network root, controller, collision and interaction data. Use a sample prefab and replayable events to work independently. For a common file such as ElMercado, CoveredStalls or a player prefab, name one editor on the issue and hand it over at a recorded commit. Keep the same GUIDs.

**Example for B and C.** Give UI a test shopper, a timestamped paper transfer, a cancel event and one private completion. Give Gameplay the corresponding clip timing, hand socket and prop names. Integrate once. The owner sees a checkmark, a bird hears paper, and no observer receives the private result.

## First playable phases

Each letter describes a future independently reviewable change. Keep incomplete features behind a development option until the dependent work lands. Start each from current main with its own issue, named owner, plan and asset claim. Days are combined effort across both groups. The lead coordinates integration.

### A Establish the baseline

[Worker handoff for issue #40](mvp-a-baseline.md) · Build order, replay examples, two-process comparison and evidence checklist.

**Gameplay leads, 1 to 2 days.** Inspect the merged scene, player resources, crowd startup, Steam app configuration and test runners. Make an inventory of fitted art and gameplay layers. Build the unchanged Windows player first. Establish shared event names, round IDs, a seeded test mode and paired views for comparison.

**Review.** Run the repository and queued suites. Launch two processes, join, draw, walk and fly, leave, rehost and enter solo. Record any different crowds, blocked paths, missing assets and test assumptions before replacing the local simulation. Arrange two PCs, friend accounts and microphones.

### B Run the crowd once

**Gameplay leads, 4 to 7 days, after A.** Own the startup switch, room and actor binding, crowd replication and network fixtures. Use a fixed test group of eight neighbours, including two matching looks. Start the new round clock and reliable baseline. Keep solo simulation independent. UI checks matching looks, poses and materials.

The [implementation](mvp-b-shared-crowd.md) uses the full population and adds the street errand.
The [matching shopper check](mvp-b-shoppers.md) replays the same two Alba shoppers from street and roof.

**Review.** Compare IDs and looks under forced loss as a neighbour enters and exits. Check for one simulation and matching public poses. Inspect a pigeon client for player-only labels or task data. Cancel the draw twice. Verify that only the fresh crowd remains.

### C Share the kiosk

**Gameplay leads, 3 to 5 days, after B.** Generalise the line participant, reserve slots on the host and connect human E input, cancellation, private single-task credit and paper props. Gameplay owns ErrandLine, action state and input. UI owns hand contact, prompts and the private HUD. Keep the existing NPC-only path covered.

The [rules and UI events](mvp-c-kiosk.md) describe the implementation.

**Review.** Queue between two neighbours. Fill the line, cancel at the front, rejoin and collect twice. Only one credit should appear. Verify the queue advances and another client sees the same handoff without the success cue.

### D Finish a short match

**Gameplay leads, 3 to 5 days, after C.** Wire the timer, one straight scored dive, hit and miss recoveries, mistake limit, warning, elimination, result and replay. Use the existing cover as static geometry for this test. UI supplies the ring, danger cue, results and six first-pass sounds.

**Review.** Force each of the four endings in the [round rules](#lobby-and-round-rules), including both human wins. Redraw with reversed roles in a fixture and no stale credit. Walk through the kiosk dive on both screens. Stop here for feedback before extending the rules.

## Full match phases

Bring the small test to the full design. The art phase can start after the baseline. Merge gameplay changes to the common actor and crowd files in sequence so that two people never edit the same asset at once.

### E Open all four destinations

**Gameplay leads, 3 to 5 days, after D.** Extend the kiosk contract to post, feed and browse. Deal three unique private tasks per human from the four stops and the street trip built in B. Add decoy use, movement cancellation, all four approaches, shared tickets, private feedback, street turnover and the population formula. Gameplay extends Walker and ErrandProps. UI checks prop timing and prompts.

**Review.** Exercise all ten possible lists, some in multiple orders, an unassigned visit and a repeated action. Block a queue for seven seconds, step aside and observe recovery. Interrupt feeding or browsing just short of credit. Verify the size band still uses starting humans after a death.

### F Make pursuit fair

**Gameplay leads, 2 to 4 days, after D.** Add zoom, eye-based marking, shared last-seen expiry, a reserved penalty perch and crowd flight after an innocent hit. Complete host validation for multiple attackers, unlimited mistakes, collision layers and input restrictions. Coordinate edits to PigeonMotor, PlazaAvatar and the crowd with E.

**Review.** With two birds, mark the same pedestrian, lose one sightline and then both. Dive through a crossing at the same instant, test the three contact classes and try to take off during the penalty. Confirm the other bird can still act.

### G Deliver working art

**UI leads, 4 to 7 days, after A.** Own a review copy of the stall mechanisms, garment prototypes, cast compatibility data, hand contact, signage and player-ready market dressing. Use new prefab variants until the shared assets are claimed. Supply the animations and state markers H and I will consume.

**Review.** Compare the old and fitted market from identical cameras. Sample legal outfits on both body types used in the prototype, then every supported combination. Show retraction from above and beside the counter, a seated change of pose and a full takeoff.

### H Connect cover and disguise

**Gameplay leads, 3 to 5 days, after E, F and G.** Bind six stall IDs and three rack poses in ElMercado. Own the switching schedule, use ledger, changing states, appearance sync, line of sight and collision transitions. UI delivers the moving prefabs and outfits. Confirm the scene handoff from G first.

**Review.** Run a full timed round. Verify four deployed roofs after every swap. Check a cancelled use, successful change, repeat refusal, loss and retention of a mark, and a dive crossing the switch tick. Redraw and use the rack again.

## Presentation and release phases

The remaining work makes the match understandable without a developer beside the players. Each lead supplies test evidence from the same commit as the feature under review.

### I Make both roles readable

**UI leads, 3 to 5 days, after D and G.** Own the HUD artwork, menus, role cards, camera presentation, warning effects and local options. Use the public and private event split with test data where H is pending. Replace test shortcuts online. Document the controls and provide a diagram or small guide to the landmarks.

**Review.** Start cold at 720p. Read three tasks and find the mailbox without labels over people. Turn audio off and detect a dive from behind. Test zoom through a roof edge, long names, reduced motion and a role change. Confirm the settings remain and the task list clears.

### J Complete audio and voice

**[J3 · Complete action SFX](market-audio.md#j3-complete-action-sfx) is deferred.** The current market includes the J2 spatial mix. Keep [#56](https://github.com/Kratso/DecGameJam/issues/56) open for full action coverage, event timing, private feedback, accessible warnings and two-PC listening tests.

**UI leads, 3 to 5 days, after D.** Own cue exports, positional emitters and mixer settings. Gameplay implements the voice lifecycle and mute rules. Bind feedback to the same event IDs used by the HUD. Verify import settings, masters and source credits.

**Review.** Compare NPC and human visits from a second PC. Hear a single paper handoff and no private confirmation. Run real near and far speech, mute, focus, death and microphone failure tests. Repeat a chase amid several talkers, then with captions and no audio.

### K Integrate and profile

**Gameplay leads, 3 to 6 days, after H, I and J.** Combine the production path, refresh diagnostic fixtures, capture timing and bandwidth, and fix failures in ownership, resync, repeated draws, congestion or pooling. UI profiles rendering and audio. Run the capacity and impairment matrix on one candidate.

**Review.** Reproduce the crossing with two clients and test 12 players at both extreme draws. Compare event sequences, frame times and voice under load. Run through disconnects and ten rematches. Block handoff on divergent results or hidden information leaks.

### L Playtest and package

**Gameplay leads, 2 to 4 days, after K.** Own test coordination, defect triage, a regular queued Windows build, package inventory, credits and release notes. UI delivers the quick start, credits and usability notes. Exclude diagnostic players and local configuration.

**Review.** Have a fresh group use only the quick start. Confirm invitation, ID fallback, both roles, all outcomes and replay. Record feedback and remaining limitations. Repeat failed gates after fixes, then complete the [release checklist](#release-decision).

## UI modelling and animation checklist

**Estimated effort is 16 to 30 person-days.** Use this sheet for the visual and audio work. Its phase letters match the [effort table](#production-order-and-effort). Tick a task after its output has been checked in the player. Keep one reference capture for each checked group.

### First playable

- [ ] **B · Match the crowd.** Put the player and a neighbour in an identical outfit. Compare feet, turns, shadows and update cadence from street and perch. Remove the unique player silhouette.
- [ ] **C · Sell a newspaper.** Align the counter, folded and open paper and both hands. Supply the handoff time. Show a private task row, queue position, line-full message, interruption and confirmation.
- [ ] **D · Show an attack and its consequence.** Connect the personal ring, street warning, contact, cooldown, timer, mistake count, elimination and four possible endings. Deliver the first six [sound files](#sound-asset-list).

### Complete market

- [ ] **E · Finish the other stops.** Hand over a letter at the slot, three animated crumb tosses, seated poses and a window loop. Check these on both a player and a neighbour, including an early cancellation.
- [ ] **G · Fit the market.** Review the actual scene against the [wooden set](#environment-and-props). Prepare one working awning rig, three rack anchors, four landmark symbols and clearance views. Keep fixed supports separate from canvas.
- [ ] **G and H · Deliver wearable sets.** Approve two bodies first, then the supported outfit combinations. Supply a compatibility list, three-second change action, stow sockets and a warning-to-retract preview with exact timing.

### Candidate and handoff

- [ ] **I · Finish screens and effects.** Check [every screen](#menus-and-match-hud) at both resolutions, captions, alternate input, motion settings, shadows off, zoom, stale marks and a second role. Remove diagnostic labels.
- [ ] **J · Mix the plaza.** Deliver the remaining 42 clips, source and rights list, mixer, event bindings and controls. Listen from a nearby observer’s PC to confirm task sounds stay private.
- [ ] **K · Check the busiest view.** Profile rendering and audio at the crossing. Look for outfit popping, extra loops and unreadable shadows at the maximum crowd.
- [ ] **L · Supply the guide and credits.** Watch a first-time user join, play and replay. Give Gameplay the signed-off visual evidence, attributions and known presentation issues.

## Mechanics and gameplay checklist

**Estimated effort is 18 to 30 person-days.** Own the host simulation, gameplay, network path and candidate build. The phase letters match the [effort table](#production-order-and-effort). Tick a task after a repeatable test on the integrated branch. Keep the source and build snapshot with the result.

### First playable

- [ ] **A · Establish the baseline.** Rebuild the current market, test Steam setup and solo, inspect layers and active systems, define a repeatable seed and agree on the [handoffs](#integration-handoffs).
- [ ] **B · Share one market.** Stop independent clients from simulating the crowd. Spawn eight test neighbours and compare public IDs, poses and removals. Separate private role data from pedestrian presentation.
- [ ] **C · Take a number.** Give the human one kiosk task. Validate range, reserve the rear slot, advance with neighbours and emit the exact purchase event. Reject duplicate credit and recover from a blocked line.
- [ ] **D · Resolve the round.** Validate the dive, sweep through moving actors and apply one outcome. Test all four endings, abort and reverse roles. Send UI a paired event trace.

### Complete market

- [ ] **E · Expand the simulation.** Deal three distinct tasks from four. Add timing, decoys, queue cleanup, AI traffic, replacements and every population band up to 74 neighbours.
- [ ] **F · Complete the hunt.** Wire zoom permission, target selection, shared marks, eye visibility, timeout and attack penalties. Try two simultaneous birds and verify a single victim and one counter change.
- [ ] **H · Connect stalls and outfits.** Bind six stall IDs and three racks. Match collision, sight, garment changes and action cancellation to the host clock. Allow neighbours to change too.

### Candidate and handoff

- [ ] **J · Protect speech controls.** Validate sender, range, mute, device loss and role changes. Stop voice on elimination or disconnect. Stop transmission when a menu opens. Give UI an accurate local status.
- [ ] **K · Exercise every failure path.** Run [T1 to T6](#automated-checks), [N1 to N6](#network-and-hardware-tests), both extreme draws, the soak and bandwidth checks. Compare the host and guest after packet loss.
- [ ] **L · Deliver the candidate.** Run the live Steam and balance sessions with UI. Attach logs and limitations, package the regular player, verify a fresh extraction and complete the [release checklist](#release-decision).

## Automated checks

Run the existing [repository check](../../tools/check_repository.py) and [queued Unity procedures](../workflows/unity-queue.md) from a committed candidate with Unity **6000.6.7f1**. The Unity commands below are for future game changes. The documentation phase needs only the repository and document checks.

```powershell
python tools/check_repository.py
python -m unittest discover -s tools/tests
python tools/unity_queue.py test --mode editmode --agent codex
python tools/unity_queue.py test --mode playmode --agent codex
python tools/unity_queue.py build --agent codex
python tools/unity_queue.py wait <request-number>
```

Replace the placeholder with each returned request number. On exit 4 wait on the same request. Record the source, snapshot, result and logs. Use the queue for Editor control too. Run the existing layout, character animation and neighbour checks. Port the detached [crowd checks](../../tools/plaza_crowds/CrowdCheck.cs) to a current fixture before relying on them.

### Add these regression cases

| ID and layer | Arrange and exercise | Required assertion |
| --- | --- | --- |
| T1 Edit Mode | Enumerate 2 to 12 players, every valid split, invalid counts, four task combinations, shuffled lists and limits. | Both teams exist. Three unique tasks. Population stays in range. Invalid draws never lock the room. |
| T2 Edit Mode | Simulate exact deadline, same-tick kills, duplicate hits, finite and unlimited limits and a dead finisher. | Exactly one expected result. Invalid or late events cannot modify totals. |
| T3 Play Mode | Mix human and NPC tickets at all points. Move or die before and after each contact. Block both exits briefly. | First in, first out. No remote grant, duplicate service, stuck animation, abandoned prop or leaked ticket. |
| T4 Play Mode | Place bodies before and behind cover, fly fast through a crossing, lose sight, change and retract. | Earliest valid contact wins. Correct recovery, mark expiry, outfit, rack use and collider state. |
| T5 Play Mode | Lose focus, die, disconnect and redraw during movement, voice, outfit change and active dive. | No stale input, old speech, hidden task, duplicate AI, camera or listener. Solo still starts. |
| T6 Processes | Capture two views under delay, loss and reordering. Compare owner messages, event IDs and state after recovery. | No private data sent to the wrong recipient. No double cues. Identical public outcome and resolved actor state. |

## Network and hardware tests

Keep the regular player separate from diagnostic copies. The [existing runner](../../tools/steam_playtest/verify.py) builds an instrumented checkout at HEAD and uses Unity Transport for local groups. Extend its movement assertions to score the new round before treating these commands as MVP coverage.

```powershell
python tools/steam_playtest/verify.py build Builds/MvpGroupQA
python tools/unity_queue.py wait <request-number>
python tools/steam_playtest/verify.py run "<fixture-exe>" --players 2
python tools/steam_playtest/verify.py run "<fixture-exe>" --players 3 --impaired
python tools/steam_playtest/verify.py run "<fixture-exe>" --players 12 --impaired
python tools/steam_playtest/verify.py run "<fixture-exe>" --players 3 --partition
```

Use a new fixture folder each run and replace both placeholders. Keep seed and retry count with the report. The existing impairment tool uses about 35 to 85 ms delay each way and 5% loss. A private one-account diagnostic cannot prove a friend invitation or a live conversation.

| ID | Exercise on the same candidate | Pass condition |
| --- | --- | --- |
| N1 Local | Two processes, then 3, 5, 8 and 12. Draw twice and repeat with impairment. Force both extreme 12-player splits in the extended fixture. | Compare roles, contacts, queue order, clocks, outcomes, recovery and private fields. No double award across retries. |
| N2 Admission | Wrong protocol, full room, locked draw, invalid ID, cancelled join and a roster change during loading. | A useful local message, no orphan avatar or stuck lobby, and a working retry. |
| N3 Outage | Drop a guest, cut traffic during speech, close the host and reconnect where eligible. | Guest loss cancels live play. Host loss returns guests to the menu. No old voice, actor or credit after rejoin. |
| N4 Steam | Two friend accounts on separate Windows PCs, preferably different networks. Use the same regular build and App ID. Swap hosts. Test invitation and ID entry. | Both join paths reach play. Exercise both roles, stable movement, the same result and a second draw. Record the network path if known. |
| N5 Speech | Try both speakers at 2, 10 and 19 m. Repeat 10 m vertically. Turn, mute, rejoin, alt-tab, unplug and retry. | Loud, faded and silent respectively. Correct direction, no stale capture, individual mute retained in the same lobby. |
| N6 Cold start | Fresh extraction, offline Steam, no microphone, missing optional voice dependency in a test copy, overlay unavailable. | Solo is usable. Voice failures never block play. Retry by ID and relaunch without leftover state. |

## Performance and capacity

Choose and record the slowest supported test PC before signing off. Record CPU, GPU, RAM, display mode, graphics settings, connection and whether it hosted. The figures here are **proposed test thresholds** for the MVP. Replace them with measured results and a named hardware floor.

| Measure | Starting target | How to investigate a miss |
| --- | --- | --- |
| Frame time | At 1080p target 60 fps. Require 95% of gameplay frames at or below 33.3 ms on the agreed minimum PC. Investigate any stall over 100 ms. | Profile render and main threads separately at the busiest crossing. Check skinning, shadows, animation updates, steering, effects and allocations. Repeat at 720p. |
| Host simulation | Keep 30 network ticks per second. Target 95% of host simulation steps within 16 ms. No sustained queue of missed ticks. | Record pathfinding, proximity tests, visibility queries and packet assembly. Stagger expensive planning and pool temporary results. |
| Consistency | Zero divergent winners, stale callbacks or double credits. After settling, target at most 0.25 m position error and 0.25 s clock difference within one second on connected peers. | Compare the same host timestamp after interpolation. Log unacknowledged events, corrections and repair times. Test delay and loss together. |
| Bandwidth | Begin with the existing 32 KiB/s up and 160 KiB/s down per guest allowance. Report one-second peaks, sustained averages, host totals and voice separately. | Compare silent and simultaneous speech. Use bounded deltas, explicit spawn records and periodic repair. Never hide humans differently from neighbours to save traffic. |
| Soak | Ten consecutive full draws and a 45-minute run with joins, exits and speech. | No crashes, repeating exceptions, retained microphones or rising live entity counts. Compare memory after warm-up and after teardown. Explain any sustained growth. |

### Why the extreme draw matters

With 11 humans and 74 neighbours the host handles **85 pedestrians plus one bird**. For scale, 74 moving NPCs at an assumed 16 bytes each and 10 updates/s would add about 11.6 KiB/s per listener before headers, corrections and events. If 11 guests each receive 160 KiB/s the host sends about 1.72 MiB/s. Measure the actual Steam traffic before promising capacity.

The [previous transport trial](../../NETWORKING.md) saw a 67.1 KiB/s peak down per guest with synthetic voice. It did not carry this shared crowd. If the combined run fails, optimise and repeat or explicitly revise the allowed roster and retest every boundary.

## Balance and usability

Run a first uncoached session with five friends. Give them only the packaged guide. Watch what they do before explaining the controls. Rotate who hosts and who hunts. Record how often the decisive clue was a player choice, a technical tell or a lucky guess.

### Proposed playtest set

| Trial | Procedure | Decision it supports |
| --- | --- | --- |
| Learn the game | Ask each of five new testers to join, identify their goal, perform one action, explain the result and rematch. | Aim for four of five without coaching. If they stall, fix the prompt or sign and repeat with fresh players. |
| Detect a tell | Show 20 shuffled, silent, matched pedestrian clips, half player-controlled. Match outfits, actions and distance. Ask for the clue behind each guess. | Investigate 15 or more correct guesses or any reproducible label, jitter, speed, collision or prop tell. Remove it before tuning roles. |
| Hunting strategy | At 5 and 12 players, alternate random attacks with deliberate tracking. Compare the default limit with unlimited. Repeat each combination three times, rotating birds. | These 24 exploratory rounds should reveal whether guessing beats observation or multiple birds can alternate through penalties. Expand the sample before claiming balance. |
| Camouflage | Repeat the same route at 8 players and two birds. Try watching arrivals, tracking around a rack and waiting under one tree. Play three times with voice off and three with voice on. | If cover is permanent, change sightlines or rotation. If outfits never help, increase foot traffic at racks. Compare how often speaking breaks cover. |
| Task pressure | Review every queue and list. Compare completion and survival by station, route and roster. Check the last minute for idle hiding. | If everyone funnels to one stop, tune wait, spacing or assignment first. Keep a second mailbox or extra objective as a later experiment. |

### Evidence to keep

For each round record build, seed, split, limit, times, role outcomes, task starts and cancellations, waits, hits, misses, innocent kills, attack intervals, time under cover, switches and reacquisition. Note performance spikes beside questionable impacts. Use anonymous test IDs. Never retain real voice content.

Ask the bird “What made you commit?” Ask the human “Which errand made you leave cover?” Ask both “Why did that round end?” Change one variable at a time, repeat matched seeds and log the before and after counts. Treat inconclusive results as open questions.

## Release decision

A new group must be able to finish a match and start another without help. Use this as a sign-off sheet on the candidate commit. Each box requires evidence. An unchecked item is outstanding work.

### Candidate checklist

- [ ] **Round.** T1 to T4 pass for the four lists, three contact outcomes, four endings, simultaneous events and both limit modes. The example crossing is reproducible from both sides.
- [ ] **Deception.** No player-only outfit, pose, sound, label or movement tell. All six awnings, three racks and shared queues work. No inaccessible task, permanent cover exploit or forced replay of a completed task.
- [ ] **Connection.** T5, T6 and N1 to N6 pass. Attach proof of two different Steam friends on separate PCs using real microphones. Include 12-player stress results and identify any simulated clients.
- [ ] **Presentation.** Check hand contacts, warning lead time, captions, no-audio play, readability, input recovery, both resolutions and all volume controls. Confirm roles are understandable without coaching.
- [ ] **Stability.** Meet the agreed performance and capacity thresholds. Complete the soak and rematch run. Record failures, fixes and retests on the same candidate.
- [ ] **Package.** Extract the regular Windows x64 build on a clean PC. Include the executable with its complete data and support files, Steam and Opus runtimes, [third-party notices](../../Assets/StreamingAssets/ThirdPartyNotices.txt), art and sound credits, controls, host instructions, known issues and version.
- [ ] **Distribution.** Record the intended Steam App ID and access route privately. Keep credentials, local App ID files, logs, test overrides and diagnostic players out of the deliverable. A public release needs a separate distribution decision.
- [ ] **Review.** Record commit, queue snapshot, machine matrix, outcomes and remaining limits. Verify CI, resolved threads and current independent approval for each change. Keep the last known good package for rollback.

### Stop or ship

Block release for crashes, inability to join or replay, divergent worlds or winners, identity leaks, duplicated credit, stuck queues, a missing warning channel or stuck microphone capture. Reproduce, fix and rerun the failing case plus a full match. Accept a cosmetic defect only with a documented impact and follow-up.

**Evidence record** · Build and commit / queue request and snapshot / host and guest hardware / accounts or fixture / seed and split / test ID / expected and observed / pass or block / evidence link / owner and retest.

## Documentation phase

### Goal

Give the team a plan for one complete, replayable Steam match in El mercado. Implementation, playtesting and release are future work.

### Dependencies and shared assets

The design, movement, art, crowds, maps and Steam playtests are the inputs. This phase only changes this plan and the README link. It reserves no Unity assets, package files or settings.

### Phase 1 Multiplayer production plan

- **Owner.** Kratso (Codex) on `feature/37-1-multiplayer-mvp` for [issue #37](https://github.com/Kratso/DecGameJam/issues/37).
- **Expected files.** `docs/features/multiplayer-mvp.md` and `README.md`.
- **Acceptance.** A teammate can distinguish existing work from proposals, follow both roles through a rematch, cost the first playable slice and find an observable check for every release requirement.
- **Verification.** Run `python tools/check_repository.py`, check links and images, and trace the example round, roster limits, delivery dependencies and test cases. The gameplay checks describe future evidence.
- **Reviewer reproduction.** Open the plan from the README. Follow the market route from both views. Change the outcome to a last-human hit, an innocent at the limit and a timeout. Find who builds the shared queue, who makes the warning legible and how a second PC tests both.

### References for implementation

| Work | Where to start |
| --- | --- |
| Rules and movement | [Original game design](palomas.md), [controls](player-movement.md), [market layout](map-layouts.md) and [interaction markers](../../Assets/HumanosVsPalomas/Runtime/MarketLayout.cs). |
| Multiplayer | [Steam playtest](steam-multiplayer.md), [network decisions and prior results](../../NETWORKING.md), [session](../../Assets/HumanosVsPalomas/Runtime/Multiplayer/PlazaSession.cs), [voice](../../Assets/HumanosVsPalomas/Runtime/Voice/ProximityVoice.cs) and [dive motor](../../Assets/HumanosVsPalomas/Runtime/PigeonMotor.cs). |
| Crowd and art | [Crowd guide](plaza-crowds.md), [crowd settings](../../Assets/HumanosVsPalomas/Runtime/Crowds/CrowdSettings.cs), [cast](market-neighbours.md), [clip list](character-animations.md), [model library](wooden-plazas.md) and [comparison build](wooden-playtest.md). The illustrations in this plan come from these project guides and the original design. |
| Team handoff | [Phase planning](../workflows/plan-phase.md), [Unity queue](../workflows/unity-queue.md), [Unity verification](../workflows/verify-unity.md), [PR review](../workflows/review-pr.md) and [team rules](../../AGENTS.md). |

For each implementation issue, use one writer per phase branch from current main. Reserve shared scenes, prefabs, settings or packages before editing. Preserve GUIDs and pair manifest and lock updates. Report the exact commit, checks, shared assets, blockers and next action on a draft PR. Get fresh approval from a teammate who did not implement the change. If the reviewer fixes it, the third teammate reviews. Squash-merge through GitHub after all checks pass and conversations are resolved.
