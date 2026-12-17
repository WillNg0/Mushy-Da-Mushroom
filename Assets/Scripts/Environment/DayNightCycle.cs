using System;
using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
public sealed class DayNightCycle : MonoBehaviour
{
    private const float HoursPerDay = 24f;
    private const float HoursPerPhase = 6f;
    private static readonly int SkyOpacity = Shader.PropertyToID("_SkyOpacity");
    private static readonly int MoonDirection = Shader.PropertyToID("_MoonDirection");

    [Serializable]
    private struct LightingPreset
    {
        [Min(0f)] public float sunIntensity;
        [ColorUsage(false)] public Color sunColor;
        [ColorUsage(false, true)] public Color ambientColor;
        [ColorUsage(false)] public Color fogColor;
    }

    [Header("Clock")]
    [SerializeField, Min(1f)] private float cycleDurationSeconds = 240f;
    [SerializeField, Range(0f, HoursPerDay)] private float startingHour = 12f;
    [SerializeField] private bool freezeTime;

    [Header("Sun and Moon")]
    [SerializeField] private Light directionalLight;
    [SerializeField, Tooltip("Compass heading of the sun's path.")]
    private float sunAzimuth = -30f;
    [SerializeField, Range(10f, 70f)] private float midnightMoonElevation = 35f;

    [Header("Lighting Presets")]
    [SerializeField] private LightingPreset midnight = new LightingPreset
    {
        sunIntensity = 0.42f,
        sunColor = new Color(0.58f, 0.68f, 0.95f),
        ambientColor = new Color(0.39f, 0.45f, 0.57f),
        fogColor = new Color(0.18f, 0.20f, 0.34f)
    };

    [SerializeField] private LightingPreset sunrise = new LightingPreset
    {
        sunIntensity = 0.35f,
        sunColor = new Color(1f, 0.72f, 0.52f),
        ambientColor = new Color(0.49f, 0.43f, 0.51f),
        fogColor = new Color(0.68f, 0.49f, 0.53f)
    };

    [SerializeField] private LightingPreset midday = new LightingPreset
    {
        sunIntensity = 1f,
        sunColor = new Color(1f, 0.97f, 0.89f),
        ambientColor = new Color(0.58f, 0.62f, 0.68f),
        fogColor = new Color(0.73f, 0.82f, 0.90f)
    };

    [SerializeField] private LightingPreset sunset = new LightingPreset
    {
        sunIntensity = 0.35f,
        sunColor = new Color(1f, 0.65f, 0.30f),
        ambientColor = new Color(0.53f, 0.41f, 0.46f),
        fogColor = new Color(0.76f, 0.48f, 0.38f)
    };

    /// <summary>The current in-game hour, from midnight (0) up to 24.</summary>
    public float CurrentHour { get; private set; }

    private Color daytimeEquator;
    private Color daytimeGround;
    private MeshRenderer nightSky;
    private Mesh skyMesh;
    private Material skyMaterial;

    private void Reset()
    {
        if (TryGetComponent(out Light light) && light.type == LightType.Directional)
            directionalLight = light;
    }

    private void Awake()
    {
        if (directionalLight == null && TryGetComponent(out Light light))
            directionalLight = light;

        CurrentHour = Mathf.Repeat(startingHour, HoursPerDay);
        daytimeEquator = RenderSettings.ambientEquatorColor;
        daytimeGround = RenderSettings.ambientGroundColor;
    }

    private void OnEnable()
    {
        if (directionalLight == null || directionalLight.type != LightType.Directional)
        {
            Debug.LogWarning("DayNightCycle requires an existing directional light.", this);
            enabled = false;
            return;
        }

        if (nightSky == null)
            CreateNightSky();

        ApplyLighting();
    }

    private void OnDisable()
    {
        if (nightSky != null)
            nightSky.enabled = false;
    }

    private void OnDestroy()
    {
        if (nightSky != null)
            Destroy(nightSky.gameObject);
        if (skyMesh != null)
            Destroy(skyMesh);
        if (skyMaterial != null)
            Destroy(skyMaterial);
    }

    private void Update()
    {
        if (freezeTime || Time.deltaTime <= 0f || directionalLight == null)
            return;

        float hoursPerSecond = HoursPerDay / Mathf.Max(1f, cycleDurationSeconds);
        SetTimeOfDay(CurrentHour + Time.deltaTime * hoursPerSecond);
    }

