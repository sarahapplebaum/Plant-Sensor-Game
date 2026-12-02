using UnityEngine;

namespace Sprout
{
    // Pretends to be the ESP32, so you can play with no hardware.
    // Every few moments it hands a made-up reading to the PlantSensor.
    // The PlantSensor only uses these readings while "Use dummy data" is on.
    //
    // Two modes:
    //   Slider  the reading is whatever the Settings slider is set to
    //   Auto    the soil slowly dries out, stays dry for a while, then gets watered, over and over
    public class DummySensor : MonoBehaviour
    {
        [SerializeField] GameConfig config;
        [SerializeField] PlantSensor sensor;

        [Tooltip("On: run the dry-and-water cycle by itself. Off: use the slider value.")]
        [SerializeField] bool autoMode = false;
        [Tooltip("The slider value. Lower = wetter, like a real sensor.")]
        [Range(0, 4095)] [SerializeField] int sliderRaw = 2200;

        public bool AutoMode { get { return autoMode; } }
        public int SliderRaw { get { return sliderRaw; } }
        public int CurrentRaw { get; private set; } // the last reading sent

        float nextReadingTime;
        float cycleSeconds; // how far we are into the current dry-and-water cycle

        void Update()
        {
            if (autoMode) cycleSeconds += Time.deltaTime;

            // Send a reading every few moments, like the real sensor would.
            if (Time.time < nextReadingTime) return;
            nextReadingTime = Time.time + config.dummyIntervalSeconds;

            int raw;
            if (autoMode) raw = AutoRaw();
            else raw = sliderRaw;

            // Real sensors are never perfectly steady, so add a little random wobble.
            raw += Random.Range(-config.dummyNoiseRaw, config.dummyNoiseRaw + 1);
            CurrentRaw = Mathf.Clamp(raw, 0, 4095);

            sensor.ReceiveDummyReading(CurrentRaw);
        }

        // ---------- Called by the HUD ----------

        public void SetSliderRaw(float value)
        {
            sliderRaw = Mathf.Clamp(Mathf.RoundToInt(value), 0, 4095);
        }

        public void SetAutoMode(bool on)
        {
            // Turning auto off? Keep the soil where the cycle left it.
            if (autoMode && !on) sliderRaw = CurrentRaw;

            autoMode = on;
            cycleSeconds = 0f; // turning auto on starts with freshly watered soil
        }

        // ---------- Auto mode ----------

        // Dry out from wet to dry, stay dry for a while, then "water" and start again.
        int AutoRaw()
        {
            float cycleLength = config.autoDryingSeconds + config.autoStayDrySeconds;
            if (cycleSeconds >= cycleLength) cycleSeconds = 0f; // watered! back to wet

            float progress = Mathf.Clamp01(cycleSeconds / config.autoDryingSeconds); // 0 = wet, 1 = dry
            return Mathf.RoundToInt(Mathf.Lerp(config.autoWetRaw, config.autoDryRaw, progress));
        }
    }
}