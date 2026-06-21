# Megastore Decor API

Megastore Decor API is a BepInEx framework for **Megastore Simulator** that lets creators add custom floor decorations and simple furniture without wiring into the game's internal product, shop, box, furniture pool, placement, and save systems by hand.

The API reads content packs from a predictable folder structure, adds each pack as its own shopping group, delivers purchases in boxes, and makes placed items move, pack, save, and load like normal furniture.

> Current focus: floor decorations and simple furniture are supported. Wall placement exists as experimental/internal work and should be treated as unfinished.

## What Works Now

- **Content packs:** loads decor packs from `MegastoreDecorPacks`, with one shop group per pack.
- **Community Pack:** single-item creators can export into the shared API-owned Community Pack instead of making a whole pack.
- **Color variants:** creators can export multiple prefabs as one shop card with selectable color swatches.
- **Normal furniture flow:** players can buy custom items, receive boxes by truck, unbox, place, move, pack, save, and load them.
- **Floor placement:** floor models use the game's furniture placement flow.
- **Pack navigation:** the shop category list pages itself when there are too many groups.
- **Creator tools:** creators can tune visual scale, rotation, offset, and hitboxes in game with `F8`, then overwrite the model manifest.
- **Unity `Light` components:** prefab lights are copied into the runtime model and can be toggled per placed item.

## Upcoming Features

- Release-ready wall placement.
- Custom functions for models, such as optional interactions beyond packing, moving, and light toggling.
- More creator-friendly validation and diagnostics in the exporter and runtime loader.

## Repository Layout

```text
MegastoreDecorAPI/
  MegastoreDecorAPI/        BepInEx plugin source
  UnityExporter/            Unity Editor exporter tool for creators
  README.md                 Project overview
```

## Installation

1. Install BepInEx 5 for Megastore Simulator.
2. Copy `MegastoreDecorAPI.dll` to:

   ```text
   Megastore Simulator/BepInEx/plugins/
   ```

3. Place decor packs in:

   ```text
   Megastore Simulator/BepInEx/plugins/MegastoreDecorPacks/
   ```

4. Launch the game. Decor packs appear in the shopping interface as their own groups.

## Removing Packs

If a decor pack or model is removed from `MegastoreDecorPacks`, saved boxes and placed items from that missing content are removed when the save loads. This avoids broken items and ID conflicts.

## Creating Decor Packs

### Quick Start

1. Create or open a Unity project.
2. Copy `UnityExporter/Assets/MegastoreDecorExporter` into that project's `Assets` folder.
3. Import your model into Unity.
4. Create a prefab from the model.
5. Select the prefab.
6. Open `Megastore Decor > Export Decoration`.
7. Export the pack/model files.
8. Put the exported pack folder in:

   ```text
   Megastore Simulator/BepInEx/plugins/MegastoreDecorPacks/
   ```

   This is the exporter's default output location.

9. Buy the item through the shopping interface.
10. Use `F8` while moving the custom item to tune scale, rotation, offset, and hitbox values.
11. Use `Overwrite Manifest` when the item looks and collides correctly.

The runtime API does not load raw Unity `.prefab` files directly. Models must be exported into `model.bundle`.

### Content Pack Structure

Each creator pack has one pack manifest, one pack icon, and a `models` folder. Each model has its own manifest, bundle, and icon.

```text
BepInEx/plugins/MegastoreDecorPacks/
  [PACK_NAME]/
    manifest.json
    icon.png
    models/
      [MODEL_NAME]/
        manifest.json
        model.bundle
        icon.png
      [ANOTHER_MODEL_NAME]/
        manifest.json
        model.bundle
        icon.png
```

Small one-off models can also go in the API-owned Community Pack:

```text
BepInEx/plugins/MegastoreDecorPacks/
  CommunityPack/
    models/
      [MODEL_NAME]/
        manifest.json
        model.bundle
        icon.png
```

`CommunityPack` does not need a pack `manifest.json` or pack `icon.png`. The API creates the folder and uses built-in metadata and icon for the `Community Pack` shop group.

Models with color/material variants use the same folder structure. The difference is that one `model.bundle` contains multiple prefabs and the model manifest has a `variants` list.

```text
BepInEx/plugins/MegastoreDecorPacks/
  [PACK_NAME]/
    models/
      [MODEL_NAME]/
        manifest.json
        model.bundle
        icon.png
```

In the shop, native game groups appear first, then `Community Pack`, then creator packs alphabetically. Items inside each pack are sorted alphabetically by base display name. Variant models appear as one card with swatches.

Required filenames are fixed:

