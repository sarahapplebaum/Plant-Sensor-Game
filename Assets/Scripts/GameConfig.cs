using UnityEngine;

namespace Sprout
{
    // Every number you might want to tweak, in one asset.
    // Make one with Assets > Create > Sprout > Game Config, then tune it for your plant.
    // The good ranges below suit a typical leafy houseplant. Look up your own plant and change them.
    [CreateAssetMenu(fileName = "GameConfig", menuName = "Sprout/Game Config")]
    public class GameConfig : ScriptableObject
    {
        [Header("Network")]
        [Tooltip("UDP port the sensor board sends to.")]
        public int udpPort = 5005;
        [Tooltip("Packets whose \"id\" doesn't match this are ignored.")]
        public string plantId = "plant1";
        [Tooltip("No packet for this long marks the sensor offline.")]
        public float offlineTimeoutSeconds = 15f;

        [Header("Smoothing")]
        [Tooltip("Moving average length, in readings.")]
        public int smoothingSamples = 5;

        [Header("Light (lux, from the LTR559)")]
        [Tooltip("Less light than this is Too Dark (unless the plant is asleep, see Night).")]
        public float minLux = 200f;
        [Tooltip("More light than this is Too Bright. Strong direct sun can scorch leaves.")]
        public float maxLux = 25000f;
        [Tooltip("Light must pass a limit by this many lux before the rating changes. Stops flickering.")]
        public float luxMargin = 20f;

        [Header("Night")]
        [Tooltip("Light below this counts as night. The plant sleeps instead of suffering.")]
        public float nightBelowLux = 10f;
        [Tooltip("The plant can sleep in the dark for this many game-hours in a row. After that it's Too Dark.")]
        public float maxSleepGameHours = 12f;

        [Header("Temperature (°C, from the BME280)")]
        // TODO 1: Add the three temperature settings. Plant.cs and HudUI.cs already use them,
        // so the names must match exactly:
        //   minTemperatureC     the bottom of the good range: 16 °C
        //   maxTemperatureC     the top of the good range: 28 °C
        //   temperatureMargin   how far past a limit before the rating changes: 0.5 °C
        // Hint: copy the pattern of the humidity settings just below. Each one is a public float
        // with a starting value, like 16f.

        [Header("Humidity (% relative humidity, from the BME280)")]
        public float minHumidity = 30f;
        public float maxHumidity = 70f;
        [Tooltip("Humidity must pass a limit by this many points before the rating changes.")]
        public float humidityMargin = 2f;

        [Header("Health")]
        public float maxHealth = 100f;
        [Tooltip("Health gained per game-hour while light, temperature and humidity are all good.")]
        public float regenPerGameHour = 12f;
        [Tooltip("Health lost per game-hour for EACH reading that's out of range.")]
        public float drainPerGameHour = 6f;
        public float lightWiltBelow = 60f;
        public float heavyWiltBelow = 30f;

        [Header("Time")]
        [Tooltip("Speeds up game time for demos. 1440x turns a day into a minute.")]
        [Range(1f, 1440f)] public float defaultTimeScale = 1f;

        [Header("Dummy sensor (for playing with no sensor stick)")]
        [Tooltip("Seconds between dummy readings.")]
        public float dummyIntervalSeconds = 0.5f;
        [Tooltip("Random wobble on dummy light, as a fraction of the value. 0.05 = up to 5%.")]
        public float dummyLuxNoise = 0.05f;
        [Tooltip("Random wobble on dummy temperature, in °C.")]
        public float dummyTemperatureNoise = 0.1f;
        [Tooltip("Random wobble on dummy humidity, in % points.")]
        public float dummyHumidityNoise = 0.5f;

        [Tooltip("Auto mode: game hour the sun comes up.")]
        public float autoSunriseHour = 6f;
        [Tooltip("Auto mode: game hour the sun goes down.")]
        public float autoSunsetHour = 20f;
        [Tooltip("Auto mode: light at midday.")]
        public float autoNoonLux = 3000f;
        public float autoNightTemperatureC = 18f;
        public float autoNoonTemperatureC = 25f;
        public float autoNightHumidity = 55f;
        public float autoNoonHumidity = 40f;
    }
}