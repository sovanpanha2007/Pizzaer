# 🍕 Pizzaer

> A 3D third-person pizza delivery game. Take pizzas from Grandpa Lim's shop to 5 customers before the shift timer runs out.

Made with **Unity 6 (6000.3.8f1)** and the **Universal Render Pipeline (URP)** by a team of 4.

## Project Overview

**PIZZAER: Grandpa Lim's Opening Day Rush** is a 3D arcade, time-management and pizza delivery game. It is the final project for the **Game Development** course at the Cambodia Academy of Digital Technology (CADT), taught by **Dr. VA Hongly**.

| | |
|:---|:---|
| **Engine / language** | Unity 6 (6000.3.8f1), C# |
| **Platform** | Windows PC |
| **Perspective** | Third-person, behind the player |
| **Levels** | Two maps, each one a separate level |
| **Audience** | Players aged 10 and above, especially casual players who like short, fast arcade games |

**Objectives**

- Build a complete, playable game with a main menu, two levels and result screens.
- Give each level a delivery goal with a time limit, and add time for each delivery.
- Apply the Unity and C# skills from the course.

**Scope**

| Included | Not included |
|:---|:---|
| Two maps as two separate levels | Pause menu |
| Delivery objective and shift timer | Traffic system (traffic AI) |
| Fixed delivery destinations | Random delivery destinations |
| Time bonus for each delivery | |
| Customer NPCs | |
| Win and Lose screens | |
| Main menu and level select | |
| Background music and sound effects | |

---

## Table of Contents

