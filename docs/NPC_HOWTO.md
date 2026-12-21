# NPC How-To: put walkers and customers in your scene

Five ready-made NPCs live in `Assets/_Pizzaer/Prefabs/Gameplay/`:
`NPC_Beach`, `NPC_Casual_2`, `NPC_Punk`, `NPC_Suit`, `NPC_Worker`.
They only differ in outfit. Each one can be a **Walker** (strolls around) or a **Customer** (stands at a house and takes the pizza).

The NPC prefabs belong to Viset (see [WORK_RULES.md](WORK_RULES.md) 1.5). Ask him if you need a change in the prefab itself.

## How to hook up

1. **Drag the prefab into the scene** from `Prefabs/Gameplay/`. Do **not** Unpack it (WORK_RULES 1.4).
2. **Place it** on the ground where you want it. You may change position and rotation. Two more things are fine to change on the scene copy, because they are made for it: the **Role** on the `NPC` component, and the Walker / Customer fields listed below.
3. **Pick the Role** on the `NPC` component: `Walker` (default) or `Customer`. The other behaviour switches itself off.
4. Follow the Walker or Customer list below.
5. **Press Play and watch the Console.** Any problem is logged as a warning that starts with `[NPC]`. See Troubleshooting.

### Walker

Walkers pick random points around where you placed them, pause now and then, and walk around walls, edges and the player.

| Field (on `NPC Walker`) | Default | Meaning |
|---|---|---|
| `radius` | 6 | How far (m) it may wander from where you put it |
| `moveSpeed` | 1.2 | Walk speed (m/s) |
| `turnSpeed` | 200 | Turn speed (degrees/s) |
| `pauseChance` | 0.5 | Chance (0 to 1) of stopping when it reaches a point |
| `pauseMinSeconds` / `pauseMaxSeconds` | 1 / 4 | How long a pause lasts |
| `walkClipNaturalSpeed` | 1.32 | Speed the walk animation was made for. Leave it alone unless the feet slide |

Checklist:
- The ground must have a **collider** (road, terrain, floor). No collider means it thinks there is no ground and stays near home.
- Place it **on the surface it should roam**. It only accepts ground up to about **1 m above** its start height. A rooftop or a high balcony is ignored.
- Spawn at least **0.6 m away from walls**, or it may start stuck.
- Keep its spot and `radius` **away from `InteractZone` areas** (shop and houses), so it does not stroll through the player's delivery spots.
- Walkers route around the player. They do not push.

### Customer

A customer waits near a house. When the player delivers the pizza there, it takes the pizza, turns to the player, waves once, and keeps holding the pizza.

| Field (on `NPC Customer`) | Default | Meaning |
|---|---|---|
| `zoneOverride` | empty | The house's `Zone_House`. Leave empty to auto-find |
| `maxZoneDistance` | 8 | Auto-find only looks this far (m) for a House zone |
| `takeDistance` | 1 | Pizza counts as delivered if it lands this close (m) to the zone's drop spot |
| `turnSpeed` | 240 | Turn speed towards the player (degrees/s) |

Checklist:
- Put it **on the ground**. Customers have **no gravity**, so they stay exactly at the height you place them.
- Place it **within about 8 m of the house's `Zone_House`** and rotate it to face the door or the street. It turns to the player when it takes the pizza.
- Auto-find only sees **active** House zones. If the zone is inactive, or the house is further than 8 m, or two houses are close together, **drag the `Zone_House` object into `Zone Override`**.
- The zone's `pizza` field must hold the **shared pizza** (the same one the shop picks up).
- The customer **keeps the pizza** until the player picks up the next one at the shop. That is normal.
- **Do not destroy** a Customer while it holds the pizza. The shared pizza would go with it.
- **Do not parent props** (hats, signs) to the `PizzaHoldPoint` child. Anything under it is treated as the pizza and puts the arms in the holding pose.
- On the **last delivery** the customer does not turn or wave. The win screen freezes time (`Time.timeScale = 0`) first. That is expected.
- Customers rely on the `InteractZone` firing `onInteracted` right after the pizza is dropped. Don't change that order in `InteractZone`.

## Test in your own sandbox

Do not test in `Town.unity` or someone else's sandbox. Copy the prefab into your own `Sandbox_<Name>` scene, check the checklist above, press Play.

`Sandbox_Viseth` already has a working example (a `WalkerTest` object with two walkers, a `CustomerTest` object with two customers). Its menu items belong to the owner and change only that scene:

- `Pizzaer/Setup Viseth Walker Test`
- `Pizzaer/Setup Viseth Customer Test`
- `Pizzaer/Setup Viseth Pizza`

Each one does nothing the second time. Open the scene and look at the customers' fields as a model.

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
| `found no active House zone within 8 m` | No active House zone near it | Move it closer, activate the zone, or set `Zone Override` |
| `zone <name> has no Pizza set, so the delivery can't be detected` | The `Zone_House` has an empty `pizza` field | Assign the shared pizza to the zone |
| `has no Animator in its children; it takes the pizza without waving` | A Customer has no Animator under it | Use an untouched prefab |
| `NPCHoldPose is missing a hold point or arm bone; no hold pose` | The prefab's arm references are broken | Ask Viset to run `Pizzaer/Build NPC Prefabs` |

Other symptoms:
- **Walker stands still / jitters:** check ground collider, walls closer than 0.6 m, and ground height (see Walker checklist).
- **Customer ignores the delivery:** no warning means the pizza landed more than `takeDistance` from the drop spot, or it was the wrong house. Check the zone's `dropSpot`.

Asset credit for the NPC models is in the root [README.md](../README.md) under **Asset Use**.
