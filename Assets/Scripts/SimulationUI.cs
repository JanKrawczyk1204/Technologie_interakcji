using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class SimulationUI : MonoBehaviour
{
    public BoidsManager boidsManager;

    [Header("Liczniki (lewy gorny rog)")]
    public TextMeshProUGUI statsText;

    [Header("Panele")]
    public GameObject parametersPanel;
    public GameObject pausePanel;
    public GameObject startMenuPanel;

    [Header("Suwaki")]
    public Slider fishCountSlider;
    public Slider separationSlider;
    public Slider alignmentSlider;
    public Slider cohesionSlider;
    public Slider radiusSlider;
    public Slider speedSlider;
    public Slider fearSlider;

    private float fpsTimer;
    private int frameCount;
    private float currentFps;

    void Start()
    {
        SyncSlidersFromManager();
        if (pausePanel != null) pausePanel.SetActive(false);
    }

    void Update()
    {
        // Licznik FPS
        frameCount++;
        fpsTimer += Time.unscaledDeltaTime;
        if (fpsTimer >= 0.5f)
        {
            currentFps = frameCount / fpsTimer;
            frameCount = 0;
            fpsTimer = 0f;
        }

        if (boidsManager != null)
        {
            if (statsText != null)
            {
                statsText.text = $"FPS: {currentFps:0}\nRyby: {boidsManager.ActiveFishCount}\nDrapiezniki: {boidsManager.ActivePredatorCount}";
            }

            // Synchronizuj suwak w dół, gdy drapieżniki zjadają ryby
            if (fishCountSlider != null && !Mathf.Approximately(fishCountSlider.value, boidsManager.ActiveFishCount))
            {
                fishCountSlider.SetValueWithoutNotify(boidsManager.ActiveFishCount);
            }
        }

        var kb = Keyboard.current;
        if (kb == null) return;

        // Tab: zwijanie / rozwijanie panelu parametrów
        if (kb.tabKey.wasPressedThisFrame && parametersPanel != null)
            parametersPanel.SetActive(!parametersPanel.activeSelf);

        // ESC: pauza
        if (kb.escapeKey.wasPressedThisFrame)
            TogglePause();
    }

    public void StartSimulation()
    {
        if (startMenuPanel != null) startMenuPanel.SetActive(false);
        Time.timeScale = 1f;
    }

    public void TogglePause()
    {
        if (pausePanel == null) return;
        bool willPause = !pausePanel.activeSelf;
        pausePanel.SetActive(willPause);
        Time.timeScale = willPause ? 0f : 1f;
    }

    public void ResetSimulation()
    {
        boidsManager.ResetSimulation();
        SyncSlidersFromManager();
    }

    public void QuitGame()
    {
        Application.Quit();
    }

    void SyncSlidersFromManager()
    {
        if (fishCountSlider != null) { fishCountSlider.minValue = 0; fishCountSlider.maxValue = 1500; fishCountSlider.value = boidsManager.targetFishCount; fishCountSlider.onValueChanged.AddListener(v => boidsManager.SetFishCount((int)v)); }
        if (separationSlider != null) { separationSlider.minValue = 0f; separationSlider.maxValue = 5f; separationSlider.value = boidsManager.separationWeight; separationSlider.onValueChanged.AddListener(v => boidsManager.separationWeight = v); }
        if (alignmentSlider != null) { alignmentSlider.minValue = 0f; alignmentSlider.maxValue = 5f; alignmentSlider.value = boidsManager.alignmentWeight; alignmentSlider.onValueChanged.AddListener(v => boidsManager.alignmentWeight = v); }
        if (cohesionSlider != null) { cohesionSlider.minValue = 0f; cohesionSlider.maxValue = 5f; cohesionSlider.value = boidsManager.cohesionWeight; cohesionSlider.onValueChanged.AddListener(v => boidsManager.cohesionWeight = v); }
        if (radiusSlider != null) { radiusSlider.minValue = 1f; radiusSlider.maxValue = 15f; radiusSlider.value = boidsManager.neighborRadius; radiusSlider.onValueChanged.AddListener(v => boidsManager.neighborRadius = v); }
        if (speedSlider != null) { speedSlider.minValue = 1f; speedSlider.maxValue = 20f; speedSlider.value = boidsManager.maxSpeed; speedSlider.onValueChanged.AddListener(v => boidsManager.maxSpeed = v); }
        if (fearSlider != null) { fearSlider.minValue = 0f; fearSlider.maxValue = 10f; fearSlider.value = boidsManager.fearWeight; fearSlider.onValueChanged.AddListener(v => boidsManager.fearWeight = v); }
    }
}