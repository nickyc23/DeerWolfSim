# Forest obstacles

## Plane habitat

Open `Assets/Scenes/PlaneHabitat.unity` and press Play. Trees, ferns, and plantains spawn on a 100 by 100 meter plane. Each run gets a new layout. Turn on **Use Fixed Seed** to repeat a layout while testing.

To look around during Play, click the **Scene** tab and hold right-click while using WASD. The Game camera does not have movement controls.

Select **Plane Habitat** to change the generator settings:

- **Trees / Plants / Ponds:** prefab choices, density per 100 square meters, and size range. Ponds are optional and none are assigned in the example.
- **Clearance:** extra space between objects. Placement checks the whole object's width, including tree crowns.
- **Maximum Objects / Attempts Per Object:** limits to keep generation from running forever on crowded maps. If there is not enough room, fewer objects spawn.
- **Blocking Layers:** existing solid colliders that should block spawning. Add colliders to any obstacles you place by hand.

You can attach **Plane Habitat Generator** to another Unity Plane and assign prefabs, or use **Tools > Deer Wolf Sim > Create Plane Habitat Example**. It supports different plane sizes and horizontal rotation, but needs flat, rectangular ground. Keep it clear of other ground surfaces.

Plants sit on the ground even if their pivots are off-center. Pond tops line up with the ground; use flat water prefabs without raised banks. Trees get the `Obstacle` tag and colliders. Animal navigation and grass regrowth still need their own scripts.

For grass respawns, check and reserve space like this:

```csharp
// radius is the grass patch's radius in world meters.
if (generator.CanSpawnAt(position, radius))
{
    var grass = Instantiate(grassPrefab, position, Quaternion.identity);
    if (!generator.TryReserve(grass, position, radius)) Destroy(grass);
}
```

Destroying the grass frees its space on the next check. Call `Release(grass)` if you pool it instead, and reserve again if you move it. Regenerating, disabling, or calling `Clear()` removes generated objects and clears reservations. A separate grass system needs to remove or re-register its own objects afterward.

Run **Tools > Deer Wolf Sim > Validate Plane Habitat** outside Play Mode to check placement, seeds, grass reservations, and pond height.

## Terrain forest

Select **Environment** in SampleScene to find the Forest Generator component.

The default **Use Painted Layout** mode preserves the saved terrain tree positions, varieties, rotations, and sizes. When Play starts, the component replaces the terrain trees with ordinary GameObjects tagged `Obstacle` and equipped with solid colliders. Both the root and children carry the tag so collision and raycast code can use `hit.collider.CompareTag("Obstacle")`.

The original TerrainData is never modified. A temporary copy removes the native terrain trees and their native colliders while the replacement objects exist. Stopping Play or disabling the component restores the original terrain and removes the replacement forest.

## Random forest

Before entering Play, disable **Use Painted Layout**:

- **Tree Prefabs** is the serialized list of varieties to choose from, with equal probability. The supplied prefabs live in `Assets/Prefabs/Forest` and have mesh colliders and the `Obstacle` tag.
- **Trees Per 100 Square Meters** controls the requested density within the border region.
- **Minimum Spacing** is the minimum horizontal distance between tree origins. Larger values create a more open forest.
- **Border Width** is a fraction of each terrain dimension; 0.18 reserves an 18% band along each edge, and 0.5 allows the whole terrain.
- **Seed** makes generation repeatable. Change it for a different layout.
- **Scale Range** randomizes tree sizes. **Maximum Slope** excludes steep ground.
- **Water Source** supplies the pond's renderer bounds. **Water Clearance** expands the excluded area around it.
- **Maximum Trees** caps the random population. Placement stops after a bounded number of attempts and reports when spacing or exclusions prevent reaching the requested density.

During Play, click **Regenerate Forest (Play Mode)** after changing settings. Play-mode changes are temporary; set persistent settings before Play. Random generation does not overwrite the manually painted scene.

Colliders make trees physical obstacles, but animal pathfinding and avoidance still need to query those obstacles or use an appropriate navigation setup. Creating one GameObject per tree costs more than native terrain rendering; profile before scaling to very large forests.

## Setup and verification

**Tools > Deer Wolf Sim > Set Up Forest Obstacles** creates the four reusable obstacle prefabs, assigns the terrain and pond in SampleScene, saves that scene, and runs the validation. It asks Unity to save any currently modified scene before switching scenes. Re-running it reuses the existing obstacle prefabs.

**Tools > Deer Wolf Sim > Validate Forest Obstacles** runs temporary-scene-object checks for painted-tree positions, terrain restoration, deterministic generation, density, minimum spacing, pond exclusion, tags, collider raycasts, and zero density. It cleans up its test objects afterward. Run it outside Play Mode.

For a manual check, enter Play in SampleScene, expand **Forest Obstacles**, and inspect a tree's `Obstacle` tag and collider. Stop Play and confirm your painted forest remains. Then try random mode and change density or spacing.
