using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace Sprout
{
    // Gets soil readings, either from the real ESP32 over Wi-Fi (UDP)
    // or from a DummySensor, so the game also works with no hardware.
    // UseDummy decides which one it listens to. The other one is ignored.
    //
    // Other scripts only need three things from here:
    //   Raw          the latest reading (0-4095, lower = wetter)
    //   ReadingCount goes up by 1 every time a new reading arrives
    //   IsOnline     false if no reading has arrived for a while
    public class PlantSensor : MonoBehaviour
    {
        const string PortKey = "Sprout.UdpPort";
        const string DummyKey = "Sprout.UseDummy";

        [SerializeField] GameConfig config;
        [Tooltip("Use dummy data instead of the ESP32 the first time the game runs. After that, the Settings panel choice is remembered.")]
        [SerializeField] bool dummyByDefault = true;

        public int Raw { get; private set; }
        public int ReadingCount { get; private set; }
        public bool UseDummy { get; private set; }
        public int Port { get; private set; }

        public bool IsOnline
        {
            get
            {
                if (lastReadingTime < 0f) return false; // nothing has arrived yet
                return Time.time - lastReadingTime < config.offlineTimeoutSeconds;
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

        void AddReading(int raw)
        {
            Raw = raw;
            ReadingCount++;
            lastReadingTime = Time.time;
        }

        // The DummySensor calls this with each made-up reading.
        public void ReceiveDummyReading(int raw)
        {
            if (!UseDummy) return; // using the real sensor, so ignore dummy data
            AddReading(raw);
        }

        // Turn any packets the background thread received into readings.
        void ReadPackets()
        {
            string json;
            while (inbox.TryDequeue(out json))
            {
                if (UseDummy) continue; // using dummy data, so ignore Wi-Fi

                int raw = ParsePacket(json);
                if (raw >= 0) AddReading(raw);
            }
        }

        // The ESP32 sends JSON like {"id":"plant1","raw":2140,"t":123456}.
        // JsonUtility fills in fields whose names match the JSON keys.
        [Serializable]
        class Packet
        {
            public string id;
            public int raw = -1; // stays -1 if "raw" is missing
        }

        // Returns the raw value, or -1 if the packet is broken or from a different plant.
        int ParsePacket(string json)
        {
            Packet packet;
            try
            {
                packet = JsonUtility.FromJson<Packet>(json);
            }
            catch (ArgumentException)
            {
                return -1; // not valid JSON
            }

            if (packet == null) return -1;
            if (packet.id != config.plantId) return -1;
            if (packet.raw < 0 || packet.raw > 4095) return -1;
            return packet.raw;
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