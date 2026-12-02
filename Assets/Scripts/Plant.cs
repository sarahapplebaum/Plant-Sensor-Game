using System;
using System.Collections.Generic;
using UnityEngine;

namespace Sprout
{
    // How one reading compares with its good range in the GameConfig.
    public enum Rating { Low, Good, High }

    // The pet's mood. Happy and Sleeping are fine; the rest name a problem.
    public enum Mood { Happy, Sleeping, TooDark, TooBright, TooCold, TooHot, TooDry, TooHumid }

    // How droopy the plant looks, from health.
    public enum WiltLevel { None, Light, Heavy, Dead }

    // The brain of the game. Every frame it:
    //   1. takes any new reading from the PlantSensor and adds it to the averages
    //   2. rates light, temperature and humidity as Low, Good or High
    //   3. picks a mood and updates health
    //   4. tells the PlantView what to show
    // The HudUI reads the values here to fill in its bars and labels.
    public class Plant : MonoBehaviour
    {
        const string HealthKey = "Sprout.Health";
        const string SavedAtKey = "Sprout.SavedAtUtc";
        const string TimeScaleKey = "Sprout.TimeScale";

        [SerializeField] GameConfig config;
        [SerializeField] PlantSensor sensor;
        [SerializeField] PlantView view;

        public GameConfig Config { get { return config; } }
        public PlantSensor Sensor { get { return sensor; } }

        // Smoothed readings
        public float Lux { get; private set; }
        public float TemperatureC { get; private set; }
        public float Humidity { get; private set; }

        public Rating LightRating { get; private set; } = Rating.Good;
        public Rating TemperatureRating { get; private set; } = Rating.Good;
        public Rating HumidityRating { get; private set; } = Rating.Good;
        public bool IsSleeping { get; private set; }

        public Mood Mood { get; private set; } = Mood.Happy;
        public float Health { get; private set; }
        public float TimeScale { get; private set; }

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

        // The last few readings of each kind, for smoothing.
        readonly Queue<float> recentLux = new Queue<float>();
        readonly Queue<float> recentTemperature = new Queue<float>();
        readonly Queue<float> recentHumidity = new Queue<float>();
        int lastReadingCount;
        bool hasReading;
        float darkGameHours; // how long it has been dark, without a break

        // Awake runs before any Start, so saved values are ready when the HUD starts.
        void Awake()
        {
            Health = PlayerPrefs.GetFloat(HealthKey, config.maxHealth);
            TimeScale = PlayerPrefs.GetFloat(TimeScaleKey, config.defaultTimeScale);
        }

        void Update()
        {
            // 1. Did the sensor get a new reading?
            if (sensor.ReadingCount != lastReadingCount)
            {
                lastReadingCount = sensor.ReadingCount;
                AddReading(sensor.Lux, sensor.TemperatureC, sensor.Humidity);
            }

            // 2 and 3 only happen while the sensor is online,
            // so a dead battery never kills the pet.
            if (sensor.IsOnline && hasReading)
            {
                // Convert real seconds into game-hours. Time scale speeds this up for demos.
                float gameHours = Time.deltaTime * TimeScale / 3600f;

                UpdateRatings(gameHours); // keeps going after death, so the HUD stays truthful
                if (!IsDead)
                {
                    UpdateMood();
                    UpdateHealth(gameHours);
                }
            }

            // 4. Show the result.
            view.Show(Mood, Wilt);
        }

        void OnApplicationQuit()
        {
            SaveHealth();
        }

        // ---------- Readings ----------

        // Smooth each value by averaging the last few readings.
        void AddReading(float lux, float temperatureC, float humidity)
        {
            Lux = AddAndAverage(recentLux, lux);
            TemperatureC = AddAndAverage(recentTemperature, temperatureC);
            Humidity = AddAndAverage(recentHumidity, humidity);
            hasReading = true;
        }

        float AddAndAverage(Queue<float> recent, float value)
        {
            recent.Enqueue(value);

            // TODO 8: Return the average of the last few readings.
            //   1. While the queue holds more than config.smoothingSamples readings, remove the oldest.
            //   2. Add up every reading in the queue.
            //   3. Return the total divided by how many there are.
            // Hint: a Queue is first in, first out. recent.Dequeue() removes the oldest, and recent.Count
            // says how many are left. A foreach loop visits each value in turn.
        }

        // ---------- Ratings ----------