0. [Project Overview](#project-overview)
1. [Story](#story)
2. [Gameplay](#gameplay)
3. [Levels and Orders](#levels-and-orders)
4. [Game Flow](#game-flow)
5. [Scenes](#scenes)
6. [Game Architecture](#game-architecture)
7. [Project Structure](#project-structure)
8. [How to Play](#how-to-play)
9. [Testing and Results](#testing-and-results)
10. [Team Roles](#team-roles)
11. [Asset Use](#asset-use)
12. [Project Docs](#project-docs)
13. [Project Demo](#project-demonstration-video)

---

## Story

**Grandpa Lim's Pizza Shop** is finally open! But on the first day, the delivery boy suddenly quits. You are the only helper left to deliver the pizzas.

Take orders from **Chef Lim**, complete five deliveries, and help save the shop's big day.

---

## Gameplay

### Core loop

1. Follow the floating marker to the pizza shop and press **E** to pick up a pizza.
2. Chef Lim tells you where to go, and the marker moves to that customer's house.
3. Reach the house and press **E** to deliver. The customer takes the pizza, turns to you and waves.
4. You earn cash and extra time, and the marker points back to the shop.
5. Deliver all 5 orders before the clock reaches zero.

### Rules

| Rule | Details |
|:---|:---|
| **Shift timer** | Each shift starts at **3:00**. The timer turns red and pulses in the last 15 seconds. |
| **Time bonus** | Each delivery adds **+15 seconds**, except the last one, which ends the shift. |
| **Reward** | Each delivery pays **$10**. |
| **One pizza at a time** | If you try to take a second one, Chef Lim says: *"You already have a pizza. Go deliver it!"* |
| **Wrong house** | You keep the pizza and hear an error sound. You lose no money or time. |
| **Win** | Deliver all 5 pizzas. Your money carries over to the next level. |
| **Lose** | The timer runs out. You can retry the level with the money you had when it started. |

### Main features

- **Third-person movement:** camera-relative walking and running, with a mouse-controlled orbit camera.
- **Delivery marker:** a spinning 3D pin above your next stop.
- **HUD:** current mission, deliveries done, money, shift time, carry status and the **E** prompt.
- **Customers:** one at each house. They take the pizza from you and hold it.
- **Townspeople:** walkers follow patrol paths around each town and step around obstacles.
- **Dialogue and sound:** lines from Chef Lim and the customers, a typewriter story screen, music and sound effects.

---

## Levels and Orders

### Level 1: Town

| Order | Destination | Pizza | Reward |
|:---:|:---|:---|:---:|
| 1 | House #1 | Cheese | $10 |
| 2 | House #2 | Pepperoni | $10 |
| 3 | House #3 | Pepperoni | $10 |
| 4 | House #4 | Pepperoni | $10 |
| 5 | House #5 | Pepperoni | $10 |
| | | **Total** | **$50** |

### Level 2: Town 2

| Order | Destination | Customer | Pizza | Customer says | Reward |
|:---:|:---|:---|:---|:---|:---:|
| 1 | Hospital | Hospital Reception | Cheese | *"Thanks! The night shift is saved."* | $10 |
| 2 | Riverside House | Maya | Pepperoni | *"Extra pepperoni, just how I like it!"* | $10 |
| 3 | Corner Apartment | Ravi | Veggie | *"Veggie pizza? You're a lifesaver."* | $10 |
| 4 | Blue Townhouse | The Kims | Hawaiian | *"Pineapple debate settled. Thank you!"* | $10 |
| 5 | Hillside House | Grandma Rose | Meat Lovers | *"Still warm! Bless you, dear."* | $10 |
| | | | | **Total** | **$50** |

Playing both levels in a row earns **$100**.

---

## Game Flow

### Screens

```mermaid
flowchart TD
    Title[Title screen] -->|Play| Levels[Level select]
    Title -->|Quit| Close([Game closes])
    Levels -->|Back| Title
    Levels -->|Level 1 or Level 2| Story[Story screen]
    Story -->|Start| Shift[Play the shift]
    Shift -->|5 pizzas delivered| Win[Shift Complete]
    Shift -->|Time runs out| Lose[Shift Over]
    Win -->|"Level 1: Next Shift, keeps money"| L2[Level 2]
    Win -->|"Level 2: Play Again, money resets"| L1[Level 1]
    Lose -->|Retry| Same[Same level]
    Win -->|Main Menu| Title
    Lose -->|Main Menu| Title
```

### One shift

```mermaid
stateDiagram-v2
    state "Go to the shop" as ToShop
    state "Carry the pizza to the customer" as Carry
    state "Pizza delivered" as Delivered
    state "Shift Complete" as Win
    state "Shift Over" as Lose

    [*] --> ToShop: Timer starts at 3:00
    ToShop --> Carry: Press E at the shop
    Carry --> Delivered: Press E at the right house (+$10)
    Delivered --> ToShop: Orders left (+15 s)
    Delivered --> Win: 5th order done
    ToShop --> Lose: Time runs out
    Carry --> Lose: Time runs out
```

---

## Scenes

All scenes are in `Assets/_Pizzaer/Scenes/`.

### Scenes in the game

| Build index | Scene | What it contains |
|:---:|:---|:---|
| 0 | `GameMenu.unity` | Title, level select and story screens, plus the audio manager that stays loaded during play |
| 1 | `Town.unity` | **Level 1:** main road, roundabout, garden, the pizza shop, 5 houses, 5 customers and 5 walkers |
| 2 | `Town 2.unity` | **Level 2:** a denser city with a hospital, apartments, shops, parked cars, 5 customers and 5 walkers |

### Development scenes

These are in `Scenes/Sandbox/` and are not part of the build.

| Scene | Purpose |
|:---|:---|
| `Main.unity` | Early version of the level, used to assemble the environment |
| `Sandbox_Panha.unity` | Testing orders and the delivery manager |
| `Sandbox_Soth.unity` | Testing UI and audio |
| `Sandbox_Viseth.unity` | Testing movement, the camera, zones and NPCs |

---

## Game Architecture

`DeliveryManager` runs each level. Trigger zones tell it what the player did, and it updates the timer, UI, marker, audio and saved money.

```mermaid
flowchart LR
    subgraph World[Player and world]
        Player[PlayerMovement]
        Zone[InteractZone]
        Pizza[PizzaPickUp]
        Customer[NPCCustomer]
        Walker[NPCWalker]
    end

    subgraph Core[Core]
        DM[DeliveryManager]
        Orders[DeliveryOrder list]
        Progress[LevelProgress]
    end

    subgraph Feedback[Timer and feedback]
        Timer[ShiftTimer]
        HUD[HUDManager]
        UI[UIManager]
        Marker[TargetMarker]
        Audio[AudioManager]
    end

    Player -->|enters| Zone
    Zone -->|pick up or drop| Pizza
    Zone -->|E pressed| DM
    Zone -->|onInteracted event| Customer
    Customer -->|takes| Pizza
    Orders --> DM
    DM -->|saves money| Progress
    DM -->|adds time| Timer
    Timer -->|time's up event| DM
    Timer -->|clock| HUD
    DM -->|mission, prompt| HUD
    DM -->|dialogue, results| UI
    DM -->|next stop| Marker
    DM -->|sound effects| Audio
```

`NPCWalker` runs on its own and is not part of the delivery loop.

### What each script does

| Area | Script | Responsibility |
|:---|:---|:---|
| **Core** | `DeliveryManager` | Tracks the current order, carrying state, money, win and lose |
| | `DeliveryOrder` | Data for one order: house, pizza, customer, line and reward |
| | `LevelProgress` | Keeps money between levels and restores it after a failed shift |
| | `LevelDefinition` | Level settings stored in the scene for editor use |
| **Gameplay** | `PlayerMovement` | Walking, running, gravity and player animation |
| | `InteractZone` | Detects the player at the shop or a house and handles **E** |
| | `PizzaPickUp` | Attaches the pizza to a hand or drops it at a house |
| | `ShiftTimer` | Counts down the shift and adds bonus time |
| | `TargetMarker` | Moves, spins and bobs the marker |
| **NPCs** | `NPC` | Sets the role: Walker or Customer |
| | `NPCWalker` | Wandering or patrol paths, with raycasts to avoid obstacles |
| | `NPCCustomer` | Takes the delivered pizza, turns to the player and waves |
| | `NPCHoldPose` | Poses the arms while a character holds the pizza |
| | `NPCLogic`, `NPCStuckDetector` | Shared calculations and stuck detection |
| **UI** | `HUDManager` | Mission, counter, money, timer, status and prompt |
| | `UIManager` | Dialogue box and result screens |
| | `MainMenu` | Title, level select and story screens |
| | `TypewriterEffect` | Types out the story text |
| **Audio** | `AudioManager` | Plays music and sound effects across scenes |

### Design choices

- **Same code for every level.** Orders, shop name and the next scene are set in the Inspector, so a new level needs no new delivery code.
- **Zones send events.** Customers listen to their house zone, so they work without changes to `DeliveryManager`.
- **NPCs scale with their size.** Movement and obstacle checks follow the character's scale, because Town 2 is a miniature city with characters at 0.3 scale.

---

## Project Structure

```
Pizzaer/
├── Assets/
│   ├── _Pizzaer/            Our work
│   │   ├── Art/             UI sprites
│   │   ├── Audio/           Music and sound effects
│   │   ├── Editor/          Unity editor tools for setting up levels and NPCs
│   │   ├── Materials/
│   │   ├── Models/          Characters, buildings, roads and props
│   │   ├── Prefabs/         Core, Environment, Gameplay (NPCs) and Player
│   │   ├── Scenes/          Game scenes and sandboxes
│   │   └── Scripts/         Core, Gameplay, UI and Audio
│   ├── Floreswa/            Asset Store character pack
│   ├── Mid Moon Studio/     Asset Store city pack used in Town 2
│   └── TextMesh Pro/
├── docs/                    Team documentation
├── install/                 Windows build and demo video
├── Packages/
└── ProjectSettings/
```

---

## How to Play

### Run in Unity (latest version)

1. Open the project in **Unity Hub** with **Unity 6000.3.8f1**.
2. Open `Assets/_Pizzaer/Scenes/GameMenu.unity`.
3. Press **Play**.

Start from `GameMenu`. The audio manager loads there, so opening `Town` directly plays without sound.

### Run the Windows build

**Easiest:** download [`Pizzaer-v1.0-windows.zip`](https://github.com/sovanpanha2007/Pizzaer/releases/tag/v1.0) from the Releases page, unzip it and run `Pizzaner.exe` on 64-bit Windows 10 or 11.

The same build is in `install/Pizzaner.exe`. It is from 2026-12-27 and has the menu, Level 1 (Town) and Level 2 (Town 2) with the shift timer and NPCs. Its files are stored with Git LFS, so clone with Git LFS installed (`git lfs install`). "Download ZIP" on GitHub does not include them.

### Controls

| Input | Action |
|:---:|:---|
| <kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd> | Walk |
| <kbd>Left Shift</kbd> (hold) | Run |
| Mouse | Look around |
| <kbd>E</kbd> | Pick up or deliver a pizza |
| Left click | Use menu buttons, or skip the story typing effect |

### Demo video

The video shows the current version: [watch on Google Drive](https://drive.google.com/file/d/1a5bSoDmktIrWIJx09opfZORUDKcxh5IK/view?usp=sharing) or open `install/demo/Pizzare Demo.mp4`.

---

## Testing and Results

The four team members playtested the game internally. No players outside the team tested it, so this README has no outside feedback. The team did not record performance numbers such as frame rate.

**Result:** a playable Windows build ([Release v1.0](https://github.com/sovanpanha2007/Pizzaer/releases/tag/v1.0), also in `install/Pizzaner.exe`) with a main menu, level select, two delivery levels, a shift timer with a time bonus, customer NPCs, Win and Lose screens, music and sound effects.

| Town 2 HUD | Shift Complete | Shift Over |
|:---:|:---:|:---:|
| ![Town 2 HUD](docs/screenshots/town2-hud.png) | ![Win screen](docs/screenshots/town2-win.png) | ![Lose screen](docs/screenshots/town2-fail.png) |

**Bugs and fixes**

| Bug | Fix |
|:---|:---|
| The player character changed scale when Play Mode started. | Resolved by the team. |

### Limitations

- The game has no pause menu.
- The game has no traffic system, so the town has no moving hazards.
- Delivery destinations are fixed, so replay variety is limited.
- Only the four team members tested the game.

### Future Improvements

These are ideas, not finished work.

- Add a pause menu.
- Add a traffic system.
- Add random delivery destinations.
- Test the game with players outside the team.

---

## Team Roles

| Member | Role | Responsibilities | Main files |
|:---|:---|:---|:---|
| **Panha**<br>[sovanpanha2007](https://github.com/sovanpanha2007) | Team lead and core systems (Team Leader / Programmer) | Planning and documentation, delivery and order system, money and win logic, result screens | `Scripts/Core/`<br>`Scripts/UI/UIManager.cs`<br>`Prefabs/Core/` |
| **Dina**<br>[dina-seng](https://github.com/dina-seng) | Level builder, integrator and builds (Designer) | Town and Town 2, environment prefabs, HUD and shift timer, level setup tools, merging and the Windows build | `Scenes/Town.unity`<br>`Scenes/Town 2.unity`<br>`Prefabs/Environment/`<br>`Scripts/UI/HUDManager.cs`<br>`Scripts/Gameplay/ShiftTimer.cs` |
| **Viseth**<br>[lancd](https://github.com/lancd) | Gameplay and mechanics (Game Mechanic) | Player movement and camera, interaction zones, pizza pickup, marker, walker and customer NPCs | `Scripts/Gameplay/`<br>`Prefabs/Player/`<br>`Prefabs/Gameplay/` |
| **Soth**<br>[PSoth911](https://github.com/PSoth911) | UI, audio and story (Designer) | Story and dialogue, menu and UI design, typewriter effect, music and sound effects | `Scenes/GameMenu.unity`<br>`Scripts/Audio/`<br>`Scripts/UI/TypewriterEffect.cs`<br>`Art/UI/`, `Audio/` |

---

## Asset Use

Paths are inside `Assets/_Pizzaer/` unless they start with `Assets/`.

### Used in the current game

| Category | Asset | Author / source | License | Location |
|:---|:---|:---|:---:|:---|
| **Characters** | **Ultimate Modular Men Pack** (player: Casual Hoodie; NPCs: Beach, Casual, Punk, Suit, Worker) | Quaternius via [Poly Pizza](https://poly.pizza/) | CC0 | `Models/Player/Player/`<br>`Models/Player/NPC/` |
| **Navigation** | **Map Marker 📍** | Chris Ross ([Poly Pizza](https://poly.pizza/m/6ij4nru_NPh)) | [CC-BY 3.0](https://creativecommons.org/licenses/by/3.0/) | `Models/Map Marker 📍 by Chris Ross - 6ij4nru_NPh/` |
| **Environment** | **Low Poly Mini City** (Town 2) | Mid Moon Studio ([Unity Asset Store](https://assetstore.unity.com/packages/package/359972)) | [Asset Store EULA](https://unity.com/legal/as-terms) | `Assets/Mid Moon Studio/` |
| **Environment** | **City Kit (Roads)** | [Kenney](https://kenney.nl/assets/city-kit-roads) | CC0 | `Models/kenney_city-kit-roads/` |
| **Environment** | **City Kit (Suburban)** | [Kenney](https://kenney.nl/assets/city-kit-suburban) | CC0 | `Models/kenney_city-kit-suburban_20/` |
| **Environment** | **City Kit (Commercial)** | [Kenney](https://kenney.nl/assets/city-kit-commercial) | CC0 | `Models/kenney_city-kit-commercial_2 1.1/` |
| **Environment** | **City Kit (Industrial)** | [Kenney](https://kenney.nl/assets/city-kit-industrial) | CC0 | `Models/kenney_city-kit-industrial_2 1.0/` |
| **Props** | **Food Kit** (pizza and pizza box) | [Kenney](https://kenney.nl/assets/food-kit) | CC0 | `Models/Kenney_Food/` |
| **Props** | **Town Center**, **Traffic Barrier** | Quaternius via [Poly Pizza](https://poly.pizza/) | CC0 | `Models/` |
| **Props** | **Vehicle_Pickup**, **Character_Animated** (Town decoration) | Source not recorded | Not recorded | `Models/NPC/` |
| **UI** | **UI Pack**, **UI Pack - Adventure**, **Tiny City** | Kenney ([UI Pack](https://kenney.nl/assets/ui-pack), [Adventure](https://kenney.nl/assets/ui-pack-adventure)) | CC0 | `Art/UI/` |
| **Font** | **LiberationSans SDF** | Included with TextMeshPro | Included | `Assets/TextMesh Pro/` |
| **SFX** | **Interface Sounds**, **RPG Audio** (`SFX_Pickup`, `SFX_Deliver`, `SFX_Wrong`, `SFX_Click`) | Kenney ([Interface Sounds](https://kenney.nl/assets/interface-sounds), [RPG Audio](https://kenney.nl/assets/rpg-audio)) | CC0 | `Audio/SFX/` |
| **SFX** | **Music Jingles** (`SFX_Win`) | [Kenney](https://kenney.nl/assets/music-jingles) | CC0 | `Audio/SFX/` |
| **Music** | **Two Simple Game Music Loops** (`MUS_Menu`, `MUS_Town`) | qubodup ([OpenGameArt](https://opengameart.org/node/174263)) | CC0 | `Audio/Music/` |

### In the project, but not in the current levels

| Category | Asset | Author / source | License | Location |
|:---|:---|:---|:---:|:---|
| **Character** | **Food Worker** (the first player character) | J-Toastie ([Poly Pizza](https://poly.pizza/m/6cjgeTS8Pl)) | [CC-BY 3.0](https://creativecommons.org/licenses/by/3.0/) | `Models/Player/Food Worker by J-Toastie - 6cjgeTS8Pl/` |
| **Character** | **Adventurer** | Quaternius via [Poly Pizza](https://poly.pizza/) | CC0 | `Models/Player/Adventurer by Quaternius - 5EGWBMpuXq/` |
| **Character** | **Low Poly Character Pack** | Floreswa ([Unity Asset Store](https://assetstore.unity.com/packages/3d/characters/humanoids/low-poly-character-pack-357288)) | [Asset Store EULA](https://unity.com/legal/as-terms) | `Assets/Floreswa/` |
| **Vehicle** | **Vespa** | Jasmine Roberts via [Poly Pizza](https://poly.pizza/) | CC-BY | `Models/Player/Vespa.obj` |
| **Vehicle** | **Bike** | Poly by Google via [Poly Pizza](https://poly.pizza/) | CC-BY | `Models/Player/Bike.obj` |
| **Environment** | **Nature Kit** | Kenney ([OpenGameArt](https://opengameart.org/content/nature-kit)) | CC0 | `Models/Kenney_Nauture/` |
| **Props** | **Desk**, **Street T** | Quaternius via [Poly Pizza](https://poly.pizza/) | CC0 | `Models/` |
| **Props** | **Large Table** | Voxel_dev via [Poly Pizza](https://poly.pizza/) | CC0 | `Models/Large Table by Voxel_dev - gJ0mTnQw82/` |

---

## Project Docs

| Document | What it covers |
|:---|:---|
| [Quick start](docs/quick_start.md) | Setting up the project |
| [Work rules](docs/WORK_RULES.md) | File ownership, naming and pull requests |
| [GitHub guide](docs/GITHUB_GUIDE.md) | Working with branches |
| [Architecture](docs/ARCHITECTURE.md) | Technical design in more detail |
| [NPC how-to](docs/NPC_HOWTO.md) | Adding walkers and customers |
| [Story](docs/STORY.md) | Original story and dialogue script |
| [Architecture diagram](docs/architecture.drawio) | Current scene flow and script map (open in diagrams.net) |

The other files in `docs/` are the original 7-day plan and team rules. The game changed after that plan (it now has a timer, a Lose screen and a second level), so use this README for the final game.


## Project Demonstration Video  

Click Link Here: [LINK](https://drive.google.com/file/d/1a5bSoDmktIrWIJx09opfZORUDKcxh5IK/view?usp=sharing)
