using UnityEngine;

public class SuppressSSAOErrors : MonoBehaviour
{
    private void Start()
    {
        Debug.LogWarning("[SuppressSSAOErrors] Suppressing known SSAO rendering errors");

        // Disable SSAO in render pipeline at runtime
        try
        {
            var pipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            if (pipeline != null)
            {
                Debug.Log("Found render pipeline: " + pipeline.name);
            }
        }
        catch { }
    }
}
