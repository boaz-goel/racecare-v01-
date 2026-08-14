using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Unified neon UI theme for entire game
/// Applies magenta, cyan, yellow color scheme with glow effects to all UI elements
/// </summary>
public class NeonUITheme : MonoBehaviour
{
    [Header("Color Palette")]
    public static Color ColorMagenta = new Color(1f, 0f, 1f, 1f); // #FF00FF
    public static Color ColorCyan = new Color(0f, 1f, 1f, 1f);    // #00FFFF
    public static Color ColorYellow = new Color(1f, 1f, 0f, 1f);  // #FFFF00
    public static Color ColorWhite = Color.white;
    public static Color ColorDarkPurple = new Color(0.02f, 0.02f, 0.08f, 1f);
    public static Color ColorGray = new Color(0.2f, 0.2f, 0.3f, 1f);

    [Header("Button Styles")]
    public Button primaryButton;    // Yellow CTA
    public Button secondaryButton;  // Cyan alt
    public Button dangerButton;     // Magenta destructive

    private void Start()
    {
        ApplyThemeToScene();
    }

    public void ApplyThemeToScene()
    {
        // Find all buttons in scene
        Button[] allButtons = FindObjectsOfType<Button>();

        foreach (Button btn in allButtons)
        {
            ApplyButtonStyle(btn);
            AddGlowEffect(btn);
        }

        // Find all text elements
        Text[] allTexts = FindObjectsOfType<Text>();
        foreach (Text txt in allTexts)
        {
            ApplyTextStyle(txt);
        }

        // Find all panel backgrounds
        Image[] allImages = FindObjectsOfType<Image>();
        foreach (Image img in allImages)
        {
            ApplyPanelStyle(img);
        }
    }

    public void ApplyButtonStyle(Button button)
    {
        if (button == null) return;

        var image = button.GetComponent<Image>();
        if (image == null) return;

        // Determine button type by name or tag
        if (button.name.Contains("Play") || button.name.Contains("Start") || button.name.Contains("Go"))
        {
            // Primary action: Yellow
            image.color = ColorYellow;
            button.GetComponentInChildren<Text>().color = ColorDarkPurple;
        }
        else if (button.name.Contains("Cancel") || button.name.Contains("Back") || button.name.Contains("Quit"))
        {
            // Danger: Magenta
            image.color = ColorMagenta;
            button.GetComponentInChildren<Text>().color = ColorWhite;
        }
        else
        {
            // Secondary: Cyan
            image.color = ColorCyan;
            button.GetComponentInChildren<Text>().color = ColorDarkPurple;
        }

        // Add hover effect
        var colors = button.colors;
        colors.normalColor = image.color;
        colors.highlightedColor = image.color * 1.2f; // Brighter on hover
        colors.pressedColor = image.color * 0.8f;     // Dimmer when pressed
        button.colors = colors;
    }

    public void ApplyTextStyle(Text text)
    {
        if (text == null || text.GetComponentInParent<Button>() != null) return; // Skip button text

        // Determine text type by name
        if (text.name.Contains("Title") || text.name.Contains("Heading"))
        {
            text.color = ColorWhite;
            text.fontSize = Mathf.Max(text.fontSize, 50);
            text.fontStyle = FontStyle.Bold;
        }
        else if (text.name.Contains("Subtitle") || text.name.Contains("Label"))
        {
            text.color = ColorCyan;
            text.fontSize = Mathf.Max(text.fontSize, 30);
        }
        else if (text.name.Contains("Stat") || text.name.Contains("Value"))
        {
            text.color = ColorYellow;
        }
        else
        {
            text.color = ColorWhite;
        }
    }

    public void ApplyPanelStyle(Image image)
    {
        if (image == null) return;

        var button = image.GetComponent<Button>();
        if (button != null) return; // Already styled as button

        // Check if it's a panel/background
        if (image.name.Contains("Panel") || image.name.Contains("Background") || image.name.Contains("Container"))
        {
            image.color = ColorDarkPurple;

            // Add border effect
            var outline = image.gameObject.GetComponent<Outline>();
            if (outline == null)
            {
                outline = image.gameObject.AddComponent<Outline>();
                outline.effectColor = ColorCyan;
                outline.effectDistance = new Vector2(2, 2);
            }
        }
    }

    public void AddGlowEffect(Button button)
    {
        if (button == null) return;

        var text = button.GetComponentInChildren<Text>();
        if (text == null) return;

        // Add outline for glow effect
        var outline = text.gameObject.GetComponent<Outline>();
        if (outline == null)
        {
            outline = text.gameObject.AddComponent<Outline>();
        }

        var buttonImage = button.GetComponent<Image>();
        if (buttonImage != null)
        {
            // Match outline color to button color
            outline.effectColor = buttonImage.color * 0.6f;
            outline.effectDistance = new Vector2(1.5f, 1.5f);
        }
    }

    /// <summary>
    /// Create a styled button with neon theme
    /// </summary>
    public static Button CreateNeonButton(Transform parent, string buttonText, Color themeColor)
    {
        var buttonGO = new GameObject("NeonButton");
        buttonGO.transform.SetParent(parent);

        var button = buttonGO.AddComponent<Button>();
        var image = buttonGO.AddComponent<Image>();
        image.color = themeColor;

        var rect = buttonGO.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(300, 80);

        // Add text
        var textGO = new GameObject("Text");
        textGO.transform.SetParent(buttonGO.transform);
        var text = textGO.AddComponent<Text>();
        text.text = buttonText;
        text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.fontSize = 40;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = ColorDarkPurple;

        var textRect = textGO.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        // Add glow outline
        var outline = text.gameObject.AddComponent<Outline>();
        outline.effectColor = themeColor * 0.6f;
        outline.effectDistance = new Vector2(1.5f, 1.5f);

        return button;
    }
}
