using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Sprout
{
    // The on-screen UI: HUD bars, plus the Calibration, Settings and Death panels.
    // Every frame it reads values from the Plant, PlantSensor and DummySensor and shows them.
    // Buttons and sliders pass what the player does back to them.
    public class HudUI : MonoBehaviour
    {
        [SerializeField] Plant plant;
        [SerializeField] DummySensor dummySensor;

        [Header("HUD")]
        [Tooltip("Min 0, Max 100. Turn Interactable off.")]
        [SerializeField] Slider moistureBar;
        [Tooltip("Four thin lines inside the moisture bar. They're moved to each mood threshold at start.")]
        [SerializeField] RectTransform[] bandMarkers = new RectTransform[4];
        [Tooltip("Min 0, Max 100. Turn Interactable off.")]
        [SerializeField] Slider healthBar;
        [SerializeField] TMP_Text moodLabel;
        [SerializeField] Image sensorStatusIcon;
        [SerializeField] Sprite sensorOnlineSprite;
        [SerializeField] Sprite sensorOfflineSprite;

        [Header("Buttons that open panels")]
        [SerializeField] Button calibrationButton;
        [SerializeField] Button settingsButton;

        [Header("Calibration panel")]
        [SerializeField] GameObject calibrationPanel;
        [SerializeField] Button captureDryButton;
        [SerializeField] Button captureWetButton;
        [SerializeField] Button saveCalibrationButton;
        [SerializeField] TMP_Text liveRawLabel;
        [SerializeField] TMP_Text calibrationStatusLabel;

        [Header("Settings panel")]
        [SerializeField] GameObject settingsPanel;
        [SerializeField] TMP_InputField udpPortInput;
        [Tooltip("Min 1, Max 1440.")]
        [SerializeField] Slider timeScaleSlider;
        [SerializeField] TMP_Text timeScaleLabel;
        [Tooltip("On: use the DummySensor. Off: use the real ESP32.")]
        [SerializeField] Toggle useDummyToggle;
        [Tooltip("On: the dummy soil dries out and gets watered by itself. Off: use the slider below.")]
        [SerializeField] Toggle dummyAutoToggle;
        [Tooltip("Min 0, Max 4095, Whole Numbers on. Set Direction to Right To Left so dragging right = wetter.")]
        [SerializeField] Slider dummyRawSlider;

        [Header("Death panel")]
        [SerializeField] GameObject deathPanel;
        [SerializeField] Button replantButton;

        PlantSensor sensor;
        int pendingDry;   // captured but not saved yet
        int pendingWet;
        bool capturing;

        void Start()
        {
            sensor = plant.Sensor;
            pendingDry = plant.DryRaw;
            pendingWet = plant.WetRaw;

            PlaceBandMarkers();

            // Tell each button what to do when clicked.
            calibrationButton.onClick.AddListener(ToggleCalibrationPanel);
            settingsButton.onClick.AddListener(ToggleSettingsPanel);
            captureDryButton.onClick.AddListener(CaptureDry);
            captureWetButton.onClick.AddListener(CaptureWet);
            saveCalibrationButton.onClick.AddListener(SaveCalibration);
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

            dummyRawSlider.SetValueWithoutNotify(dummySensor.SliderRaw);
            dummyRawSlider.onValueChanged.AddListener(dummySensor.SetSliderRaw);

            calibrationPanel.SetActive(false);
            settingsPanel.SetActive(false);
            deathPanel.SetActive(false);
            ShowPendingCalibration();
        }

        void Update()
        {
            moistureBar.value = plant.Moisture;
            healthBar.value = plant.Health;
            moodLabel.text = plant.IsDead ? "Dead" : plant.Mood.ToString();
            sensorStatusIcon.sprite = sensor.IsOnline ? sensorOnlineSprite : sensorOfflineSprite;
            timeScaleLabel.text = "Time scale: " + plant.TimeScale.ToString("0") + "x";
            liveRawLabel.text = "Live raw: " + sensor.Raw;

            // In auto mode the slider can't be dragged. It moves by itself to show the auto value.
            dummyRawSlider.interactable = !dummySensor.AutoMode;
            if (dummySensor.AutoMode) dummyRawSlider.SetValueWithoutNotify(dummySensor.CurrentRaw);

            if (deathPanel.activeSelf != plant.IsDead) deathPanel.SetActive(plant.IsDead);
        }

        // ---------- Panels ----------

        void ToggleCalibrationPanel()
        {
            calibrationPanel.SetActive(!calibrationPanel.activeSelf);
        }

        void ToggleSettingsPanel()
        {
            settingsPanel.SetActive(!settingsPanel.activeSelf);
        }

        // ---------- Calibration ----------

        void CaptureDry()
        {
            if (!capturing) StartCoroutine(Capture(true));
        }

        void CaptureWet()
        {
            if (!capturing) StartCoroutine(Capture(false));
        }

        // Average the sensor value over a few seconds, to smooth out noise.
        IEnumerator Capture(bool isDry)
        {
            if (!sensor.IsOnline)
            {
                calibrationStatusLabel.text = "The sensor is offline. Check it's connected first.";
                yield break;
            }

            capturing = true;
            float total = 0f;
            int count = 0;
            float endTime = Time.time + plant.Config.calibrationCaptureSeconds;

            while (Time.time < endTime)
            {
                total += sensor.Raw;
                count++;
                float secondsLeft = endTime - Time.time;
                calibrationStatusLabel.text = "Capturing... " + secondsLeft.ToString("0.0") + "s";
                yield return null; // wait one frame
            }
            capturing = false;

            int average = Mathf.RoundToInt(total / count);
            if (isDry) pendingDry = average;
            else pendingWet = average;
            ShowPendingCalibration();
        }

        void SaveCalibration()
        {
            if (Mathf.Abs(pendingDry - pendingWet) < 100)
            {
                calibrationStatusLabel.text = "Dry and Wet are too close. Capture them again.";
                return;
            }
            plant.SaveCalibration(pendingDry, pendingWet);
            calibrationStatusLabel.text = "Saved! Dry " + pendingDry + ", Wet " + pendingWet;
        }

        void ShowPendingCalibration()
        {
            calibrationStatusLabel.text = "Dry " + pendingDry + ", Wet " + pendingWet + " (not saved)";
        }

        // ---------- Settings ----------

        void OnPortEdited(string text)
        {
            int port;
            bool valid = int.TryParse(text, out port) && port > 0 && port <= 65535;
            if (valid) sensor.SetPort(port);
            else udpPortInput.text = sensor.Port.ToString(); // undo bad input
        }

        // ---------- Helpers ----------

        // Move each marker to its threshold, e.g. 35% of the way along the bar.
        void PlaceBandMarkers()
        {
            GameConfig config = plant.Config;
            float[] thresholds = { config.parchedMax, config.thirstyMax, config.happyMax, config.contentMax };

            for (int i = 0; i < bandMarkers.Length && i < thresholds.Length; i++)
            {
                float x = thresholds[i] / 100f;
                bandMarkers[i].anchorMin = new Vector2(x, 0f);
                bandMarkers[i].anchorMax = new Vector2(x, 1f);
                bandMarkers[i].anchoredPosition = Vector2.zero;
            }
        }
    }
}