| Location | Required file/folder name |
| --- | --- |
| Pack manifest | `manifest.json` |
| Pack icon | `icon.png` |
| Models folder | `models` |
| Model manifest | `manifest.json` |
| Model bundle | `model.bundle` |
| Model icon | `icon.png` |

#### Pack Manifest

`MegastoreDecorPacks/[PACK_NAME]/manifest.json`

```json
{
  "id": "[PACK_ID]",
  "name": "[PACK_DISPLAY_NAME]",
  "author": "YourName",
  "version": "1.0.0"
}
```

| Field | Required | Notes |
| --- | --- | --- |
| `id` | Yes | Stable lowercase-ish identifier. Do not change after release. |
| `name` | Yes | Player-facing pack group name. |
| `author` | No | Shown for documentation/metadata. |
| `version` | No | Pack version. |

#### Model Manifest

`MegastoreDecorPacks/[PACK_NAME]/models/[MODEL_NAME]/manifest.json`

```json
{
  "id": "[PACK_ID].[MODEL_ID]",
  "name": "[MODEL_DISPLAY_NAME]",
  "price": 250,
  "placement": "floor",
  "npcAvoidance": true,
  "boxType": "MEDIUM_BOX",
  "hitbox": {
    "center": [0, 0.6, 0],
    "size": [0.8, 1.2, 0.8],
    "rotation": [0, 0, 0]
  },
  "scale": {
    "targetMaxDimension": 1.25,
    "multiplier": 1
  },
  "visualOffset": [0, 0, 0],
  "rotationOffset": [0, 0, 0],
  "wall": {
    "depthOffset": 0.02
  }
}
```

| Field | Required | Notes |
| --- | --- | --- |
| `id` | Yes | Unique stable item id. Exporter generates `packid.modelfolder`. Do not change after release. |
| `name` | Yes | Player-facing item name. |
| `price` | No | Defaults to 100 if missing. |
| `placement` | No | Use `floor`. Wall is experimental. |
| `npcAvoidance` | No | `true` makes NPCs walk around placed floor items. Set `false` for visual-only decor. |
| `boxType` | No | Example: `MEDIUM_BOX`, `XL_BOX`. Unknown values fall back to `XL_BOX`. |
| `hitbox.center` | No | Local hitbox center. Usually tuned in game. |
| `hitbox.size` | No | Local hitbox size. Usually tuned in game. |
| `hitbox.rotation` | No | Local hitbox rotation. Usually tuned in game. |
| `scale.multiplier` | No | Uniform visual scale. The F8 editor can overwrite it. |
| `visualOffset` | No | Fine visual position adjustment. |
| `rotationOffset` | No | Fine visual rotation adjustment. Exporter seeds this from prefab rotation. |
| `wall.depthOffset` | No | Reserved for wall placement. |

#### Variant Models

When a model has variants, the shared model fields stay the same and `variants` lists the prefabs inside `model.bundle`. Each variant can also point to its own icon.

```json
{
  "id": "[PACK_ID].[MODEL_ID]",
  "name": "[MODEL_DISPLAY_NAME]",
  "price": 250,
  "placement": "floor",
  "npcAvoidance": true,
  "boxType": "MEDIUM_BOX",
  "variants": [
    {
      "id": "red",
      "name": "[RED_VARIANT_DISPLAY_NAME]",
      "prefab": "[RED_PREFAB_NAME]",
      "color": "#D64545",
      "icon": "icons/red.png"
    },
    {
      "id": "blue",
      "name": "[BLUE_VARIANT_DISPLAY_NAME]",
      "prefab": "[BLUE_PREFAB_NAME]",
      "color": "#3F7EE8",
      "icon": "icons/blue.png"
    }
  ],
  "hitbox": {
    "center": [0, 0.6, 0],
    "size": [0.8, 1.2, 0.8],
    "rotation": [0, 0, 0]
  },
  "scale": {
    "targetMaxDimension": 1.25,
    "multiplier": 1
  },
  "visualOffset": [0, 0, 0],
  "rotationOffset": [0, 0, 0],
  "wall": {
    "depthOffset": 0.02
  }
}
```

| Field | Required | Notes |
| --- | --- | --- |
| `variants[].id` | Yes | Stable variant suffix. Internal IDs become `[PACK_ID].[MODEL_ID].[VARIANT_ID]`. |
| `variants[].name` | Yes | Player-facing variant name used in the shop, cart, boxes, and labels. |
| `variants[].prefab` | Yes | Prefab name inside `model.bundle`. |
| `variants[].color` | Yes | Swatch color only. It does not tint the model. |
| `variants[].icon` | No | Variant icon path relative to the model folder. Missing values fall back to `icon.png`. |

