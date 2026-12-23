# NPC How-To: put walkers and customers in your scene

Five ready-made NPCs live in `Assets/_Pizzaer/Prefabs/Gameplay/`:
`NPC_Beach`, `NPC_Casual_2`, `NPC_Punk`, `NPC_Suit`, `NPC_Worker`.
They only differ in outfit. Each one can be a **Walker** (strolls around) or a **Customer** (stands at a house and takes the pizza).

The NPC prefabs belong to Viset (see [WORK_RULES.md](WORK_RULES.md) 1.5). Ask Viset if you need a change in the prefab itself.

## How to hook up

1. **Drag the prefab into the scene** from `Prefabs/Gameplay/`. Do **not** Unpack it (WORK_RULES 1.4).
2. **Place it** on the ground where you want it. Position and rotation are allowed overrides.
   - **Exception, pending the team's OK:** changing the **Role** (on `NPC`) and the Walker / Customer fields (below) on the scene copy is **not yet allowed** by WORK_RULES 1.4 rule 9, which permits only position, rotation and `houseNumber`. Agree it with the team before you push. A rule amendment has been proposed.
   - NPCs go into Town 2 by whoever is editing that scene.
3. **Pick the Role** on the `NPC` component: `Walker` (default) or `Customer`. The other behaviour switches itself off.
4. Follow the Walker or Customer list below.
5. **Press Play and watch the Console.** Any problem is logged as a warning that starts with `[NPC]`. See Troubleshooting.

### Walker

Walkers pick random points around where you placed them, pause now and then, and walk around walls, edges and the player.

| Field (on `NPC Walker`) | Default | Meaning |
|---|---|---|
| Radius | 6 | How far (m) it may wander from where you put it. World metres: it is **not** multiplied by the scale |
| Move Speed | 1.2 | Walk speed (m/s) for a scale-1 NPC. The real speed is this times the NPC's scale (see Scale below) |
| Patrol Path | empty | Optional. An object whose children are waypoints. See Patrol path below |
| Turn Speed | 200 | Turn speed (degrees/s) |
| Pause Chance | 0.5 | Chance (0 to 1) of stopping when it reaches a point |
| Pause Min Seconds / Pause Max Seconds | 1 / 4 | How long a pause lasts |
| Walk Clip Natural Speed | 1.32 | Speed the walk animation was made for. Leave it alone unless the feet slide |
| Use Fixed Seed / Fixed Seed | off / 0 | Advanced. Tick to make the walk repeat exactly (for tracking down a bug). Leave off normally |

Checklist:
- The ground must have a **collider** (road, terrain, floor). With no collider under it, it falls through and keeps being put back (see the warning in Troubleshooting). A Walker needs nothing else in the scene.
- Place it **on the surface it should roam**. It only accepts ground up to about **1 m above** its start height. A rooftop or a high balcony is ignored.
- Spawn at least **0.6 m away from walls**, or it may start stuck.
- Keep its spot and `radius` **away from the shop and house zones**, so it does not stroll through the player's delivery spots.
- Walkers route around the player. They do not push. Walkers and the player block each other, so a walker may wait or step aside when you stand in its way.

**Scale (Town 2 uses 0.3).** Movement is scaled by the NPC's `lossyScale.y`: walking speed, the distances it looks ahead, how close counts as "arrived", and the step height it can climb all shrink with the NPC, so a 0.3-scale walker walks at 0.3 x Move Speed. At scale 1 nothing changes. **Radius** is the exception: it is in world metres, so set it for the area you want, not for the NPC's size.

**Patrol path (optional).** Instead of wandering, a walker can follow a fixed route.

1. Make an empty object (for example `Path_Walker_1`) and add child objects as waypoints. Only their order in the Hierarchy matters.
2. Drag the empty parent into **Patrol Path** on the walker.
3. Press Play.

Rules:
- Needs **at least 2 child waypoints**. With fewer it logs a warning and wanders as before.
- The walker visits the waypoints **in order and loops** (last goes back to the first). For a there-and-back walk, **list the points back again** (A, B, C, B).
- Waypoint positions are **read once at Start**. Moving a waypoint during Play does nothing.
- There is **no leash**: a patrolling walker may go as far as the path goes, and Radius is ignored.
- Put waypoints on the walkable ground (sidewalk, crosswalk). At 0.3 scale keep each waypoint and the straight line between waypoints **at least 0.18 m from walls**, or the walker will count it as blocked.
- Select the walker to see the **gizmos**: yellow line and spheres along the path (the first waypoint has the bigger sphere).
- If a leg is blocked (a wall, the player, or another walker) the walker steps aside and retries. After **3 blocked attempts on the same leg** it gives up, goes back to its last waypoint (or retries the current waypoint if none has been reached yet) and logs `[NPC] <name> patrol leg blocked (waypoint N); going back to waypoint M.` A blocked leg that keeps repeating means a waypoint is too close to a wall.

### Customer

A customer waits near a house. When the player delivers the pizza there, it takes the pizza, turns to the player, waves once, and keeps holding the pizza.