    /// <summary>Sets the in-game hour and refreshes active lighting, even when frozen.</summary>
    public void SetTimeOfDay(float hour)
    {
        CurrentHour = Mathf.Repeat(hour, HoursPerDay);
        if (Application.isPlaying && isActiveAndEnabled && directionalLight != null)
            ApplyLighting();
    }

    private void ApplyLighting()
    {
        float phase = CurrentHour / HoursPerPhase;
        int phaseIndex = (int)phase;
        float blend = Mathf.SmoothStep(0f, 1f, phase - phaseIndex);

        float hoursAfterSunrise = CurrentHour - HoursPerPhase;
        bool isNight = hoursAfterSunrise < 0f || hoursAfterSunrise >= 12f;
        float nightOpacity = 0f;
        float pitch;
        float azimuth = sunAzimuth;

        if (isNight)
        {
            float nightProgress = Mathf.Repeat(CurrentHour - 18f, HoursPerDay) / 12f;
            float easedProgress = Mathf.SmoothStep(0f, 1f, nightProgress);
            pitch = Mathf.Sin(easedProgress * Mathf.PI) * midnightMoonElevation;
            azimuth += 180f * (1f + easedProgress);
            nightOpacity = Mathf.SmoothStep(0f, 1f, Mathf.Min(nightProgress, 1f - nightProgress) * 4f);
        }
        else
        {
            pitch = Mathf.SmoothStep(0f, 180f, hoursAfterSunrise / 12f);
        }

        directionalLight.transform.rotation = Quaternion.Euler(pitch, azimuth, 0f);
        UpdateNightSky(nightOpacity);

        switch (phaseIndex)
        {
            case 0: BlendLighting(in midnight, in sunrise, blend, nightOpacity); break;
            case 1: BlendLighting(in sunrise, in midday, blend, nightOpacity); break;
            case 2: BlendLighting(in midday, in sunset, blend, nightOpacity); break;
            default: BlendLighting(in sunset, in midnight, blend, nightOpacity); break;
        }
    }

    private void BlendLighting(in LightingPreset from, in LightingPreset to, float blend, float nightOpacity)
    {
        directionalLight.intensity = Mathf.Lerp(from.sunIntensity, to.sunIntensity, blend);
        directionalLight.color = Color.Lerp(from.sunColor, to.sunColor, blend);
        Color ambient = Color.Lerp(from.ambientColor, to.ambientColor, blend);
        RenderSettings.ambientLight = ambient;
        if (RenderSettings.ambientMode == AmbientMode.Trilight)
        {
            RenderSettings.ambientEquatorColor = Color.Lerp(daytimeEquator, ambient * 0.88f, nightOpacity);
            RenderSettings.ambientGroundColor = Color.Lerp(daytimeGround, ambient * 0.72f, nightOpacity);
        }

        RenderSettings.fogColor = Color.Lerp(from.fogColor, to.fogColor, blend);
    }

    private void CreateNightSky()
    {
        Shader shader = Resources.Load<Shader>("MushyNightSky");
        if (shader == null || !shader.isSupported)
        {
            Debug.LogWarning("DayNightCycle could not load the night sky shader.", this);
            return;
        }

        skyMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
        // The shader places this triangle at the far plane, behind scene geometry.
        skyMesh = new Mesh { name = "Night Sky Triangle", hideFlags = HideFlags.DontSave };
        skyMesh.vertices = new[] { new Vector3(-1f, -1f), new Vector3(-1f, 3f), new Vector3(3f, -1f) };
        skyMesh.triangles = new[] { 0, 1, 2 };
        skyMesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
        skyMesh.UploadMeshData(true);

        var skyObject = new GameObject("Night Sky Overlay") { hideFlags = HideFlags.DontSave, layer = gameObject.layer };
        skyObject.transform.SetParent(transform, false);
        skyObject.AddComponent<MeshFilter>().sharedMesh = skyMesh;
        nightSky = skyObject.AddComponent<MeshRenderer>();
        nightSky.sharedMaterial = skyMaterial;
        nightSky.shadowCastingMode = ShadowCastingMode.Off;
        nightSky.receiveShadows = false;
        nightSky.lightProbeUsage = LightProbeUsage.Off;
        nightSky.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    private void UpdateNightSky(float opacity)
    {
        if (nightSky == null)
            return;

        nightSky.enabled = opacity > 0f;
        if (nightSky.enabled)
        {
            skyMaterial.SetFloat(SkyOpacity, opacity);
            skyMaterial.SetVector(MoonDirection, -directionalLight.transform.forward);
        }
    }
}
