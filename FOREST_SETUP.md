# Habitat generation

Open `Assets/Scenes/SampleScene.unity` and press Play. The main habitat is a 200 by 200 meter Unity Plane with randomly placed trees, grass patches, and water pools. `Assets/Scenes/PlaneHabitat.unity` provides the same setup on a 100 by 100 meter plane.

Both scenes use `PlaneHabitatGenerator`. Every Play or regeneration gets a fresh seed by default. Select **Plane Habitat** to change settings; during Play, use **Regenerate Habitat (Play Mode)** to rebuild and **Last Generated Seed** to inspect the seed used. Enable **Use Fixed Seed** and copy that value into **Seed** to reproduce a layout.

The trees are the original terrain's slender varieties: `Tree Type0 03`, `Tree Type0 05`, and `Tree Type4 04`. The broad `Type0 01` crown used by the earlier forest setup is not included. Trees spawn throughout the plane, including its center, with space reserved around crowns and pools.

## Settings

- **Trees / Plants / Ponds:** prefab choices, density per 100 square meters, size range, and ground offset. Both example scenes assign all three populations. Plants use the included `GrassPatch` prefab; ponds use `WaterPool`.
- **Ground Offset:** distance from the plane to an object's bottom. Ponds default to 0.02 meters, keeping their water and banks visible above the solid plane. A plane cannot reveal water placed below its surface.
- **Clearance:** extra space between objects. Placement checks the object's entire width, including tree crowns.
- **Maximum Objects / Attempts Per Object:** limits for crowded maps. The population order is ponds, trees, then plants; the total cap may reduce later populations. Placement warns if available space prevents reaching its target.
- **Blocking Layers:** existing solid colliders that block spawning. Add colliders to obstacles you place by hand.

The main scene requests 400 trees, 2,400 grass patches, and 12 pools. The smaller example requests 100 trees, 600 grass patches, and 3 pools. Density, size, and clearance can reduce the number that fits.

To look around during Play, click the **Scene** tab and hold right-click while using WASD. The Game camera frames the habitat but does not have movement controls.

## Creating a habitat

Use **Tools > Deer Wolf Sim > Create Plane Habitat Example** to add a configured plane to the current scene. Alternatively, attach **Plane Habitat Generator** to a Unity Plane and assign your own prefabs. Flat rectangular meshes support different sizes and horizontal rotation. Keep the habitat clear of other ground surfaces.

**Tools > Deer Wolf Sim > Use Plane Habitat in Sample Scene** configures the main scene. The conversion preserves the former terrain's footprint and floor elevation, replaces the static water display with generated pools, and retains the original `Assets/New Terrain.asset` on disk. It asks Unity to save modified scenes before switching. Running it again resets the generator's prefab choices and defaults.

Reusable grass, pool, mesh, and material assets live in `Assets/Prefabs/Habitat`. `PlaneHabitatAssets` creates them for the setup commands. Runtime generation only instantiates prefabs; it does not create or modify project assets.

Trees receive the `Obstacle` tag and solid colliders. Grass and pools reserve space in the generator. Animal resource consumption, grass regrowth, and pathfinding still need their own systems.

## Grass respawns

Check and reserve space before spawning an externally managed grass patch:

```csharp
// radius is the grass patch's radius in world meters.
if (generator.CanSpawnAt(position, radius))
{
    var grass = Instantiate(grassPrefab, position, Quaternion.identity);
    if (!generator.TryReserve(grass, position, radius)) Destroy(grass);
}
```

Destroying the grass frees its space on the next check. Call `Release(grass)` if pooling it, and reserve again if moving it. Regenerating, disabling, or calling `Clear()` removes generated objects and clears reservations. An external grass system must remove or re-register its own objects afterward.

## Validation

Run these commands outside Play Mode:

- **Tools > Deer Wolf Sim > Validate Plane Habitat:** scaled and rotated bounds, density, grounding, spacing, fixed and fresh seeds, reservations, edges, existing colliders, zero density, and pond height.
- **Tools > Deer Wolf Sim > Validate Saved Habitats:** opens both shipped scenes and checks assigned populations, tree coverage in the center and all quadrants, colliders, materials, visible pools, fixed seeds, and changing random layouts. Restores the previous scene setup afterward.

For batch validation, use Unity's `-executeMethod DeerWolfSim.Editor.PlaneHabitatSetup.ValidateSavedScenes`. The setup-and-validation entry point `DeerWolfSim.Editor.PlaneHabitatSetup.UpdateScenesAndValidate` also saves both scenes with the current defaults.

## Legacy Terrain generator

`ForestGenerator` remains available for older Terrain-based scenes, along with its obstacle prefabs and validation command. Its painted mode deliberately preserves the old layout; its random mode uses a fixed seed and a border band. Neither shipped habitat scene uses it now. The original TerrainData asset remains untouched, so its painted forest can still be used in a separate Terrain scene.
