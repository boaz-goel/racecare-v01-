using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Collections;

/// <summary>
/// Splash Screen Manager — displays epic neon splash with fade-in/out
/// Integrates with game audio and leads to main menu or game start
/// </summary>
public class SplashScreenManager : MonoBehaviour
{
    [SerializeField] private Image splashImage;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private Text titleText;
    [SerializeField] private Text ctaText;
    [SerializeField] private AudioClip splashMusic;
    [SerializeField] private float fadeDuration = 0.5f;
    [SerializeField] private float displayDuration = 3.0f;
    [SerializeField] private string nextScene = "MainMenu";

    private AudioSource audioSource;
    private bool skipPressed = false;

    private void Start()
    {
        // Music starts HERE, at launch (Boaz 2026-08-05: "continuous from the start of the
        // run"), not at the main menu — the bed now survives the scene change and plays
        // unbroken through the splash and menus until the race countdown takes over.
        // Ensure() is idempotent, so the menu calling it again is a no-op.
        RacingProject.GameFlow.MenuMusicSynth.Ensure();

        // Setup
        Setup();

        // Start splash sequence
        StartCoroutine(ShowSplashSequence());
    }

    private void Update()
    {
        if (!skipPressed && Input.anyKeyDown)
            SkipSplash();
    }

    private void Setup()
    {
        if (canvasGroup == null)
            canvasGroup = GetComponent<CanvasGroup>();

        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();

        canvasGroup.alpha = 0f;
    }

    private IEnumerator ShowSplashSequence()
    {
        // FADE IN (0.5s)
        yield return FadeIn();

        // DISPLAY (3s)
        yield return new WaitForSeconds(displayDuration);

        // FADE OUT (0.5s)
        yield return FadeOut();

        // TRANSITION TO NEXT SCENE
        if (!skipPressed)
        {
            TransitionToNextScene();
        }
    }

    private IEnumerator FadeIn()
    {
        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            canvasGroup.alpha = Mathf.Clamp01(elapsed / fadeDuration);
            yield return null;
        }
        canvasGroup.alpha = 1f;

        // Play splash music
        if (splashMusic != null && audioSource != null)
        {
            audioSource.clip = splashMusic;
            audioSource.Play();
        }
    }

    private IEnumerator FadeOut()
    {
        float elapsed = 0f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            canvasGroup.alpha = 1f - Mathf.Clamp01(elapsed / fadeDuration);
            yield return null;
        }
        canvasGroup.alpha = 0f;
    }

    private void SkipSplash()
    {
        if (!skipPressed)
        {
            skipPressed = true;
            StopAllCoroutines();
            TransitionToNextScene();
        }
    }

    private void TransitionToNextScene()
    {
        Debug.Log($"🎬 Splash complete → Loading: {nextScene}");

        // Fade to black before transition (optional)
        StartCoroutine(FadeAndLoad());
    }

    private IEnumerator FadeAndLoad()
    {
        canvasGroup.alpha = 1f;
        yield return new WaitForSeconds(0.5f);

        // Load next scene
        SceneManager.LoadScene(nextScene);
    }

    private void OnDestroy() { }
}
