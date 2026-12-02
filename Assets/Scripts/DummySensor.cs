using UnityEngine;

namespace Sprout
{
    // Pretends to be the Multi-Sensor Stick, so you can play with no hardware.
    // Every few moments it hands a made-up reading to the PlantSensor.
    // The PlantSensor only uses these readings while "Use dummy data" is on.
    //
    // Two modes:
    //   Sliders  the readings are whatever the Settings sliders are set to
    //   Auto     a day-and-night cycle: bright and warm at noon, dark and cool at night.
    //            It runs on game time, so a higher Time scale makes the days pass faster.
    public class DummySensor : MonoBehaviour
    {
        [SerializeField] GameConfig config;
        [SerializeField] PlantSensor sensor;
        [Tooltip("Auto mode reads the Time scale from here.")]
        [SerializeField] Plant plant;

        [Tooltip("On: run the day-and-night cycle by itself. Off: use the slider values.")]
        [SerializeField] bool autoMode = false;
        [SerializeField] float sliderLux = 1000f;
        [SerializeField] float sliderTemperatureC = 21f;
        [SerializeField] float sliderHumidity = 50f;

        public bool AutoMode { get { return autoMode; } }
        public float SliderLux { get { return sliderLux; } }
        public float SliderTemperatureC { get { return sliderTemperatureC; } }
        public float SliderHumidity { get { return sliderHumidity; } }

        // The last reading sent
        public float CurrentLux { get; private set; }
        public float CurrentTemperatureC { get; private set; }
        public float CurrentHumidity { get; private set; }

        // Auto mode's clock, in game hours: 0 = midnight, 12 = noon.
        public float GameHour { get; private set; } = 8f;

        float nextReadingTime;

        void Update()
        {
            if (autoMode)
            {
                // Move the clock forward, wrapping round after 24 hours.
                GameHour = (GameHour + Time.deltaTime * plant.TimeScale / 3600f) % 24f;
            }

            // Send a reading every few moments, like the real sensor would.
            if (Time.time < nextReadingTime) return;
            nextReadingTime = Time.time + config.dummyIntervalSeconds;

            float lux, temperatureC, humidity;
            if (autoMode)
            {
                float sun = SunStrength(GameHour); // 0 at night, 1 at noon
                lux = config.autoNoonLux * sun;
                temperatureC = Mathf.Lerp(config.autoNightTemperatureC, config.autoNoonTemperatureC, sun);
                humidity = Mathf.Lerp(config.autoNightHumidity, config.autoNoonHumidity, sun);
            }
            else
            {
                lux = sliderLux;
                temperatureC = sliderTemperatureC;
                humidity = sliderHumidity;
            }

            // Real sensors are never perfectly steady, so add a little random wobble.
            lux += lux * Random.Range(-config.dummyLuxNoise, config.dummyLuxNoise);
            temperatureC += Random.Range(-config.dummyTemperatureNoise, config.dummyTemperatureNoise);
            humidity += Random.Range(-config.dummyHumidityNoise, config.dummyHumidityNoise);

            CurrentLux = Mathf.Max(lux, 0f);
            CurrentTemperatureC = temperatureC;
            CurrentHumidity = Mathf.Clamp(humidity, 0f, 100f);

            sensor.ReceiveDummyReading(CurrentLux, CurrentTemperatureC, CurrentHumidity);
        }

        // ---------- Called by the HUD ----------

        public void SetSliderLux(float lux)
        {
            sliderLux = Mathf.Max(lux, 0f);
        }

        public void SetSliderTemperature(float temperatureC)
        {
            sliderTemperatureC = temperatureC;
        }

        public void SetSliderHumidity(float humidity)
        {
            sliderHumidity = Mathf.Clamp(humidity, 0f, 100f);
        }

        public void SetAutoMode(bool on)
        {
            // Turning auto off? Keep the readings where the cycle left them.
            if (autoMode && !on)
            {
                sliderLux = CurrentLux;
                sliderTemperatureC = CurrentTemperatureC;
                sliderHumidity = CurrentHumidity;
            }

            autoMode = on;
            if (on) GameHour = 8f; // start on a fresh morning
        }

        // ---------- Auto mode ----------

        // How strong the sun is at a given hour: 0 before sunrise, rising to 1 at midday, 0 after sunset.
        // Sin goes 0 -> 1 -> 0 as its input goes 0 -> PI/2 -> PI, which makes a nice smooth day.
        float SunStrength(float hour)
        {
            if (hour < config.autoSunriseHour || hour > config.autoSunsetHour) return 0f;

            float dayProgress = (hour - config.autoSunriseHour) / (config.autoSunsetHour - config.autoSunriseHour);
            return Mathf.Sin(dayProgress * Mathf.PI);
        }
    }
}