| Field (on `NPC Customer`) | Default | Meaning |
|---|---|---|
| Zone Override | empty | The house's zone (`Zone_House_<n>`). Leave empty to auto-find |
| Max Zone Distance | 8 | Auto-find only looks this far (m, flat, height ignored) for a House zone |
| Take Distance | 1 | Pizza counts as delivered if it lands this close (m) to the zone's Drop Spot |
| Turn Speed | 240 | Turn speed towards the player (degrees/s) |

Checklist:
- Put it **on the ground**. Customers have **no gravity**, so they stay exactly at the height you place them.
- **Town 2:** customers stand on the **sidewalk**, at its top (y about 0.52), about **0.8 m from the house's Drop Spot**, facing the street. The delivery check only measures pizza-to-Drop-Spot distance, so keep them on the open side of the Drop Spot (not against a pole or the house wall).
- Place it **within about 8 m of the house's Drop Spot** and rotate it to face the door or the street. It turns to the player when it takes the pizza.
- Auto-find only sees **active** House zones. If the zone is inactive, or the house is further than 8 m, or two houses are close together, **drag `Zone_House_<n>` into Zone Override**.
- The zone's Pizza field must hold the **shared pizza** (the same one the shop picks up). In Town 2 the level setup tool (`Tools/PIZZAER/Setup Town 2 Level`) creates `Zone_House_1..5` and the shop zone and assigns the pizza; Town already has it set in the scene. Only hand-made sandboxes need it set by hand.
- The customer **keeps the pizza** until the player picks up the next one at the shop. That is normal.
- **Do not destroy** a Customer while it holds the pizza. The shared pizza would go with it.
- **Do not parent props** (hats, signs) to the `PizzaHoldPoint` child. Anything under it is treated as the pizza and puts the arms in the holding pose.
- On the **last delivery** the customer does take the pizza, but does not turn or wave: the win screen sets `Time.timeScale` to 0 before it can. That is expected.

### A Customer needs in the scene

- A player (`PlayerMovement`) and a `Core_GameManager`.
- A `Zone_Shop` and a House zone with its **Drop Spot** set.
- The **Pizza** field of both zones set to the one shared pizza.

Easiest check: Town 2, where the setup tool already made all of this. A hand-made sandbox needs it built by hand.

Example of a working Customer: Role = Customer, Zone Override = `Zone_House_<n>` (or empty), and that zone's Pizza = the shared pizza.

## Test in your own sandbox

Do not test in `Town.unity` or someone else's sandbox (WORK_RULES 1.5). **Drag** the prefab into your own `Sandbox_<Name>` scene, check the checklist above, press Play.

**Owner only:** the `Pizzaer/Setup Viseth ...` menu items (Walker Test, Customer Test, Pizza) are for Viset. **Do not run them.** Each one opens `Sandbox_Viseth.unity` in single mode with no save prompt, so it would drop unsaved changes in the scene you have open.

## Rebuilding the prefabs (owner only)

`Pizzaer/Build NPC Prefabs` recreates all five prefabs from the models in `Models/Player/NPC/`. It is safe to run again: the same files are rewritten, so nothing changes in git.

- Hand edits to the `NPC_*` prefabs are **overwritten**. Change the builder instead.
- The animator `Models/Player/NPC/NPC_Base.controller` is only rewritten when it is missing or out of date. When it is rewritten, its parameters, states and transitions are **replaced**, so do not hand-edit them.
- After a rebuild, scene copies stay linked to the prefab (the files keep their GUIDs).

## Troubleshooting

Look for the text in the Console.

| Warning contains | What it means | Fix |
|---|---|---|
| `has no Animator in its children; it will move without animation` | A Walker has no Animator under it | Use an untouched prefab; the Animator is on the child `Model` |
| `fell below the ground and was put back at its start position` | It dropped 5 m below its start | Check there is ground collider under its roam area |
| `has no PizzaHoldPoint; it cannot take a pizza` | The child `PizzaHoldPoint` is missing | Re-drag the prefab; never delete that child |
| `found no active House zone within 8 m` | No active House zone near it | Move it closer, activate the zone, or set Zone Override |
| `zone <name> has no Pizza set, so the delivery can't be detected` | The zone has an empty Pizza field | Assign the shared pizza to the zone |
| `has no Animator in its children; it takes the pizza without waving` | A Customer has no Animator under it | Use an untouched prefab |
| `patrol path '<name>' needs at least 2 child waypoints` | The Patrol Path object has 0 or 1 children | Add waypoints, or clear the field to wander |
| `patrol leg blocked` | A walker was blocked 3 times on one leg and went back to its last waypoint | Move the waypoint away from walls (at least 0.18 m at 0.3 scale) or off the player's usual spot |
| `NPCHoldPose is missing a hold point or arm bone; no hold pose` | The prefab's arm references are broken | Ask Viset to run `Pizzaer/Build NPC Prefabs` |

Other symptoms:
- **Walker stands still / jitters:** check Role is set to Walker, ground collider, walls closer than 0.6 m, and ground height (see Walker checklist).
- **Customer ignores the delivery:** no warning means the pizza landed more than Take Distance from the drop spot, or it was the wrong house. Check the zone's Drop Spot.

Asset credit for the NPC models is in the root [README.md](../README.md) under **Asset Use**.
