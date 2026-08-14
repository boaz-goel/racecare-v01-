using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;

public class ApplyNeonThemeToAllUI
{
    [MenuItem("Build/Apply Neon Theme to All Game UI")]
    public static void ApplyNeonThemeToGame()
    {
        Debug.Log("🎆 Applying neon theme to entire game...");

        // Get all scenes in build settings
        string[] sceneNames = new string[]
        {
            "Assets/_Project/Scenes/SplashScreen.unity",
            "Assets/_Project/Scenes/MainMenu.unity",
            "Assets/_Project/Scenes/Race_StaticAlley.unity",
            "Assets/_Project/Scenes/Race_DriftwoodBay.unity",
            "Assets/_Project/Scenes/Race_TropicanaDownhill.unity",
            "Assets/_Project/Scenes/Race_VulturePass.unity"
        };

        foreach (string scenePath in sceneNames)
        {
            if (!System.IO.File.Exists(scenePath))
            {
                Debug.LogWarning($"Scene not found: {scenePath}");
                continue;
            }

            Debug.Log($"Theming scene: {scenePath}");
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

            // Find and theme all buttons
            Button[] buttons = Object.FindObjectsByType<Button>(FindObjectsSortMode.None);
            foreach (Button btn in buttons)
            {
                ThemeButton(btn);
                if (btn.GetComponent<AnimatedNeonButton>() == null)
                {
                    btn.gameObject.AddComponent<AnimatedNeonButton>();
                }
            }

            // Find and theme all text
            Text[] texts = Object.FindObjectsByType<Text>(FindObjectsSortMode.None);
            foreach (Text txt in texts)
            {
                ThemeText(txt);
            }

            // Find and theme all panels
            Image[] images = Object.FindObjectsByType<Image>(FindObjectsSortMode.None);
            foreach (Image img in images)
            {
                ThemePanel(img);
            }

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        }

        Debug.Log("✅ Neon theme applied to all UI!");
        Debug.Log("Colors: Magenta #FF00FF, Cyan #00FFFF, Yellow #FFFF00");
    }

    static void ThemeButton(Button button)
    {
        var image = button.GetComponent<Image>();
        if (image == null) return;

        var text = button.GetComponentInChildren<Text>();

        // Determine button type by name
        if (button.name.Contains("Play") || button.name.Contains("Start") || button.name.Contains("Go") || button.name.Contains("Race"))
        {
            image.color = new Color(1f, 1f, 0f, 1f); // Yellow - primary action
            if (text) text.color = new Color(0.02f, 0.02f, 0.08f, 1f); // Dark purple text
        }
        else if (button.name.Contains("Cancel") || button.name.Contains("Back") || button.name.Contains("Quit") || button.name.Contains("Close"))
        {
            image.color = new Color(1f, 0f, 1f, 1f); // Magenta - danger
            if (text) text.color = Color.white;
        }
        else
        {
            image.color = new Color(0f, 1f, 1f, 1f); // Cyan - secondary
            if (text) text.color = new Color(0.02f, 0.02f, 0.08f, 1f);
        }

        // Add glow outline
        if (text != null)
        {
            var outline = text.GetComponent<Outline>();
            if (outline == null)
            {
                outline = text.gameObject.AddComponent<Outline>();
                outline.effectColor = image.color * 0.6f;
                outline.effectDistance = new Vector2(1.5f, 1.5f);
            }
        }
    }

    static void ThemeText(Text text)
    {
        if (text == null || text.GetComponentInParent<Button>() != null) return;

        // Title text: white bold
        if (text.name.Contains("Title") || text.name.Contains("Heading"))
        {
            text.color = Color.white;
            text.fontStyle = FontStyle.Bold;
            text.fontSize = Mathf.Max(text.fontSize, 50);
        }
        // Subtitle/labels: cyan
        else if (text.name.Contains("Subtitle") || text.name.Contains("Label") || text.name.Contains("Description"))
        {
            text.color = new Color(0f, 1f, 1f, 1f);
            text.fontSize = Mathf.Max(text.fontSize, 30);
        }
        // Stats/values: yellow
        else if (text.name.Contains("Stat") || text.name.Contains("Value") || text.name.Contains("Score"))
        {
            text.color = new Color(1f, 1f, 0f, 1f);
        }
        // Default: white
        else
        {
            text.color = Color.white;
        }

        // Add subtle glow
        var outline = text.GetComponent<Outline>();
        if (outline == null)
        {
            outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = text.color * 0.4f;
            outline.effectDistance = new Vector2(1f, 1f);
        }
    }

    static void ThemePanel(Image image)
    {
        if (image == null) return;

        // Skip buttons and already-styled elements
        if (image.GetComponent<Button>() != null) return;
        if (image.name.Contains("Logo") || image.name.Contains("Icon")) return;

        // Apply dark background to panels
        if (image.name.Contains("Panel") || image.name.Contains("Background") || image.name.Contains("Container"))
        {
            image.color = new Color(0.02f, 0.02f, 0.08f, 1f); // Dark purple

            // Add cyan border
            var outline = image.GetComponent<Outline>();
            if (outline == null)
            {
                outline = image.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(0f, 1f, 1f, 0.5f);
                outline.effectDistance = new Vector2(2, 2);
            }
        }
    }
}