Variant models share price, placement, NPC avoidance, box type, scale, offsets, wall data, and hitbox. Variants should only differ by color, material, or texture; use separate models for different shapes.

### Workflow

```mermaid
flowchart TD
  A["Import model into Unity"] --> B["Create or select prefab"]
  B --> C["Open Megastore Decor exporter"]
  C --> D["Export pack/model files"]
  D --> E["Copy pack into MegastoreDecorPacks"]
  E --> F["Buy through shopping interface"]
  F --> G["Tune scale, rotation, and hitbox with F8"]
  G --> H["Overwrite model manifest"]
```

### Creator Notes

- Use `Build Target = StandaloneWindows64` when exporting for the Windows game build.
- Use exporter `Pack Mode = Community Pack` for one-off models that do not need their own shop group.
- Community Pack model IDs are generated as `community.creatorid.modelfolder`.
- Pack groups and pack items are sorted alphabetically in game, except `Community Pack`, which always appears before creator packs.
- Unity `Light` components are copied into the runtime model and can be toggled per placed item.
- Select multiple prefabs before opening the exporter to create one variant model. The exporter writes one shared `manifest.json`, `model.bundle`, and `icon.png`.
- Variant exports can write per-variant icons into `icons/`, so boxes, pallets, tooltips, and shop cards show the selected variant image.
- Variant swatch colors are guessed from prefab names and material color properties, then can be edited before export.
- The exporter writes `manifest.json`, `model.bundle`, and `icon.png`.
- Pack icons are resized to `150x150`; model icons are resized to `512x512`.
- The exporter can generate transparent `512x512` model and variant icons from prefabs.
- Use `F8` while moving a custom decor item to tune scale, rotation, offset, and hitbox values.
- `Overwrite Manifest` writes tuned values back to that model's `manifest.json` and requires a second click to confirm.
- `Visual Scale` returns to `1` after overwrite because the current size becomes the new baseline.

F8 editor tabs:

| Tab | Controls |
| --- | --- |
| Visual | Offset, rotation, scale, set visual bottom to floor |
| Hitbox | Center, size, rotation, fit hitbox to model bounds |

Useful F8 buttons:

| Button | What it does |
| --- | --- |
| `Set Visual Bottom To Floor` | Moves the visible model so its bottom sits on the floor plane. |
| `Reset Hitbox To Model Bounds` | Fits the hitbox around the visible model. |
| `Overwrite Manifest` | Saves tuned values to the model manifest. |

## Automatic Integration

- Creates pack groups in the furniture shop.
- Pages the category list when there are too many groups.
- Injects custom product/furniture data into game pools.
- Assigns runtime `ProductType` and `FurnitureType` values.
- Builds clean runtime furniture objects from bundle prefabs.
- Normalizes unsupported materials where possible.
- Copies mesh renderers and light components.
- Adds required furniture, moveable, collider, and rigidbody components.
- Integrates order, truck, box, unbox, placement, pack, move, save, and load flows.
- Removes saved boxes and placed items when their decor pack/model is no longer installed.

## Troubleshooting

| Problem | Check |
| --- | --- |
| Pack group does not appear | Pack folder must contain `manifest.json`, `icon.png`, and `models/`. |
| Model does not appear in shop | Model folder must contain `manifest.json`, `model.bundle`, and `icon.png`. |
| Variant swatch chooses the wrong model | Check that every `variants[].prefab` matches a prefab in `model.bundle`, then re-export. |
| Bundle fails to load | Re-export the model. Each model should have its own `model.bundle`. |
| Model is huge or tiny | Use F8 Visual Scale, then overwrite the manifest. Sometimes models load so small they're almost invisible, just bump up the size. |
| Model floats or sinks | Use `Set Visual Bottom To Floor`, then reset hitbox if needed. |
| Player walks through item | Use `Reset Hitbox To Model Bounds`, then place it again. |
| Light looks strange | Lower Unity light intensity/range, disable shadows, or simplify glow materials. |
| Category list hides packs | Use mouse wheel or click the `1/X pages` row. |
| Items disappeared after removing a pack | This is expected. Missing-pack items are cleaned from the save to avoid conflicts. |

## Limitations

- Floor decor is the supported path.
- Wall decor is not release-ready yet.
- Complex interactive furniture is outside the current scope.
- The API does not load raw Unity `.prefab` files; use `model.bundle`.
- Runtime lights work, but the game's render pipeline can make some lights look harsh.
