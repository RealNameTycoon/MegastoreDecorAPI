# Megastore Decor Unity Exporter

This is a Unity Editor-only helper for creating decoration packs for Megastore Decor API.

It exports this structure:

```text
MegastoreDecorPacks/
  PACK_NAME/
    manifest.json
    icon.png
    models/
      MODEL_NAME/
        manifest.json
        model.bundle
        icon.png
```

For color/material variants, the exporter uses the same structure. One model folder contains one shared `manifest.json`, one shared fallback `icon.png`, one `model.bundle` with all selected variant prefabs, and optional per-variant icons in `icons/`.

## Install

1. Create or open a Unity project.
2. Copy `UnityExporter/Assets/MegastoreDecorExporter` into that project's `Assets` folder.
3. Wait for Unity to compile.
4. Open the exporter from `Megastore Decor > Export Decoration`.

## Use

1. Import your model into Unity.
2. Drag the model into a scene and adjust materials and rotation.
3. Drag the configured object from the Hierarchy into the Project window to create a prefab.
4. Select the prefab.
5. Open `Megastore Decor > Export Decoration`.
6. Set Output Root to the folder where you want `MegastoreDecorPacks` content generated.
7. Choose `New Pack` to create a pack, `Existing Pack` to add a model to a pack that already exists in Output Root, or `Community Pack` for one-off models.
8. Fill the model folder, display name, price, placement, NPC avoidance, and icon. Community Pack exports also need a stable Creator ID.
9. Click `Export Decoration Pack`.

The exporter always writes `model.bundle`, `manifest.json`, and resized PNG icons.

Model icons are exported at 512x512 so the furniture shop has enough detail. Pack icons are exported at 150x150 for the group list.

## Generated Icons

The exporter can render transparent-background icons directly from prefabs.

- Single model: click `Generate` beside `Model Icon`.
- Variant model: click `Generate Variant Icons` to render every variant, or `Generate` on one variant row.

Generated icons are centered, square, transparent PNGs when exported. The preview uses a temporary camera angled diagonally above the model and simple lighting, so some glass, reflective, or unusual shader setups may still need a manual icon.

## Variant Export

Use variants when one item has several color/material versions and should appear as one shop card.

1. Create one prefab per variant.
2. Select all variant prefabs in the Project window.
3. Open `Megastore Decor > Export Decoration`.
4. Click `Use Selected`.
5. Fill the shared model fields once.
6. In the Variants table, check each detected color, then edit the variant display name, color hex, or variant icon if needed.
7. Export.

The exporter tries to detect swatch colors from prefab names and material color properties. Use `Auto Detect Variant Colors` to rerun the guess after changing selected prefabs. The first selected prefab supplies the initial bounds, rotation, hitbox, and scale guesses. Variants share price, placement, NPC avoidance, box type, scale, offsets, wall data, and hitbox. Variants should only differ by color, material, or texture; the exporter blocks variants with noticeably different bounds. The color hex is only the shop swatch color; it does not tint the prefab.

If a variant icon is left unchanged, the exporter uses the shared model icon for that variant. Variant icons are exported as `512x512` PNGs under `icons/` and are used by the shop card, boxes, pallets, and other game UI.

The exporter also calculates a uniform scale multiplier from the prefab bounds. By default the largest side of the model is normalized to 1.25 Unity units in game, so tiny imports and huge imports both start at a usable size. Creators can change this with the `Standard In-Game Size` field, and later fine tune placement in game.

Use `Measure Selected Prefab` on a model that already looks correct in game. Copy the measurement report and use `Recommended Global Scale Multiplier` as a candidate scale baseline for future exports.

## Notes

- The prefab name should match the model folder name.
- Pack ID is generated from the pack folder.
- Model ID is generated as `packId.modelFolder`.
- Variant IDs are generated from prefab names and become internal IDs like `packId.modelFolder.variantId`.
- Community Pack exports use the reserved folder `CommunityPack` and generate model IDs as `community.creatorid.modelFolder`.
- Community Pack exports do not write pack `manifest.json` or pack `icon.png`; the runtime API supplies those.
- In game, `Community Pack` appears before creator packs. Creator packs and items inside each pack are sorted alphabetically.
- `NPCs Avoid This Item` controls whether placed floor models carve NPC navigation. Disable it for visual-only decor.
- Pack IDs and model IDs should stay stable after release. Removing or renaming a released pack/model removes saved instances from player saves on load.
- Display names are the human-friendly names players see in game.
- Use `Build Target = StandaloneWindows64` for the Windows game build.
- The runtime API will load `model.bundle`; raw Unity `.prefab` files are not loaded by the game.
- Pack icons are resized to `150x150`.
- Model icons are resized to `512x512`.
- Hitbox center, size, and rotation values are guessed from the prefab. Fine tuning should happen later in Megastore Decor API's in-game creator tools.
- For variants, tune with a representative prefab. All variants use the same manifest tuning values.
- Wall item height is not exported. Wall items should be placeable at the height chosen in game.
- If you exported bundles with an older exporter version and only one model loads, re-export each model so every `model.bundle` gets a unique internal AssetBundle name.
