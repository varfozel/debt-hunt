# Debt Hunt art pipeline

Use Sculta-Pipe for new procedural static props by default. Keep the existing Blender sources for the forest and older assets. Neither prop generation nor import runs when building a scene.

1. Edit or add a source in `Tools/ArtPipeline/Sculta`. Use metres, Z up and negative Y facing the viewer. Give each part a named material and UVs with `unwrap()`.
2. From the repository root in Windows PowerShell run `& ./Tools/ArtPipeline/Sculta/Generate.ps1`. This uses Node 18+ and npm's pinned `sculta-3d@0.4.7` WASM CLI. The first run needs npm registry access. No Rust or global install is required.
3. In Unity Edit Mode choose **Debt Hunt → Art → Import Sculta Props**. Drag the generated prefabs from `Assets/Art/ProceduralProps`. Existing generated meshes, materials and prefabs are updated in place. Keep manual changes in separate prefab variants.

The importer handles Sculta's static GLB 2 scenes with flat nodes, translation and rotation, packed float positions, normals and UV0, indexed triangles, and named PBR surfaces. Bake scale and hierarchy before export. It converts handedness, flips UV V and winding, merges instances into material submeshes, recalculates tangents and puts the pivot at bottom centre. Unity uses Y up, local −Z front and one unit per metre. Known surfaces reuse project PBR maps. The default collider is a box. The drum uses a dedicated convex hull.

The ranger cabin kit adds 27 Sculta sources. The importer keeps existing materials by name and uses static mesh colliders for open structures. The scene builder consumes the saved prefabs directly. Use **Debt Hunt → Scene Builders → Build Visual Prototype** to regenerate the cabin, yard, terrain paths and forest together. Edit placements in `Assets/Editor/ArtTools/BorealCabin.cs`. Keep manual additions outside `Boreal_Generated`.

| Prefab | X × Y × Z in metres | Triangles |
| --- | --- | ---: |
| WoodenCrate | 1.000 × 0.900 × 0.812 | 840 |
| RustyBarrel | 0.600 × 0.900 × 0.600 | 1,980 |
| WoodenCabinet | 1.060 × 1.850 × 0.590 | 540 |

[Sculta](https://github.com/wrong-nebula/sculta) · [Language and formats](https://github.com/wrong-nebula/sculta/blob/main/docs/reference/language-and-formats.md) · [MCP setup](https://github.com/wrong-nebula/sculta/blob/main/docs/agent-setup.md)
