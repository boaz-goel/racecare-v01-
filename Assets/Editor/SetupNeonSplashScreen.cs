using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.UI;

public class SetupNeonSplashScreen
{
    [MenuItem("Build/Setup Neon Splash Screen")]
    public static void SetupSplashScreen()
    {
        Debug.Log("🎆 Setting up IGNITION RACING neon splash screen...");

        // Load or create splash scene
        var scene = EditorSceneManager.OpenScene("Assets/_Project/Scenes/SplashScreen.unity", OpenSceneMode.Single);

        // Clear existing canvas
        var existingCanvas = Object.FindFirstObjectByType<Canvas>();
        if (existingCanvas != null)
            Object.DestroyImmediate(existingCanvas.gameObject);

        // Create Main Canvas
        var canvasGO = new GameObject("Canvas");
        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        var canvasScaler = canvasGO.AddComponent<CanvasScaler>();
        canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        canvasScaler.referenceResolution = new Vector2(1920, 1080);

        var canvasGroup = canvasGO.AddComponent<CanvasGroup>();

        // Background Image
        var bgGO = new GameObject("Background");
        bgGO.transform.SetParent(canvasGO.transform);
        var bgImage = bgGO.AddComponent<Image>();
        bgImage.color = new Color(0.02f, 0.02f, 0.08f, 1f); // Dark purple
        var bgRect = bgGO.GetComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;
        bgGO.GetComponent<LayoutElement>().preferredHeight = -1;

        // Title Text
        var titleGO = new GameObject("Title");
        titleGO.transform.SetParent(canvasGO.transform);
        var titleText = titleGO.AddComponent<Text>();
        titleText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        titleText.text = "IGNITION\nRACING";
        titleText.fontSize = 100;
        titleText.fontStyle = FontStyle.Bold;
        titleText.color = Color.white;
        titleText.alignment = TextAnchor.UpperRight;
        var titleRect = titleGO.GetComponent<RectTransform>();
        titleRect.anchoredPosition = new Vector2(-150, -200);
        titleRect.sizeDelta = new Vector2(800, 400);

        // Subtitle Text
        var subtitleGO = new GameObject("Subtitle");
        subtitleGO.transform.SetParent(canvasGO.transform);
        var subtitleText = subtitleGO.AddComponent<Text>();
        subtitleText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        subtitleText.text = "Electric • Fast • Unfiltered";
        subtitleText.fontSize = 40;
        subtitleText.color = new Color(0f, 1f, 1f, 1f); // Cyan
        subtitleText.alignment = TextAnchor.UpperRight;
        var subtitleRect = subtitleGO.GetComponent<RectTransform>();
        subtitleRect.anchoredPosition = new Vector2(-150, -380);
        subtitleRect.sizeDelta = new Vector2(600, 100);

        // CTA Text
        var ctaGO = new GameObject("CTAText");
        ctaGO.transform.SetParent(canvasGO.transform);
        var ctaText = ctaGO.AddComponent<Text>();
        ctaText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        ctaText.text = "PRESS TO START";
        ctaText.fontSize = 50;
        ctaText.fontStyle = FontStyle.Bold;
        ctaText.color = new Color(1f, 1f, 0f, 1f); // Yellow
        ctaText.alignment = TextAnchor.LowerRight;
        var ctaRect = ctaGO.GetComponent<RectTransform>();
        ctaRect.anchoredPosition = new Vector2(-150, 150);
        ctaRect.sizeDelta = new Vector2(600, 150);

        // Press Key Hint
        var pressKeyGO = new GameObject("PressKeyText");
        pressKeyGO.transform.SetParent(canvasGO.transform);
        var pressKeyText = pressKeyGO.AddComponent<Text>();
        pressKeyText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        pressKeyText.text = "OR CLICK ANYWHERE";
        pressKeyText.fontSize = 25;
        pressKeyText.color = new Color(0f, 1f, 1f, 1f); // Cyan
        pressKeyText.alignment = TextAnchor.LowerRight;
        var pressKeyRect = pressKeyGO.GetComponent<RectTransform>();
        pressKeyRect.anchoredPosition = new Vector2(-150, 80);
        pressKeyRect.sizeDelta = new Vector2(500, 80);

        // Bolt Lines (accent elements)
        CreateBoltLine("Bolt1", canvasGO.transform, 400, 3, new Color(0f, 1f, 1f, 0.6f)); // Top horizontal
        CreateBoltLine("Bolt2", canvasGO.transform, 400, 2, new Color(0f, 1f, 1f, 0.6f)); // Bottom horizontal

        // Create Start Button
        var buttonGO = new GameObject("StartButton");
        buttonGO.transform.SetParent(canvasGO.transform);
        var button = buttonGO.AddComponent<Button>();
        var buttonImage = buttonGO.AddComponent<Image>();
        buttonImage.color = new Color(1f, 1f, 0f, 0.8f); // Yellow
        var buttonRect = buttonGO.GetComponent<RectTransform>();
        buttonRect.sizeDelta = new Vector2(300, 100);
        buttonRect.anchoredPosition = new Vector2(0, -100);

        // Button Text
        var btnTextGO = new GameObject("Text");
        btnTextGO.transform.SetParent(buttonGO.transform);
        var btnText = btnTextGO.AddComponent<Text>();
        btnText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        btnText.text = "PLAY";
        btnText.fontSize = 50;
        btnText.fontStyle = FontStyle.Bold;
        btnText.alignment = TextAnchor.MiddleCenter;
        var btnTextRect = btnTextGO.GetComponent<RectTransform>();
        btnTextRect.anchorMin = Vector2.zero;
        btnTextRect.anchorMax = Vector2.one;
        btnTextRect.offsetMin = Vector2.zero;
        btnTextRect.offsetMax = Vector2.zero;

        // Add NeonSplashScreen script
        var neonScript = canvasGO.AddComponent<NeonSplashScreen>();
        neonScript.titleText = titleText;
        neonScript.subtitleText = subtitleText;
        neonScript.ctaText = ctaText;
        neonScript.pressKeyText = pressKeyText;
        neonScript.backgroundImage = bgImage;
        neonScript.startButton = button;
        neonScript.canvasGroup = canvasGroup;

        EditorSceneManager.SaveScene(scene);
        Debug.Log("✅ Neon splash screen ready! Scene saved.");
        Debug.Log("📍 Animations: Title glow, CTA pulse, Bolt flicker, Background glow");
    }

    static void CreateBoltLine(string name, Transform parent, float width, float height, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent);
        var image = go.AddComponent<Image>();
        image.color = color;
        var rect = go.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(width, height);
    }
}
