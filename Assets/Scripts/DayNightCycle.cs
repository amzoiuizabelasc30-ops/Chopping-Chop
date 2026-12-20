using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Changes the lighting from day to night when LevelController says night has started,
/// and back to day when a new day starts.
/// Put it on an empty GameObject called "DayNightCycle" and drag the Directional Light into "Sun".
/// Nothing here is saved into the scene: all changes happen only while playing.
/// </summary>
public class DayNightCycle : MonoBehaviour
{
    [Header("Sun / Moon")]
    [Tooltip("The scene's Directional Light. Left empty = uses the scene's sun.")]
    public Light sun;
    public Vector3 dayRotation = new Vector3(50f, -30f, 0f);
    public Vector3 nightRotation = new Vector3(35f, 150f, 0f);
    public Color dayColor = new Color(1f, 0.95f, 0.84f);
    public Color nightColor = new Color(0.45f, 0.55f, 0.9f);
    public float dayIntensity = 1.2f;
    public float nightIntensity = 0.06f;

    [Header("Ambient light (shadows / dark areas)")]
    public bool controlAmbient = true;
    public Color daySky = new Color(0.75f, 0.80f, 0.90f);
    public Color dayEquator = new Color(0.60f, 0.62f, 0.66f);
    public Color dayGround = new Color(0.35f, 0.33f, 0.30f);
    public Color nightSky = new Color(0.05f, 0.07f, 0.14f);
    public Color nightEquator = new Color(0.03f, 0.04f, 0.08f);
    public Color nightGround = new Color(0.01f, 0.01f, 0.03f);

    [Header("Sky")]
    public float daySkyboxExposure = 1f;
    public float nightSkyboxExposure = 0.1f;

    [Header("Fog (spooky at night)")]
    public bool controlFog = true;
    public Color dayFogColor = new Color(0.80f, 0.85f, 0.90f);
    public Color nightFogColor = new Color(0.02f, 0.03f, 0.06f);
    public float dayFogDensity = 0.002f;
    public float nightFogDensity = 0.03f;

    [Header("Optional extras")]
    [Tooltip("A URP Volume with night effects (e.g. Color Adjustments, Vignette). Weight goes 0 → 1 at night.")]
    public Volume nightVolume;
    [Tooltip("Lanterns, lamp posts, campfire... switched on at night.")]
    public Light[] nightLights;

    [Header("Timing")]
    [Tooltip("Seconds the sunset takes.")]
    public float transitionDuration = 4f;

    /// <summary>0 = full day, 1 = full night.</summary>
    public float NightAmount { get; private set; }

    Coroutine fadeRoutine;
    Material skyboxCopy;

    void Awake()
    {
        if (sun == null) sun = RenderSettings.sun;
        if (sun == null)
        {
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { sun = l; break; }
        }
        if (sun == null) Debug.LogWarning("[DayNightCycle] No Directional Light found for the sun.");

        // Work on a copy of the skybox so the real material file never changes (no surprise Git changes!).
        if (RenderSettings.skybox != null)
        {
            skyboxCopy = new Material(RenderSettings.skybox);
            RenderSettings.skybox = skyboxCopy;
        }

        if (controlAmbient) RenderSettings.ambientMode = AmbientMode.Trilight;
        if (controlFog)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
        }

        Apply(0f);
    }

    void OnEnable()
    {
        LevelController.OnDayStarted += HandleDayStarted;
        LevelController.OnNightStarted += HandleNightStarted;
    }

    void OnDisable()
    {
        LevelController.OnDayStarted -= HandleDayStarted;
        LevelController.OnNightStarted -= HandleNightStarted;
    }

    void HandleDayStarted(int day)
    {
        // A new day starts in the morning straight away (the player slept in the camp).
        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        Apply(0f);
    }

    void HandleNightStarted()
    {
        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        fadeRoutine = StartCoroutine(FadeTo(1f));
    }

    IEnumerator FadeTo(float target)
    {
        float start = NightAmount;
        float time = 0f;
        while (time < transitionDuration)
        {
            time += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, time / transitionDuration);
            Apply(Mathf.Lerp(start, target, t));
            yield return null;
        }
        Apply(target);
        fadeRoutine = null;
    }

    /// <summary>Sets all the lighting for a point between day (0) and night (1).</summary>
    void Apply(float n)
    {
        NightAmount = n;

        if (sun != null)
        {
            sun.transform.rotation = Quaternion.Slerp(Quaternion.Euler(dayRotation), Quaternion.Euler(nightRotation), n);
            sun.color = Color.Lerp(dayColor, nightColor, n);
            sun.intensity = Mathf.Lerp(dayIntensity, nightIntensity, n);
        }

        if (controlAmbient)
        {
            RenderSettings.ambientSkyColor = Color.Lerp(daySky, nightSky, n);
            RenderSettings.ambientEquatorColor = Color.Lerp(dayEquator, nightEquator, n);
            RenderSettings.ambientGroundColor = Color.Lerp(dayGround, nightGround, n);
        }

        if (skyboxCopy != null && skyboxCopy.HasProperty("_Exposure"))
            skyboxCopy.SetFloat("_Exposure", Mathf.Lerp(daySkyboxExposure, nightSkyboxExposure, n));

        if (controlFog)
        {
            RenderSettings.fogColor = Color.Lerp(dayFogColor, nightFogColor, n);
            RenderSettings.fogDensity = Mathf.Lerp(dayFogDensity, nightFogDensity, n);
        }

        if (nightVolume != null) nightVolume.weight = n;

        if (nightLights != null)
            foreach (Light l in nightLights)
                if (l != null) l.enabled = n > 0.5f;
    }
}
