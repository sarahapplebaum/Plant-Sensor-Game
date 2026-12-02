using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace Sprout
{
    // Gets readings from the Pimoroni Multi-Sensor Stick, either from the real stick over Wi-Fi (UDP)
    // or from a DummySensor, so the game also works with no hardware.
    // UseDummy decides which one it listens to. The other one is ignored.
    //
    // The stick has three chips. Sprout uses two of them:
    //   LTR559   light, in lux
    //   BME280   temperature in °C and humidity in % (it also measures air pressure, which Sprout ignores)
    //   LSM6DS3  motion. Sprout ignores it.
    //
    // Other scripts only need these from here:
    //   Lux, TemperatureC, Humidity   the latest reading
    //   ReadingCount                  goes up by 1 every time a new reading arrives
    //   IsOnline                      false if no reading has arrived for a while
    public class PlantSensor : MonoBehaviour
    {
        const string PortKey = "Sprout.UdpPort";
        const string DummyKey = "Sprout.UseDummy";

        [SerializeField] GameConfig config;
        [Tooltip("Use dummy data instead of the sensor stick the first time the game runs. After that, the Settings panel choice is remembered.")]
        [SerializeField] bool dummyByDefault = true;

        public float Lux { get; private set; }
        public float TemperatureC { get; private set; }
        public float Humidity { get; private set; }
        public int ReadingCount { get; private set; }
        public bool UseDummy { get; private set; }
        public int Port { get; private set; }

        public bool IsOnline
        {
            get
            {
                if (lastReadingTime < 0f) return false; // nothing has arrived yet

                // TODO 2: Return true if the last reading arrived recently, false if it's been too long.
                // Hint: Time.time is "now" in seconds. How many seconds ago was lastReadingTime?
                // Compare that with config.offlineTimeoutSeconds.
            }
        }

        float lastReadingTime = -1f;

        // UDP: a background thread waits for packets and drops their text in this queue.
        readonly ConcurrentQueue<string> inbox = new ConcurrentQueue<string>();
        UdpClient udp;
        Thread receiveThread;

        void Awake()
        {
            Port = PlayerPrefs.GetInt(PortKey, config.udpPort);
            UseDummy = PlayerPrefs.GetInt(DummyKey, dummyByDefault ? 1 : 0) == 1;
        }

        void Start()
        {
            StartListening(Port);
        }

        void Update()
        {
            ReadPackets();
        }

        void OnDestroy()
        {
            StopListening();
        }

        // ---------- Called by the HUD ----------

        public void SetUseDummy(bool useDummy)
        {
            UseDummy = useDummy;
            lastReadingTime = -1f; // offline until the new source sends something
            PlayerPrefs.SetInt(DummyKey, useDummy ? 1 : 0);
        }

        public void SetPort(int port)
        {
            StartListening(port);
            PlayerPrefs.SetInt(PortKey, port);
        }

        // ---------- Readings ----------

        void AddReading(float lux, float temperatureC, float humidity)
        {
            // TODO 3: Store the new reading so other scripts can see it.
            //   1. Copy the three values into the Lux, TemperatureC and Humidity properties.
            //   2. Add 1 to ReadingCount. (Plant.cs watches it to spot new readings.)
            //   3. Remember when this reading arrived, for IsOnline.
            // Hint: for step 3, look at what IsOnline compares lastReadingTime with.
        }

        // The DummySensor calls this with each made-up reading.
        public void ReceiveDummyReading(float lux, float temperatureC, float humidity)
        {
            if (!UseDummy) return; // using the real sensor, so ignore dummy data
            AddReading(lux, temperatureC, humidity);
        }

        // Turn any packets the background thread received into readings.
        void ReadPackets()
        {
            string json;
            while (inbox.TryDequeue(out json))
            {
                if (UseDummy) continue; // using dummy data, so ignore Wi-Fi

                Packet packet = ParsePacket(json);
                if (packet != null) AddReading(packet.lux, packet.tempC, packet.humidity);
            }
        }

        // The sensor board sends JSON like {"id":"plant1","lux":412.5,"tempC":22.4,"humidity":47.9}.
        // JsonUtility fills in fields whose names match the JSON keys.
        [Serializable]
        class Packet
        {
            public string id;
            public float lux = -1f;        // these defaults are out of range,
            public float tempC = -999f;    // so a missing key makes the packet invalid
            public float humidity = -1f;
        }

        // Returns the packet, or null if it's broken, from a different plant, or has impossible values.
        Packet ParsePacket(string json)
        {
            Packet packet;
            try
            {
                packet = JsonUtility.FromJson<Packet>(json);
            }
            catch (ArgumentException)
            {
                return null; // not valid JSON
            }

            if (packet == null) return null;

            // TODO 4: Reject bad packets by returning null. Reject the packet if:
            //   - its id isn't this game's plant (config.plantId)
            //   - lux is below 0 or above 100000
            //   - tempC is below -40 or above 85
            //   - humidity is below 0 or above 100
            // These are each chip's measuring range. Anything outside it is a broken reading.
            // Hint: one if per check. || means "or". Look at the Packet class's default values:
            // why does a missing key also fail these checks?

            return packet;
        }

        // ---------- UDP networking ----------
        //
        // Why a thread? Waiting for a packet pauses until one arrives.
        // If Unity's main thread waited, the whole game would freeze.
        // So ReceiveLoop waits on a background thread instead.
        // Rule: the background thread never touches Unity objects. Only Update does.

        void StartListening(int port)
        {
            StopListening();
            Port = port;

            try
            {
                udp = new UdpClient(port);
            }
            catch (SocketException e)
            {
                Debug.LogError("Sprout: could not open UDP port " + port + ". Is another app using it? " + e.Message);
                return;
            }

            UdpClient client = udp;
            receiveThread = new Thread(() => ReceiveLoop(client));
            receiveThread.IsBackground = true; // don't keep the app running after quit
            receiveThread.Start();
            Debug.Log("Sprout: listening for sensor packets on UDP port " + port);
        }

        void StopListening()
        {
            if (udp != null)
            {
                udp.Close(); // makes the waiting Receive() fail, which ends ReceiveLoop
                udp = null;
            }
            if (receiveThread != null)
            {
                receiveThread.Join(500); // wait up to half a second for it to finish
                receiveThread = null;
            }
        }

        // BACKGROUND THREAD: wait for packets and queue their text. No Unity calls here!
        void ReceiveLoop(UdpClient client)
        {
            IPEndPoint sender = new IPEndPoint(IPAddress.Any, 0);
            while (true)
            {
                try
                {
                    byte[] bytes = client.Receive(ref sender); // waits here until a packet arrives
                    inbox.Enqueue(Encoding.UTF8.GetString(bytes));
                }
                catch (ObjectDisposedException)
                {
                    return; // StopListening closed the socket
                }
                catch (SocketException)
                {
                    if (client.Client == null) return; // socket was closed
                    // Otherwise it was a brief network hiccup: keep listening.
                }
            }
        }
    }
}