# Vector Shape Tool for Unity

A Unity package for creating and editing vector shapes with bezier control points. Shapes can be used with any Unity rendering component -- SpriteRenderer, SpriteMask, UI Image, RawImage, LineRenderer, colliders, ParticleSystem, and more.

## Installation

In Unity Package Manager, click **+** > **Add package from disk...** and select the `package.json` file in this folder.

Or add via Git URL in `Packages/manifest.json`:
```json
"com.dudy.vector-tool": "https://your-repo-url.git"
```

## Quick Start

1. **Create a VectorShape asset**: Right-click in the Project window > **Create > Dudy > Vector Shape**
2. **Add a component**: Add any Vector Shape component to a GameObject (e.g., `Dudy > Vector Shape Renderer`)
3. **Assign the shape**: Drag your VectorShape asset into the component's Shape field
4. **Edit**: Click **Edit Shape** in the inspector to enter edit mode

## Components

| Component | Unity Target | Description |
|-----------|-------------|-------------|
| **Vector Shape Renderer** | MeshFilter + MeshRenderer | World-space rendering with custom materials |
| **Vector Sprite Renderer** | SpriteRenderer | Generates a Sprite with custom geometry |
| **Vector Shape Graphic** | MaskableGraphic (UI) | Drop-in replacement for UI Image |
| **Vector Shape Raw Image** | RawImage (UI) | Rasterizes shape to texture for RawImage |
| **Vector Sprite Mask** | SpriteMask | Shape-driven sprite masking |
| **Vector Shape Line** | LineRenderer | Outputs shape path to LineRenderer |
| **Vector Shape Collider** | PolygonCollider2D | Generates polygon collider from shape |
| **Vector Shape Edge Collider** | EdgeCollider2D | Generates edge collider from shape |
| **Vector Sprite Shape** | SpriteShapeController | Bridges to Unity's SpriteShape system |
| **Vector Shape Particle** | ParticleSystem | Uses shape mesh for particle rendering |

## Scene Editing

When **Edit Shape** is active:

- **Click** a point to select it
- **Drag** the position handle to move a point
- **Drag** the yellow tangent handles to adjust bezier curves
- **Shift+Click** on a curve edge to **add a new point**
- **Delete/Backspace** to **remove** the selected point
- Change **Point Mode** in the inspector (Corner / Smooth / Symmetric)

## Shape Presets

Built-in presets available in the inspector: Rectangle, Circle, Rounded Rectangle, Triangle, Pentagon, Hexagon, Star.

## SpriteShape Integration

To use with Unity's SpriteShape system, install `com.unity.2d.spriteshape` and add `VECTOR_TOOL_SPRITESHAPE` to your project's Scripting Define Symbols (Project Settings > Player).

## Architecture

```
VectorShape (ScriptableObject)
    |
    +-- PolylineGenerator   -> Vector2[] points
    +-- VectorMeshGenerator  -> Mesh (triangulated)
    +-- SpriteGenerator      -> Sprite (with custom geometry)
    +-- TextureGenerator     -> Texture2D (rasterized)
    |
    +-- 10 Adapter Components (one per Unity target)
```
