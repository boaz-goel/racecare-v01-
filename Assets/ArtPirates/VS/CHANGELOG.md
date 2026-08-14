# Changelog

## [0.1.0] - 2026-03-18

### Added
- Core data model: VectorShape ScriptableObject, ShapePoint struct with bezier tangents
- BezierUtility for cubic bezier evaluation, splitting, and closest-point queries
- PolylineGenerator, VectorMeshGenerator, SpriteGenerator, TextureGenerator
- EarClipTriangulator for polygon triangulation
- Shape presets: Rectangle, Circle, Rounded Rectangle, Polygon, Star
- VectorShapeRenderer (MeshFilter + MeshRenderer)
- VectorSpriteRenderer (SpriteRenderer)
- VectorShapeGraphic (UI MaskableGraphic)
- VectorShapeRawImage (UI RawImage)
- VectorSpriteMask (SpriteMask)
- VectorShapeLine (LineRenderer)
- VectorShapeCollider (PolygonCollider2D)
- VectorShapeEdgeCollider (EdgeCollider2D)
- VectorSpriteShape (SpriteShapeController, requires define)
- VectorShapeParticle (ParticleSystem mesh)
- Scene-view editor with point and tangent handle editing
- Add points by Shift+clicking on curve edges
- Delete points with Delete/Backspace key
- Point mode support: Corner, Smooth, Symmetric
- Full Undo/Redo support for all editing operations
