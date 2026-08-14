using UnityEngine;
using UnityEngine.UI;
using System.Collections;

/// <summary>
/// IGNITION RACING splash screen with neon animations matching HTML design
/// Magenta #FF00FF, Cyan #00FFFF, Yellow #FFFF00 with pulsing/flickering effects
/// </summary>
public class NeonSplashScreen : MonoBehaviour
{
    [Header("UI References")]
    public Text titleText;
    public Text subtitleText;
    public Text ctaText;
    public Text pressKeyText;
    public Image boltLine1;
    public Image boltLine2;
    public Image boltLine3;
    public Image backgroundImage;
    public Button startButton;
    public CanvasGroup canvasGroup;

    [Header("Animation Settings")]
    public float titleGlowSpeed = 2f;
    public float ctaPulseSpeed = 1f;
    public float boltFlickerSpeed = 0.3f;
    public float bgGlowSpeed = 4.5f;

    private Color magenta = new Color(1f, 0f, 1f, 1f);
    private Color cyan = new Color(0f, 1f, 1f, 1f);
    private Color yellow = new Color(1f, 1f, 0f, 1f);
    private Color white = Color.white;

    private float elapsedTime = 0f;

    private void Start()
    {
        InitializeUI();
        SetupAnimations();

        if (startButton != null)
            startButton.onClick.AddListener(StartRace);
    }

    private void InitializeUI()
    {
        // Title: "IGNITION RACING" in white with magenta glow
        if (titleText != null)
        {
            titleText.text = "IGNITION\nRACING";
            titleText.color = white;
            titleText.fontSize = 100;
            titleText.fontStyle = FontStyle.Bold;
        }

        // Subtitle: cyan with glow effect
        if (subtitleText != null)
        {
            subtitleText.text = "Electric • Fast • Unfiltered";
            subtitleText.color = cyan;
            subtitleText.fontSize = 40;
        }

        // CTA: yellow pulsing text
        if (ctaText != null)
        {
            ctaText.text = "PRESS TO START";
            ctaText.color = yellow;
            ctaText.fontSize = 50;
        }

        // Press key hint
        if (pressKeyText != null)
        {
            pressKeyText.text = "OR CLICK ANYWHERE";
            pressKeyText.color = cyan;
            pressKeyText.fontSize = 25;
        }

        // Background: dark purple gradient
        if (backgroundImage != null)
        {
            backgroundImage.color = new Color(0.02f, 0.02f, 0.08f, 1f);
        }

        // Bolts: glowing cyan/white lines
        if (boltLine1 != null) boltLine1.color = new Color(0f, 1f, 1f, 0.6f);
        if (boltLine2 != null) boltLine2.color = new Color(0f, 1f, 1f, 0.6f);
        if (boltLine3 != null) boltLine3.color = new Color(0f, 1f, 1f, 0.6f);
    }

    private void SetupAnimations()
    {
        // Add Outline effects for glow (requires TextMesh Pro or custom shader)
        if (titleText != null)
        {
            var outline = titleText.gameObject.AddComponent<Outline>();
            outline.effectColor = magenta;
            outline.effectDistance = new Vector2(0.2f, 0.2f);
        }

        if (ctaText != null)
        {
            var outline = ctaText.gameObject.AddComponent<Outline>();
            outline.effectColor = yellow;
            outline.effectDistance = new Vector2(0.15f, 0.15f);
        }

        if (subtitleText != null)
        {
            var outline = subtitleText.gameObject.AddComponent<Outline>();
            outline.effectColor = cyan;
            outline.effectDistance = new Vector2(0.15f, 0.15f);
        }
    }

    private void Update()
    {
        elapsedTime += Time.deltaTime;

        // Title glow pulse (2 second cycle)
        UpdateTitleGlow();

        // CTA text pulse (1 second cycle)
        UpdateCTAPulse();

        // Bolt flicker (0.3 second cycle)
        UpdateBoltFlicker();

        // Background glow pulse (4.5 second cycle)
        UpdateBackgroundGlow();

        // Input: tap/click to start
        if (Input.anyKeyDown || Input.GetMouseButtonDown(0))
        {
            StartRace();
        }
    }

    private void UpdateTitleGlow()
    {
        if (titleText == null) return;

        float cycle = Mathf.Sin(elapsedTime * Mathf.PI / titleGlowSpeed) * 0.5f + 0.5f;
        Color glowColor = Color.Lerp(magenta * 0.5f, magenta, cycle);
        titleText.color = Color.Lerp(white, white + glowColor * 0.3f, cycle * 0.5f);
    }

    private void UpdateCTAPulse()
    {
        if (ctaText == null) return;

        float cycle = Mathf.Sin(elapsedTime * Mathf.PI / ctaPulseSpeed) * 0.5f + 0.5f;
        ctaText.color = Color.Lerp(yellow * 0.8f, yellow, cycle);
    }

    private void UpdateBoltFlicker()
    {
        float flicker = Mathf.Sin(elapsedTime * Mathf.PI / boltFlickerSpeed) * 0.2f + 0.6f;

        if (boltLine1 != null)
            boltLine1.color = new Color(0f, 1f, 1f, flicker);

        if (boltLine2 != null)
            boltLine2.color = new Color(0f, 1f, 1f, flicker);

        if (boltLine3 != null)
            boltLine3.color = new Color(0f, 1f, 1f, flicker);
    }

    private void UpdateBackgroundGlow()
    {
        if (backgroundImage == null) return;

        float cycle = Mathf.Sin(elapsedTime * Mathf.PI / bgGlowSpeed) * 0.5f + 0.5f;

        // Subtle glow effect on background
        Color bgGlow = new Color(
            0.02f + cycle * 0.02f,
            0.02f,
            0.08f + cycle * 0.04f,
            1f
        );
        backgroundImage.color = bgGlow;
    }

    public void StartRace()
    {
        Debug.Log("[SPLASH] Starting race...");
        StartCoroutine(FadeAndLoad());
    }

    private IEnumerator FadeAndLoad()
    {
        float fadeDuration = 0.5f;
        float elapsed = 0f;

        if (canvasGroup != null)
        {
            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;
                canvasGroup.alpha = Mathf.Lerp(1f, 0f, elapsed / fadeDuration);
                yield return null;
            }
        }

        // Load first race scene
        UnityEngine.SceneManagement.SceneManager.LoadScene("Race_StaticAlley");
    }
}
