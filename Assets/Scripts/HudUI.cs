using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Sprout
{
    // The on-screen UI: HUD bars, plus the Settings and Death panels.
    // Every frame it reads values from the Plant, PlantSensor and DummySensor and shows them.
    // Buttons and sliders pass what the player does back to them.
    public class HudUI : MonoBehaviour
    {
        // What each bar shows, from its left edge to its right edge.
        const float BarMinTemperatureC = 0f;
        const float BarMaxTemperatureC = 40f;
        const float BarMinHumidity = 0f;
        const float BarMaxHumidity = 100f;
        // Light goes from 0 lux (night) to 100,000 lux (bright sun), far too wide for a normal bar.
        // So the light bar and slider use a log scale: each step of 1 is 10x brighter.
        //   0 = 1 lux, 1 = 10 lux, 2 = 100 lux, 3 = 1,000 lux, 4 = 10,000 lux, 5 = 100,000 lux
        const float BarMaxLightSteps = 5f;

        static readonly Color GoodColor = Color.white;
        static readonly Color ProblemColor = new Color(1f, 0.6f, 0.3f); // orange

        [SerializeField] Plant plant;
        [SerializeField] DummySensor dummySensor;

        [Header("HUD")]
        [SerializeField] TMP_Text lightLabel;
        [Tooltip("Turn Interactable off. Min and Max are set by this script.")]
        [SerializeField] Slider lightBar;
        [Tooltip("Two thin lines inside the bar: the low and high ends of the good range. Moved into place at start.")]
        [SerializeField] RectTransform[] lightMarkers = new RectTransform[2];

        [SerializeField] TMP_Text temperatureLabel;
        [SerializeField] Slider temperatureBar;
        [SerializeField] RectTransform[] temperatureMarkers = new RectTransform[2];

        [SerializeField] TMP_Text humidityLabel;
        [SerializeField] Slider humidityBar;
        [SerializeField] RectTransform[] humidityMarkers = new RectTransform[2];

        [SerializeField] TMP_Text healthLabel;
        [Tooltip("Turn Interactable off. Min and Max are set by this script.")]
        [SerializeField] Slider healthBar;
        [SerializeField] TMP_Text moodLabel;
        [SerializeField] Image sensorStatusIcon;
        [SerializeField] Sprite sensorOnlineSprite;
        [SerializeField] Sprite sensorOfflineSprite;

        [Header("Settings panel")]
        [SerializeField] Button settingsButton;
        [SerializeField] GameObject settingsPanel;
        [SerializeField] TMP_InputField udpPortInput;
        [Tooltip("Min 1, Max 1440.")]
        [SerializeField] Slider timeScaleSlider;
        [SerializeField] TMP_Text timeScaleLabel;
        [Tooltip("On: use the DummySensor. Off: use the real sensor stick.")]
        [SerializeField] Toggle useDummyToggle;
        [Tooltip("On: the DummySensor runs a day-and-night cycle by itself. Off: use the sliders below.")]
        [SerializeField] Toggle dummyAutoToggle;
        [Tooltip("Min and Max are set by this script.")]
        [SerializeField] Slider dummyLightSlider;
        [SerializeField] TMP_Text dummyLightLabel;
        [SerializeField] Slider dummyTemperatureSlider;
        [SerializeField] TMP_Text dummyTemperatureLabel;
        [SerializeField] Slider dummyHumiditySlider;
        [SerializeField] TMP_Text dummyHumidityLabel;

        [Header("Death panel")]
        [SerializeField] GameObject deathPanel;
        [SerializeField] Button replantButton;

        PlantSensor sensor;
        GameConfig config;

        void Start()
        {
            sensor = plant.Sensor;
            config = plant.Config;

            SetUpBars();

            // Tell each button what to do when clicked.
            settingsButton.onClick.AddListener(ToggleSettingsPanel);
            replantButton.onClick.AddListener(plant.Replant);

            // Show the current settings first, then listen for changes.
            udpPortInput.text = sensor.Port.ToString();
            udpPortInput.onEndEdit.AddListener(OnPortEdited);

            timeScaleSlider.SetValueWithoutNotify(plant.TimeScale);
            timeScaleSlider.onValueChanged.AddListener(plant.SetTimeScale);

            useDummyToggle.SetIsOnWithoutNotify(sensor.UseDummy);
            useDummyToggle.onValueChanged.AddListener(plant.UseDummySensor);

            dummyAutoToggle.SetIsOnWithoutNotify(dummySensor.AutoMode);
            dummyAutoToggle.onValueChanged.AddListener(dummySensor.SetAutoMode);

            dummyLightSlider.SetValueWithoutNotify(LuxToSteps(dummySensor.SliderLux));
            dummyLightSlider.onValueChanged.AddListener(OnDummyLightSlider);

            dummyTemperatureSlider.SetValueWithoutNotify(dummySensor.SliderTemperatureC);
            dummyTemperatureSlider.onValueChanged.AddListener(dummySensor.SetSliderTemperature);

            dummyHumiditySlider.SetValueWithoutNotify(dummySensor.SliderHumidity);
            dummyHumiditySlider.onValueChanged.AddListener(dummySensor.SetSliderHumidity);

            settingsPanel.SetActive(false);
            deathPanel.SetActive(false);
        }

        void Update()
        {
            // Readings: bar, label text, and orange when out of range.
            lightBar.value = LuxToSteps(plant.Lux);
            lightLabel.text = "Light " + plant.Lux.ToString("0") + " lux";
            if (plant.IsSleeping) lightLabel.text += " (night)";
            lightLabel.color = ColorFor(plant.LightRating);

            // TODO 14: Show temperature and humidity the same way as light: set the bar's value,
            // the label's text and the label's color.
            //   Temperature label, one decimal place:  Temp 21.5 °C
            //   Humidity label, a whole number:        Humidity 48%
            // Hint: these bars don't need a log scale, so the bar's value is just the reading.
            // ToString("0.0") gives one decimal place; ToString("0") gives none.

            healthBar.value = plant.Health;
            healthLabel.text = "Health " + plant.Health.ToString("0");

            moodLabel.text = plant.IsDead ? "Dead" : MoodText(plant.Mood);
            sensorStatusIcon.sprite = sensor.IsOnline ? sensorOnlineSprite : sensorOfflineSprite;
            timeScaleLabel.text = "Time scale: " + plant.TimeScale.ToString("0") + "x";

            UpdateDummySliders();

            if (deathPanel.activeSelf != plant.IsDead) deathPanel.SetActive(plant.IsDead);
        }

        // ---------- Panels ----------

        void ToggleSettingsPanel()
        {
            settingsPanel.SetActive(!settingsPanel.activeSelf);
        }

        // ---------- Settings ----------

        void OnPortEdited(string text)
        {
            int port;

            // TODO 15: Set valid to true only if text is a whole number from 1 to 65535 (the range of port numbers).
            // Hint: int.TryParse(text, out port) returns true if text is a number, and puts that number in port.
            // Join the three checks with &&.

            if (valid) sensor.SetPort(port);
            else udpPortInput.text = sensor.Port.ToString(); // undo bad input
        }

        void OnDummyLightSlider(float steps)
        {
            dummySensor.SetSliderLux(StepsToLux(steps));
        }

        void UpdateDummySliders()
        {
            // In auto mode the sliders can't be dragged. They move by themselves to show the auto values.
            bool auto = dummySensor.AutoMode;
            dummyLightSlider.interactable = !auto;
            dummyTemperatureSlider.interactable = !auto;
            dummyHumiditySlider.interactable = !auto;

            float lux, temperatureC, humidity;
            if (auto)
            {
                lux = dummySensor.CurrentLux;
                temperatureC = dummySensor.CurrentTemperatureC;
                humidity = dummySensor.CurrentHumidity;
                dummyLightSlider.SetValueWithoutNotify(LuxToSteps(lux));
                dummyTemperatureSlider.SetValueWithoutNotify(temperatureC);
                dummyHumiditySlider.SetValueWithoutNotify(humidity);
            }
            else
            {
                lux = dummySensor.SliderLux;
                temperatureC = dummySensor.SliderTemperatureC;
                humidity = dummySensor.SliderHumidity;
            }

            dummyLightLabel.text = "Dummy light: " + lux.ToString("0") + " lux";
            dummyTemperatureLabel.text = "Dummy temperature: " + temperatureC.ToString("0.0") + " °C";
            dummyHumidityLabel.text = "Dummy humidity: " + humidity.ToString("0") + "%";
            if (auto) dummyLightLabel.text += "   (game time " + ClockText(dummySensor.GameHour) + ")";
        }

        // ---------- Helpers ----------

        // Set each bar's range, and move its two markers to the ends of the good range.
        void SetUpBars()
        {
            SetRange(lightBar, 0f, BarMaxLightSteps);
            PlaceMarkers(lightBar, lightMarkers, LuxToSteps(config.minLux), LuxToSteps(config.maxLux));

            SetRange(temperatureBar, BarMinTemperatureC, BarMaxTemperatureC);
            PlaceMarkers(temperatureBar, temperatureMarkers, config.minTemperatureC, config.maxTemperatureC);

            SetRange(humidityBar, BarMinHumidity, BarMaxHumidity);
            PlaceMarkers(humidityBar, humidityMarkers, config.minHumidity, config.maxHumidity);

            SetRange(healthBar, 0f, config.maxHealth);

            SetRange(dummyLightSlider, 0f, BarMaxLightSteps);
            SetRange(dummyTemperatureSlider, BarMinTemperatureC, BarMaxTemperatureC);
            SetRange(dummyHumiditySlider, BarMinHumidity, BarMaxHumidity);
        }

        static void SetRange(Slider slider, float min, float max)
        {
            slider.minValue = min;
            slider.maxValue = max;
        }

        // Move each marker to its value, e.g. 30% humidity sits 30% of the way along the bar.
        static void PlaceMarkers(Slider bar, RectTransform[] markers, float low, float high)
        {
            float[] values = { low, high };
            for (int i = 0; i < markers.Length && i < values.Length; i++)
            {
                float x = Mathf.InverseLerp(bar.minValue, bar.maxValue, values[i]); // 0 = left edge, 1 = right edge
                markers[i].anchorMin = new Vector2(x, 0f);
                markers[i].anchorMax = new Vector2(x, 1f);
                markers[i].anchoredPosition = Vector2.zero;
            }
        }

        // Log scale: 1,000 lux -> 3 steps, because 10 x 10 x 10 = 1,000.
        static float LuxToSteps(float lux)
        {
            return Mathf.Log10(Mathf.Max(lux, 1f)); // below 1 lux shows as 0
        }

        // The other way: 3 steps -> 10 to the power 3 = 1,000 lux.
        static float StepsToLux(float steps)
        {
            if (steps <= 0f) return 0f; // slider all the way left = pitch dark

            // TODO 16: Turn steps back into lux: the opposite of LuxToSteps above.
            // Hint: "10 to the power of steps". Mathf.Pow(a, b) works out a to the power b.
        }

        static Color ColorFor(Rating rating)
        {
            return rating == Rating.Good ? GoodColor : ProblemColor;
        }

        static string MoodText(Mood mood)
        {
            switch (mood)
            {
                case Mood.Happy: return "Happy";
                case Mood.Sleeping: return "Sleeping";
                case Mood.TooDark: return "Too dark";
                case Mood.TooBright: return "Too bright";
                case Mood.TooCold: return "Too cold";
                case Mood.TooHot: return "Too hot";
                case Mood.TooDry: return "Air too dry";
                case Mood.TooHumid: return "Air too humid";
            }
            return mood.ToString();
        }

        // 13.5 -> "13:30"
        static string ClockText(float hour)
        {
            int hours = Mathf.FloorToInt(hour);
            int minutes = Mathf.FloorToInt((hour - hours) * 60f);
            return hours.ToString("00") + ":" + minutes.ToString("00");
        }
    }
}