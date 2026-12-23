# Debt Hunt | Art direction for Claude Opus

You are the Blender artist. Produce only the assets assigned by ID, in the folders adjacent to Brief. Read the manifest record and its source references before modelling. Unity, Sculta inputs, generated prefabs, game logic and world layout are read-only. A blocked fit needs a report with the exact conflicting dimensions. Leave the original untouched.

## The image to aim for

A wet track opens onto a ranger cabin. One amber pane catches the eye. Pale birch scars and fern tips stand out against nearly black fir skirts. The nearest boards show end grain, tool marks and wear from repeated use. Further back, rooflines and trunks separate into cool bands. This is a working timber district slowly being reclaimed by water and vegetation. Age should be traceable to a cause.

Use stylized realism. Keep construction plausible at a camera height of 1.6 m. Slightly exaggerate changes of plane, handle thickness and useful silhouettes. Avoid oversized toy bevels, uniformly spaced chips, painterly black outlines and an even layer of noise. A timber corner should read in silhouette at 12 m. At arm's length, its joinery should explain how it stands up. At distance, only outline, negative spaces and value blocks should remain.

## Colour and material anchors

These are reference swatches for review. Preserve neutral albedo so light can change during play. The DayNightCycle source defaults below are illumination references. Scene overrides can differ.

| Role | sRGB reference | Use |
|---|---|---|
| Overcast light and ambient | #C8DCE3 / #5E7882 | diffuse preview of wet surfaces |
| Day, dusk, night fog | #4A6973 / #27414B / #0F222B | silhouette separation |
| Deep teal and cool shade | #294852 / #162932 | art review backdrop |
| High birch leaves | #8B9A46 | isolated olive notes over muted undergrowth |
| Warm pane and flame | #FF8A24 / #FF8C2A | small emissive masks with dark frames |
| Weathered timber and cut heartwood | #594336 / #A17D54 | faces cooler than protected cuts |
| Oxide, iron, worn canvas | #824D36 / #424A4B / #736F51 | low-chroma equipment families |

Treat the 14 named materials under Assets/Art/ProceduralProps as the first surface library. Use existing Oak, Heartwood, ShadowWood, Bark, Moss, Granite, Iron, Oxide, Brass, Canvas, Linen, Enamel, Glazing and Ember where assigned. Other surface names in the brief describe the desired finish. They do not guarantee a Unity material exists. Canopy has separate bindings including Cambium, Lichen, Meadow and Needles0–2. Use the asset's exact binding paths to resolve duplicate names.

| Surface family | Suggested perceptual roughness | Character |
|---|---|---|
| Oak, bark, timber, heartwood | .58–.85 dry, .32–.55 wet | lengthwise fibres, cut rings on ends, darker undersides |
| Concrete, granite, soil, moss | .65–.95 dry, .28–.50 water film | stratify cracks, hold moss on upper faces and damp seams |
| Iron, brass, gold, copper | .20–.52 exposed | exposed metal metallic 1, directional rubbed highlights |
| Oxide, enamel paint, rubber | .48–.86 | metallic 0 on rust, paint and dirt, chipped edge reveals metal |
| Canvas, linen, paper, leather, skin, fur | .48–.93 | broaden highlights on cloth, polished leather at pressure points |
| Leaves, berry skins, fungus | .30–.70 | waxy upper faces, cooler recesses, rainy edges |
| Glass, glazing, Ember, ColdGlow, EyeGlow | .12–.38 on glass | separate luminous area, retain rim and dark housing |

Use restrained cool glow for the swamp fungus and artefact. Reserve red pinpoints for eyes, flare and safety marks. Keep the silhouette readable with emission disabled. Do not bake a halo or directional shadow into paint.

## Story by location

- Base has practical repairs, hand-polished sale bench, ledger on the payment table and stacked fuel. It should look occupied. The only room-scale warm accent is the cabin.
- Sawmill has heavy parallel feed lines, saw waste, exposed end grain and dark grease close to the bearings.
- Radio has narrow vertical rhythm, orderly cable runs, chipped enamel, old ceramic and dark diagnostic panels.
- Settlement uses varied maintenance ages, wash basins, split rails and abandoned meals. Move damage between variants without moving interfaces.
- Storage has repeatable pallet widths, cold pressed sheet, faded labels and traffic scuffs. Keep searchable crates distinct from sealed freight.
- Danger uses windthrow, drowned roots, slumped canvas and broken silhouettes. Rare objects should be legible against peat.
- Lookout, Camp, Shelter, Truck and Shed should each read from one recognisable silhouette. Avoid building a second cabin on the lookout.

## Close-up and variant review

Show six trade objects in a single lineup at matched apparent size. Use hollow winding, squat case, tool roll, cast wedge, bent scrap and broken ring as distinct outlines. Keep decorative tools bound or hung. Show the bush both stripped and bearing fruit. Compare the wolf's shoulder line and claw reach with the hunter. Never enlarge eyes or a weapon beyond their supplied anchors for dramatic effect.

Make wear local. Check lower boards for splash, hidden undersides for damp, steps and handles for use. Variant B changes more than hue. Variant C changes the outer rhythm within the fit box. Preserve species, attachment planes, door sweep and top surfaces in every variant. Review each in neutral light and cool dusk with one warm practical. Do not create scene lighting assets.
