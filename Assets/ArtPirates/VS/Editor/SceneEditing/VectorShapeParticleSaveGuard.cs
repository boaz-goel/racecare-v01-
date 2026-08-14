using UnityEditor;

namespace Dudy.VectorTool.Editor
{
    /// <summary>
    /// When several DIFFERENT Vector Shape components share one Particle System, the hub multiplies that
    /// PS's emission so each component emits its full configured amount (see VectorShapeHub emission scaling).
    /// That multiplied value lives only at runtime — it must never be serialized to disk, or reopening would
    /// read base×factor as the new base and compound the rate on every save.
    ///
    /// We hook <see cref="AssetModificationProcessor.OnWillSaveAssets"/> rather than the scene-only
    /// EditorSceneManager.sceneSaving event because it fires for EVERY asset write — scenes AND prefabs
    /// (Prefab Mode save, Apply Overrides, SaveAsPrefabAsset) AND "Save Project". The scene-only hook misses
    /// prefab saves, which would otherwise bake the scaled emission into the prefab asset.
    ///
    /// Just before the write we restore each tracked PS to its UNSCALED base; on the next editor tick (after
    /// the save has completed) we re-apply the scale, so the file on disk always holds the user's authored
    /// emission while the live/runtime PS stays scaled.
    /// </summary>
    internal sealed class VectorShapeParticleSaveGuard : AssetModificationProcessor
    {
        private static string[] OnWillSaveAssets(string[] paths)
        {
            VectorShapeHub.EditorRestoreEmissionBeforeSave();
            EditorApplication.delayCall += VectorShapeHub.EditorReapplyEmissionAfterSave;
            return paths;
        }
    }
}
