<div align="center">

# 🦌 Deer & Wolf Simulator 🐺

### Build an ecosystem. Observe its inhabitants. Keep it alive.

A 3D nature simulation exploring how autonomous deer and wolves survive, compete, and coexist.

**3D Simulation · Ecosystem Management · Autonomous Animal AI**

[Overview](#overview) · [Gameplay](#gameplay) · [Animal AI](#animal-ai) · [Roadmap](#roadmap)

</div>

---

> **Project status — Design and planning**  
> This README describes the intended experience and proposed systems. Features and roadmap items are planned unless marked complete.

## Overview

Deer & Wolf Simulator is a single-player ecosystem management game in which the player establishes a habitat and watches its animals make their own decisions. Deer search for vegetation, gather in herds, and flee from predators. Wolves search for prey, form packs, and hunt to survive. Both species must satisfy their needs and reproduce to sustain their populations.

The player shapes the environment by purchasing and placing animals and resources. Once the ecosystem is running, the focus shifts to observation: identifying shortages, understanding population changes, and deciding when to intervene.

The central question is simple: **can the world you create sustain itself?**

| | Design |
| :--- | :--- |
| **Genre** | 3D nature simulation with strategy and idle progression |
| **Theme** | Predator–prey relationships and the balance of limited resources |
| **Player role** | Establish, observe, and adjust an ecosystem |
| **Core objective** | Support surviving, reproducing populations of both species |
| **Main AI component** | Individual deer and wolf agents with needs, perception, memory, and behavioral states |

## Gameplay

```mermaid
flowchart LR
    A[Place animals and resources] --> B[Let the ecosystem run]
    B --> C[Observe needs and populations]
    C --> D[Earn survival rewards]
    D --> E[Adjust the habitat]
    E --> B
```

Begin with a limited budget and decide how many animals to introduce and where to place resources. Run the simulation, inspect individual animals, and follow changes in the deer and wolf populations. Use earned currency to address shortages or expand the habitat.

Pause to examine a developing problem, or accelerate time to discover whether the ecosystem can survive with minimal intervention.

## Major Mechanics

### 🌿 Habitat and Resources

Purchase and place animals, vegetation patches, and water sources. Placement determines how far animals must travel and where they encounter one another. Grazing depletes vegetation, which regrows over time; permanent water sources keep the initial resource system manageable.

### ❤️ Survival and Life Cycles

Each animal tracks hunger, thirst, age, and health. Unmet needs eventually damage health, while age influences an animal's capabilities. Young, old, or unhealthy deer are more vulnerable to predators. Death and reproduction continually change the population.

### 🐺 Hunting and Escape

Hungry wolves select prey, pursue it, and attack when close enough. Deer detect nearby predators and flee toward reachable areas away from danger. Successful hunts leave a finite food supply; failed hunts consume time while the wolf's needs continue to increase.

### 🦌 Reproduction and Population Balance

Healthy adult animals can reproduce with an eligible nearby partner after a cooldown. Offspring must mature before reproducing. Too many deer can exhaust vegetation, while too many wolves can reduce prey faster than it is replaced.

### 🪙 Currency and Progression

Earn currency from milestones and periodic ecosystem success. Proposed recurring rewards consider the continued presence of both species and how well animals' needs are being met. Spend these rewards on additional animals or resources to support the habitat.

## Supporting Mechanics

| Feature | Purpose |
| :--- | :--- |
| **Pause and speed controls** | Inspect the present or observe long-term changes more quickly. |
| **Animal inspection** | View needs, health, age, group membership, and current behavior. |
| **Population graphs** | Follow births, deaths, and population changes over time. |
| **Event notifications** | Identify starvation, depleted vegetation, and other meaningful changes. |
| **Behavior indicators** | Make actions such as hunting, drinking, and fleeing easy to recognize. |
| **Placement previews** | Show the cost and validity of an addition before placing it. |

## Animal AI

The main AI system consists of two interacting agent types: **deer** and **wolves**. Each animal uses a proposed **finite-state machine** to select and carry out behaviors. Shared survival systems provide consistent rules, while species-specific priorities produce different responses to the same environment.

### Perception and Memory

Animals detect relevant resources, threats, and other animals within a limited radius. Visibility can be blocked by terrain. Agents remember recently discovered food and water locations, and wolves briefly remember the last observed position of fleeing prey.

These limits allow animals to search, lose targets, and react to local conditions without knowing everything on the map.

### Deer Behavior

Deer prioritize immediate safety, followed by urgent survival needs. When their needs are met, they can seek a mate, rejoin their herd, or explore nearby areas.

| State | Behavior | Typical transition |
| :--- | :--- | :--- |
| **Wander / Herd** | Explore locally and remain near other deer without crowding. | Food, water, a mate, or danger becomes relevant. |
| **Seek Food / Graze** | Travel to vegetation and eat until sufficiently fed. | The patch empties, hunger is satisfied, or a wolf appears. |
| **Seek Water / Drink** | Travel to a known water source and drink. | Thirst is satisfied or danger interrupts. |
| **Flee** | Move toward a reachable location away from detected wolves. | No threat is detected for a short safety period. |
| **Seek Mate / Reproduce** | Approach an eligible partner when reproduction conditions are met. | Reproduction completes, eligibility changes, or danger appears. |

Fleeing interrupts ordinary activities. A short safety period prevents a deer from immediately resuming grazing when a wolf briefly leaves its detection radius.

### Wolf Behavior

Wolves weigh urgent needs, feed from available carcasses, and hunt when hungry. When survival needs are met, they can regroup, explore, or seek a mate.

| State | Behavior | Typical transition |
| :--- | :--- | :--- |
| **Wander / Regroup** | Explore and remain near pack members. | A survival need or mating opportunity becomes relevant. |
| **Seek Water / Drink** | Reach a known water source and drink. | Thirst is satisfied or priorities change. |
| **Search / Hunt** | Find visible prey and select a target using distance and apparent vulnerability. | A target is selected or another need becomes critical. |
| **Chase / Attack** | Pursue the selected deer and attack within range. | The deer dies, escapes, or becomes unreachable. |
| **Search Last Position** | Investigate where a lost target was last seen. | The target is found again or the search times out. |
| **Feed** | Consume available food from a carcass. | Hunger is satisfied or the food is exhausted. |
| **Seek Mate / Reproduce** | Approach an eligible partner when conditions permit. | Reproduction completes or eligibility changes. |

### Navigation and Groups

- **Pathfinding** guides animals around obstacles toward resources, partners, and prey.
- **Local avoidance** helps animals move without clustering in the same position.
- **Herd behavior** encourages deer to remain close to nearby deer while keeping personal space.
- **Basic pack behavior** allows nearby wolves to share a hunting target.
- **Recovery rules** cause agents to reconsider depleted resources, unreachable destinations, and lost targets.

All behavior timers and survival needs use the same simulation clock so faster time controls preserve the relationship between movement, resource consumption, and decisions.

<details>
<summary><strong>Example interaction — a hunt that fails</strong></summary>

1. A deer leaves its herd to reach a vegetation patch.
2. A hungry wolf detects the deer and begins pursuing it.
3. The deer detects the wolf, interrupts grazing, and flees.
4. Terrain blocks the wolf's view, causing it to investigate the deer's last observed position.
5. The search expires without finding the deer, and the wolf looks for another food source.
6. After a short safety period, the deer resumes meeting its needs.

This encounter combines perception, memory, state transitions, pathfinding, and interaction between independent agents.

</details>

## Roadmap

### First Playable Prototype

- [ ] Create one navigable 3D habitat.
- [ ] Implement deer and wolf agents with hunger, thirst, age, and health.
- [ ] Add vegetation, water, and resource-seeking behavior.
- [ ] Implement deer fleeing and wolf hunting.
- [ ] Add reproduction, maturation, and death.
- [ ] Add animal and resource placement with a basic currency system.
- [ ] Implement pause and simulation speed controls.

### Observation and Balance

- [ ] Add animal inspection and behavior indicators.
- [ ] Track populations, births, deaths, and causes of death.
- [ ] Introduce basic herd and pack behavior.
- [ ] Add milestone rewards and recurring ecosystem income.
- [ ] Test resource shortages, overpopulation, and predator–prey balance.

### Optional Extensions

- [ ] Individual differences in strength, speed, and health.
- [ ] Wolf pack leaders and feeding hierarchies.
- [ ] Competition between deer for mates.
- [ ] Coordinated wolf hunting and flanking.
- [ ] A challenge mode requiring both species to survive for a set duration.

## Simulation Validation

The prototype should make the causes of population change visible and explainable. Initial scenarios will examine:

| Scenario | What to observe |
| :--- | :--- |
| **Abundant resources** | Animals satisfy needs, reproduce, and navigate successfully. |
| **Too many deer** | Grazing pressure depletes vegetation and increases hunger. |
| **Too many wolves** | Hunting reduces prey availability and threatens wolf survival. |
| **Blocked routes** | Animals abandon unreachable destinations and seek alternatives. |
| **Lost prey** | Wolves search briefly and give up instead of tracking unseen deer indefinitely. |
| **Accelerated time** | Survival rules and behavior remain consistent across simulation speeds. |

## Development Setup

Open the project with Unity **6000.6.0f1**, then open **Assets/Scenes/SampleScene.unity** and press Play. The plane generates a fresh habitat on each run.

- **Tab** opens or closes the animal panel. Select a deer or wolf option and click the ground to place it; hold the mouse button to place several. Placement avoids occupied habitat space.
- Close the panel with **Tab**, then click an animal to inspect its stats.
- **WASD / arrow keys** pan the camera; the **mouse wheel** zooms.
- User-supplied forest and night ambience blend with the day/night cycle; successful animal placements play the supplied pop. Adjust volumes on **Main Camera → Simulation Audio** in SampleScene or Main Scene (ambience defaults to 15%). Audio assets and source notes are in **Assets/Audio**.
- **Main Camera → Day Night Cycle** exposes shared calendar and lighting settings. A full day defaults to 6 minutes at 1x speed, starts on Day 1 at 08:00, and follows simulation pause/speed. See [Day/night setup](DAY_NIGHT_SETUP.md) for settings, calendar events, and future grass-regrowth integration.
- Plane habitats create four invisible boundary walls at runtime, using the same Trees layer as obstacle avoidance. UI placement also supports Unity Terrain and creates its boundary walls on first placement. Animals retain those bounds through birth and growth; destinations outside the habitat are redirected inward and terrain height is sampled as they move. `HabitatAnimalBounds` provides a final containment correction alongside the walls.
- To preview a deer animation, select the spawned deer in the Hierarchy. Its **Deer Behavior** Inspector has **Start Eating**, **Stop Eating**, and **Die** buttons available during Play mode.

Separate eating and death clips for both deer rigs are stored in **Assets/Animations**. Eating loops with a lowered, bobbing head. Death plays once and holds the fallen pose. The controllers retain idle, walking, and running. Eating is driven by the hungry behavior after arrival; death is driven by `animalStats.isDead`. Automatic food consumption and starvation are not implemented by these animation controls.

**TestScene** remains available for the obstacle-course demo. Editor validation entry points are `DeerWolfSim.Editor.AnimalSceneSetup.Validate` and `DeerWolfSim.Editor.AnimalValidation.RenderAndRun` (the latter runs in a separate Unity batch process and exits after its Play mode checks).

Deer and wolves also support mating and offspring with parent/child links. Growth keeps those links, selection, and habitat boundaries; the stats panel in both scenes includes the children display. The merge regression entry points `DeerWolfSim.Editor.MergeValidation.RunSample` and `DeerWolfSim.Editor.MergeValidation.RunTest` run Play mode checks in a separate Unity batch process and exit with a nonzero code on failure. Use a project copy if the project is already open in Unity. The harness reports Unity's editor search-index exception separately; game exceptions still fail validation.

**Main Scene** contains the newer forest layout and Canvas prefab. `DeerWolfSim.Editor.MergeValidation.RunMain` checks its reproduction/growth integration. `DeerWolfSim.Editor.BoundaryValidation.Run` checks placement, obstacle occlusion, scale, overlap and containment on Main Scene and an elevated sloped Terrain, including edge/corner movement at 4× speed. `DeerWolfSim.Editor.AudioValidation.Run` and `RunMain` check audio in SampleScene and Main Scene. The build scene list still starts with SampleScene.

---

<div align="center">

**Every placement changes the habitat. Every animal makes its own decisions.**

</div>