        void UpdateRatings(float gameHours)
        {
            // Night: darkness is fine for a while, because plants rest at night.
            // Too long in the dark (a cupboard, say) and it becomes a problem.
            bool isDark = Lux < config.nightBelowLux;
            if (isDark) darkGameHours += gameHours;
            else darkGameHours = 0f;

            IsSleeping = isDark && darkGameHours <= config.maxSleepGameHours;

            if (IsSleeping) LightRating = Rating.Good;
            else LightRating = Rate(LightRating, Lux, config.minLux, config.maxLux, config.luxMargin);

            TemperatureRating = Rate(TemperatureRating, TemperatureC,
                config.minTemperatureC, config.maxTemperatureC, config.temperatureMargin);

            HumidityRating = Rate(HumidityRating, Humidity,
                config.minHumidity, config.maxHumidity, config.humidityMargin);
        }

        // Is the value below, inside or above the good range?
        static Rating RateFor(float value, float min, float max)
        {
            if (value < min) return Rating.Low;
            if (value > max) return Rating.High;
            return Rating.Good;
        }

        // Hysteresis: only change the rating once the value is clearly past the limit,
        // so a reading wobbling around a limit doesn't flicker between Good and bad.
        // Example: max 28 °C, margin 0.5.
        //   While Good, 28.3 °C stays Good. It takes more than 28.5 °C to become High.
        //   While High, 27.8 °C stays High. It takes 27.5 °C or less to become Good again.
        static Rating Rate(Rating current, float value, float min, float max, float margin)
        {
            // TODO 9: Add hysteresis, following the example above.
            //   1. If the rating is already Low, keep it Low until the value is at least min + margin.
            //   2. If the rating is already High, keep it High until the value is at most max - margin.
            //   3. Otherwise, rate the value against a range made wider by the margin on both sides.
            // Hint: steps 1 and 2 each need one if with &&. For step 3, the RateFor method above does
            // the rating: what min and max should you give it?
        }

        // ---------- Mood ----------

        void UpdateMood()
        {
            Mood newMood = MoodFromRatings();
            if (newMood != Mood)
            {
                Mood = newMood;
                view.PlayMoodChange(Mood);
            }
        }

        // The mood names one problem. If several readings are bad,
        // the first one in this list wins.
        Mood MoodFromRatings()
        {
            if (TemperatureRating == Rating.Low) return Mood.TooCold;

            // TODO 10: Finish the list, in this order:
            //   too hot, too dark, too bright, too dry, too humid, sleeping. If nothing is wrong, Happy.
            // Hint: follow the pattern of the line above. The Mood enum at the top of this file lists
            // every mood's name. Why does the order matter?
        }

        // ---------- Health ----------

        void UpdateHealth(float gameHours)
        {
            // TODO 11: Work out ratePerHour, the change in health per game-hour.
            //   1. Count how many readings are out of range: 0, 1, 2 or 3.
            //   2. No problems: health grows back at config.regenPerGameHour.
            //      Each problem drains it, so two problems drain twice as fast as one.
            // Hint: start an int at 0 and add 1 for each rating that isn't Rating.Good.
            // Health goes down when ratePerHour is negative. Declare it as: float ratePerHour;

            Health = Mathf.Clamp(Health + ratePerHour * gameHours, 0f, config.maxHealth);

            if (IsDead) view.PlayDeath();
        }

        // ---------- Called by the HUD ----------

        public void Replant()
        {
            Health = config.maxHealth;
            darkGameHours = 0f;
            SaveHealth();
        }

        public void SetTimeScale(float scale)
        {
            TimeScale = Mathf.Clamp(scale, 1f, 1440f);
            PlayerPrefs.SetFloat(TimeScaleKey, TimeScale);
        }

        public void UseDummySensor(bool useDummy)
        {
            sensor.SetUseDummy(useDummy);
            ForgetReadings(); // don't mix readings from the two sensors
        }

        // ---------- Helpers ----------

        void ForgetReadings()
        {
            recentLux.Clear();
            recentTemperature.Clear();
            recentHumidity.Clear();
            hasReading = false;
            darkGameHours = 0f;
        }

        void SaveHealth()
        {
            PlayerPrefs.SetFloat(HealthKey, Health);
            PlayerPrefs.SetString(SavedAtKey, DateTime.UtcNow.ToString("o"));
            PlayerPrefs.Save();
        }
    }
}