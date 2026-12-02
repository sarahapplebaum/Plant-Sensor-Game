using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sprout
{
    // The pet's mood, from soil moisture. The order matters: driest first, wettest last.
    public enum Mood { Parched, Thirsty, Happy, Content, Soggy }

    // How droopy the plant looks, from health.
    public enum WiltLevel { None, Light, Heavy, Dead }

    // The brain of the game. Every frame it:
    //   1. takes any new reading from the PlantSensor and works out moisture, mood and watering
    //   2. updates health
    //   3. tells the PlantView what to show
    // The HudUI reads the values here to fill in its bars and labels.
    public class Plant : MonoBehaviour
    {
        const string HealthKey = "Sprout.Health";
        const string SavedAtKey = "Sprout.SavedAtUtc";
        const string DryKey = "Sprout.DryRaw";
        const string WetKey = "Sprout.WetRaw";
        const string TimeScaleKey = "Sprout.TimeScale";

        [SerializeField] GameConfig config;
        [SerializeField] PlantSensor sensor;
        [SerializeField] PlantView view;

        public GameConfig Config { get { return config; } }
        public PlantSensor Sensor { get { return sensor; } }
        public float Moisture { get; private set; }  // smoothed, 0-100
        public Mood Mood { get; private set; } = Mood.Happy;
        public float Health { get; private set; }
        public float TimeScale { get; private set; }
        public int DryRaw { get; private set; }
        public int WetRaw { get; private set; }

        public bool IsDead
        {
            get { return Health <= 0f; }
        }

        public WiltLevel Wilt
        {
            get
            {
                if (IsDead) return WiltLevel.Dead;
                if (Health < config.heavyWiltBelow) return WiltLevel.Heavy;
                if (Health < config.lightWiltBelow) return WiltLevel.Light;
                return WiltLevel.None;
            }
        }

        // One moisture value and the time it was measured.
        struct Sample
        {
            public float time;
            public float moisture;
        }

        readonly Queue<float> recentMoisture = new Queue<float>();   // for smoothing
        readonly Queue<Sample> moistureHistory = new Queue<Sample>(); // for spotting a watering
        float lastWateringTime = float.NegativeInfinity;              // "never"
        int lastReadingCount;
        bool hasReading;

        // Awake runs before any Start, so saved values are ready when the HUD starts.
        void Awake()
        {
            Health = PlayerPrefs.GetFloat(HealthKey, config.maxHealth);
            TimeScale = PlayerPrefs.GetFloat(TimeScaleKey, config.defaultTimeScale);
            DryRaw = PlayerPrefs.GetInt(DryKey, config.defaultDryRaw);
            WetRaw = PlayerPrefs.GetInt(WetKey, config.defaultWetRaw);
        }

        void Update()
        {
            // 1. Did the sensor get a new reading?
            if (sensor.ReadingCount != lastReadingCount)
            {
                lastReadingCount = sensor.ReadingCount;
                HandleReading(sensor.Raw);
            }

            // 2. Health only changes while the sensor is online,
            //    so a dead battery never kills the pet.
            if (sensor.IsOnline && !IsDead)
            {
                UpdateHealth(Time.deltaTime);
            }

            // 3. Show the result.
            view.Show(Mood, Wilt);
        }

        void OnApplicationQuit()
        {
            SaveHealth();
        }

        // ---------- Readings ----------

        void HandleReading(int raw)
        {
            // Step 1: turn the raw number into moisture %, averaged over the last few readings.
            recentMoisture.Enqueue(ToMoisturePercent(raw));
            while (recentMoisture.Count > config.smoothingSamples)
            {
                recentMoisture.Dequeue();
            }
            Moisture = Average(recentMoisture);

            // Step 2: pick a mood. The first reading picks directly;
            // after that, hysteresis stops the mood flickering at band edges.
            Mood newMood;
            if (hasReading) newMood = MoodWithHysteresis(Moisture);
            else newMood = MoodFor(Moisture);
            hasReading = true;

            if (newMood != Mood)
            {
                Mood = newMood;
                if (!IsDead) view.PlayMoodSound(Mood);
            }

            // Step 3: was the plant just watered?
            if (JustWatered() && !IsDead)
            {
                view.PlayDrink();
            }
        }

        // Moisture % = (Dry - raw) / (Dry - Wet) x 100, kept between 0 and 100.
        float ToMoisturePercent(int raw)
        {
            if (DryRaw == WetRaw) return 0f; // avoid dividing by zero

            float percent = (DryRaw - raw) / (float)(DryRaw - WetRaw) * 100f;
            return Mathf.Clamp(percent, 0f, 100f);
        }

        // ---------- Mood ----------

        // Which band a moisture value falls in.
        Mood MoodFor(float moisture)
        {
            if (moisture < config.parchedMax) return Mood.Parched;
            if (moisture < config.thirstyMax) return Mood.Thirsty;
            if (moisture < config.happyMax) return Mood.Happy;
            if (moisture < config.contentMax) return Mood.Content;
            return Mood.Soggy;
        }

        // Hysteresis: only change mood once moisture is clearly past the band edge.
        // Example: Happy starts at 35%. Dropping to 33% stays Happy; dropping to 31% becomes Thirsty.
        Mood MoodWithHysteresis(float moisture)
        {
            Mood newMood = MoodFor(moisture);
            if (newMood == Mood) return Mood;

            // Nudge the value a few points back toward the current band.
            // (Moods are ordered driest to wettest, so "newMood < Mood" means it got drier.)
            float nudged;
            if (newMood < Mood) nudged = moisture + config.hysteresisMargin;
            else nudged = moisture - config.hysteresisMargin;

            // Still outside the current band after the nudge? Then the change is real.
            if (MoodFor(nudged) == Mood) return Mood;
            return newMood;
        }

        // ---------- Watering ----------

        // A watering is a rise of 10+ points within the last 30 seconds.
        // After one, wait for the cooldown so one watering gives one reaction.
        bool JustWatered()
        {
            float now = Time.time;

            // Remember this moment, and forget ones older than the window.
            moistureHistory.Enqueue(new Sample { time = now, moisture = Moisture });
            while (moistureHistory.Peek().time < now - config.wateringWindowSeconds)
            {
                moistureHistory.Dequeue();
            }

            bool coolingDown = now - lastWateringTime < config.wateringCooldownSeconds;
            if (coolingDown) return false;

            // Find the driest moment in the window.
            float lowest = Moisture;
            foreach (Sample sample in moistureHistory)
            {
                lowest = Mathf.Min(lowest, sample.moisture);
            }

            if (Moisture - lowest >= config.wateringRisePoints)
            {
                lastWateringTime = now;
                return true;
            }
            return false;
        }

        // ---------- Health ----------

        void UpdateHealth(float seconds)
        {
            // Convert real seconds into game-minutes. Time scale speeds this up for demos.
            float gameMinutes = seconds * TimeScale / 60f;

            float ratePerMinute = 0f;
            if (Mood == Mood.Parched || Mood == Mood.Soggy) ratePerMinute = -config.drainPerGameMinute;
            if (Mood == Mood.Happy) ratePerMinute = config.regenPerGameMinute;

            Health = Mathf.Clamp(Health + ratePerMinute * gameMinutes, 0f, config.maxHealth);

            if (IsDead) view.PlayDeath();
        }

        // ---------- Called by the HUD ----------

        public void Replant()
        {
            Health = config.maxHealth;
            SaveHealth();
        }

        public void SetTimeScale(float scale)
        {
            TimeScale = Mathf.Clamp(scale, 1f, 1440f);
            PlayerPrefs.SetFloat(TimeScaleKey, TimeScale);
        }

        public void SaveCalibration(int dryRaw, int wetRaw)
        {
            DryRaw = dryRaw;
            WetRaw = wetRaw;
            PlayerPrefs.SetInt(DryKey, DryRaw);
            PlayerPrefs.SetInt(WetKey, WetRaw);
            PlayerPrefs.Save();
            ForgetReadings(); // old readings used the old calibration
        }

        public void UseDummySensor(bool useDummy)
        {
            sensor.SetUseDummy(useDummy);
            ForgetReadings(); // don't mix readings from the two sensors
        }

        // ---------- Helpers ----------

        void ForgetReadings()
        {
            recentMoisture.Clear();
            moistureHistory.Clear();
            hasReading = false;
        }

        void SaveHealth()
        {
            PlayerPrefs.SetFloat(HealthKey, Health);
            PlayerPrefs.SetString(SavedAtKey, DateTime.UtcNow.ToString("o"));
            PlayerPrefs.Save();
        }

        static float Average(Queue<float> values)
        {
            if (values.Count == 0) return 0f;

            float total = 0f;
            foreach (float value in values)
            {
                total += value;
            }
            return total / values.Count;
        }
    }
}