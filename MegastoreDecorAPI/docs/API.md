# Megastore Decor API Notes

This file is a short technical companion to the root `README.md`.

The recommended creator workflow is content-pack based:

```text
MegastoreDecorPacks/PACK_NAME/
  manifest.json
  icon.png
  models/
    MODEL_NAME/
      manifest.json
      model.bundle
      icon.png
```

One-off creator models can use the API-owned Community Pack:

```text
MegastoreDecorPacks/CommunityPack/
  models/
    MODEL_NAME/
      manifest.json
      model.bundle
      icon.png
```

`CommunityPack` has built-in pack metadata and an embedded icon, so it does not use pack-level `manifest.json` or `icon.png`.

Shop group order is native game groups first, then `Community Pack`, then creator packs alphabetically. Items inside each pack are sorted alphabetically by display name.

Variant models use the same model folder shape. A variant model still has one `manifest.json`, one `model.bundle`, and one fallback `icon.png`; the bundle contains multiple prefabs and the manifest lists them in `variants`. Variant-specific icons can live under the model folder, usually in `icons/`.

The runtime loader reads those packs automatically from:

```text
BepInEx/plugins/MegastoreDecorPacks/
```

## Runtime Responsibilities

The API handles:

- pack group registration
- API-owned Community Pack registration
- custom shop filtering
- custom product/furniture type assignment
- variant catalog grouping and shop swatches
- product pool injection
- furniture pool injection
- box/order/unbox integration
- floor placement integration
- move/pack/save/load integration
- F8 manifest tuning
- optional Unity `Light` component copying and per-item toggling
- cleanup of saved boxes and placed items whose pack/model is no longer installed

## Stable Manifest Fields

| Field | Notes |
| --- | --- |
| `id` | Unique stable model id. |
| `name` | Player-facing item name. |
| `price` | Shop price. |
| `placement` | Use `floor`; wall support is experimental. |
| `npcAvoidance` | `true` makes NPCs walk around placed floor items. Use `false` for visual-only decor. |
| `boxType` | Game box type, defaults/falls back to `XL_BOX`. |
| `hitbox.center` | Tuned by F8 editor. |
| `hitbox.size` | Tuned by F8 editor. |
| `hitbox.rotation` | Tuned by F8 editor. |
| `scale.multiplier` | Visual scale multiplier. |
| `scale.targetMaxDimension` | Export-time reference size. |
| `visualOffset` | Visual local position adjustment. |
| `rotationOffset` | Visual local rotation adjustment. |

## Variant Manifest Fields

`variants` is optional. If it is missing, the model loads as a normal single-prefab item.

When present, each variant is registered internally as its own product/furniture type, while the shop groups them into one visible card by the base model id.

| Field | Notes |
| --- | --- |
| `variants[].id` | Stable variant suffix. Internal id is `model.id + "." + variant.id`. |
| `variants[].name` | Player-facing variant name used in the shop, cart, boxes, and placed item labels. |
| `variants[].prefab` | Prefab name inside the shared `model.bundle`. |
| `variants[].color` | Hex color used for the shop swatch only. |
| `variants[].icon` | Optional icon path relative to the model folder. Falls back to `icon.png`. |

Variants share price, placement, NPC avoidance, box type, scale, visual offset, rotation offset, wall data, and hitbox.

## Missing Content Cleanup

Runtime custom type assignments are persisted by model id. If a previously saved custom type no longer maps to an installed pack/model, the API removes saved boxes and placed furniture for that missing type during load. This prevents stale custom IDs from colliding with other installed packs.

## Debug Logging

Detailed runtime logs are disabled by default.

To enable them during development, set:

```csharp
internal const bool DebugLogging = true;
```

in:

```text
MegastoreDecorAPI/src/MegastoreDecorAPI.cs
```
