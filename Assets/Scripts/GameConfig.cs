using UnityEngine;

namespace Sprout
{
    // Every number you might want to tweak, in one asset.
    // Make one with Assets > Create > Sprout > Game Config, then tune it for your plant.
    [CreateAssetMenu(fileName = "GameConfig", menuName = "Sprout/Game Config")]
    public class GameConfig : ScriptableObject
    {
        [Header("Network")]
        [Tooltip("UDP port the ESP32 sends to.")]
        public int udpPort = 5005;
        [Tooltip("Packets whose \"id\" doesn't match this are ignored.")]
        public string plantId = "plant1";
        [Tooltip("No packet for this long marks the sensor offline.")]
        public float offlineTimeoutSeconds = 15f;

        [Header("Calibration (raw ADC, 0-4095)")]
        [Tooltip("Used until the player captures their own Dry value.")]
        public int defaultDryRaw = 3000;
        [Tooltip("Used until the player captures their own Wet value.")]
        public int defaultWetRaw = 1300;
        [Tooltip("Each calibration capture averages readings over this long.")]
        public float calibrationCaptureSeconds = 5f;

        [Header("Smoothing")]
        [Tooltip("Moving average length, in readings.")]
        public int smoothingSamples = 5;
        [Tooltip("Moisture must pass a band edge by this many points before the mood changes.")]
        public float hysteresisMargin = 3f;

        [Header("Mood bands (upper edge of each band, moisture %)")]
        public float parchedMax = 15f;
        public float thirstyMax = 35f;
        public float happyMax = 70f;
        public float contentMax = 85f;
        // Anything at or above contentMax is Soggy.

        [Header("Watering reaction")]
        [Tooltip("Smoothed moisture must rise this many points...")]
        public float wateringRisePoints = 10f;
        [Tooltip("...within this many seconds to count as a watering.")]
        public float wateringWindowSeconds = 30f;
        [Tooltip("One watering, one reaction.")]
        public float wateringCooldownSeconds = 120f;

        [Header("Health")]
        public float maxHealth = 100f;
        [Tooltip("Health lost per game-minute while Parched or Soggy.")]
        public float drainPerGameMinute = 1f;
        [Tooltip("Health gained per game-minute while Happy.")]
        public float regenPerGameMinute = 2f;
        public float lightWiltBelow = 60f;
        public float heavyWiltBelow = 30f;

        [Header("Time")]
        [Tooltip("Speeds up health change for demos. 1440x turns a day into a minute.")]
        [Range(1f, 1440f)] public float defaultTimeScale = 1f;

        [Header("Dummy sensor (for playing with no ESP32)")]
        [Tooltip("Seconds between dummy readings. The real ESP32 sends every 2 s.")]
        public float dummyIntervalSeconds = 0.5f;
        [Tooltip("Random wobble added to each dummy reading, in raw units. Real sensors are never perfectly steady.")]
        public int dummyNoiseRaw = 20;
        [Tooltip("Auto mode: the raw value just after a watering (wet soil).")]
        public int autoWetRaw = 1400;
        [Tooltip("Auto mode: the raw value once the soil has fully dried out.")]
        public int autoDryRaw = 2900;
        [Tooltip("Auto mode: seconds for the soil to go from wet to dry.")]
        public float autoDryingSeconds = 120f;
        [Tooltip("Auto mode: seconds the soil stays dry before the next watering.")]
        public float autoStayDrySeconds = 30f;
    }
}