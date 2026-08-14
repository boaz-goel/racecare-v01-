using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>
/// Animated neon button with pulse and glow effects on hover
/// </summary>
public class AnimatedNeonButton : MonoBehaviour
{
    public Button button;
    public Image buttonImage;
    public Text buttonText;

    [Header("Animation")]
    public float pulseSpeed = 1f;
    public float glowIntensity = 1.2f;

    private Color originalColor;
    private bool isHovered = false;
    private float elapsedTime = 0f;

    private void Start()
    {
        if (button == null) button = GetComponent<Button>();
        if (buttonImage == null) buttonImage = GetComponent<Image>();
        if (buttonText == null) buttonText = GetComponentInChildren<Text>();

        originalColor = buttonImage.color;

        // Add event listeners
        EventTrigger trigger = gameObject.AddComponent<EventTrigger>();

        // Hover enter
        EventTrigger.Entry pointerEnter = new EventTrigger.Entry();
        pointerEnter.eventID = EventTriggerType.PointerEnter;
        pointerEnter.callback.AddListener((data) => OnPointerEnter());
        trigger.triggers.Add(pointerEnter);

        // Hover exit
        EventTrigger.Entry pointerExit = new EventTrigger.Entry();
        pointerExit.eventID = EventTriggerType.PointerExit;
        pointerExit.callback.AddListener((data) => OnPointerExit());
        trigger.triggers.Add(pointerExit);
    }

    private void Update()
    {
        if (isHovered)
        {
            elapsedTime += Time.deltaTime;

            // Pulse effect
            float pulse = Mathf.Sin(elapsedTime * Mathf.PI / pulseSpeed) * 0.5f + 0.5f;
            buttonImage.color = Color.Lerp(originalColor, originalColor * glowIntensity, pulse);

            // Glow text
            if (buttonText != null)
            {
                var outline = buttonText.GetComponent<Outline>();
                if (outline != null)
                {
                    outline.effectDistance = new Vector2(2f + pulse, 2f + pulse);
                }
            }
        }
    }

    public void OnPointerEnter()
    {
        isHovered = true;
        elapsedTime = 0f;

        // Play sound effect if available
        if (GetComponent<AudioSource>() != null)
        {
            GetComponent<AudioSource>().Play();
        }
    }

    public void OnPointerExit()
    {
        isHovered = false;
        buttonImage.color = originalColor;

        if (buttonText != null)
        {
            var outline = buttonText.GetComponent<Outline>();
            if (outline != null)
            {
                outline.effectDistance = new Vector2(1.5f, 1.5f);
            }
        }
    }
}
