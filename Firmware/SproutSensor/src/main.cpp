// Sprout: Plant Pet - sensor firmware for an ESP32
//
// Reads the Pimoroni Multi-Sensor Stick and sends light, temperature and humidity
// to the Unity game over Wi-Fi, every 2 seconds.
//
// The stick has three chips. Sprout uses two of them:
//   LTR559   light, in lux                       I2C address 0x23
//   BME280   temperature (°C) and humidity (%)    I2C address 0x76  (also pressure, not used)
//   LSM6DS3  motion                               I2C address 0x6A  (not used)
//
// ---------- Setup (VS Code + PlatformIO) ----------
// 1. Wiring: plug a Qw/ST (STEMMA QT / Qwiic) cable into the stick, and the other end
//    into the Adafruit Metro ESP32-S3's STEMMA QT socket. That's it: no other wires.
//    (Using jumper wires instead? red -> 3V3 (NOT 5V), black -> GND,
//     blue -> SDA, yellow -> SCL. On the Metro ESP32-S3 those are GPIO 47 and 48.)
// 2. In VS Code, install the PlatformIO IDE extension, then File > Open Folder... and pick
//    this project's Firmware/SproutSensor folder (the one with platformio.ini in it).
//    PlatformIO downloads the ESP32 tools and the Adafruit BME280 library by itself.
// 3. Copy include/secrets.example.h to include/secrets.h, then put your Wi-Fi name and password in it.
//    The ESP32 only works with 2.4 GHz Wi-Fi.
// 4. Plug in the board. In the PlatformIO toolbar at the bottom of VS Code:
//      tick (Build), then arrow (Upload), then plug (Serial Monitor) to watch the readings.
//    Using a different ESP32 board? Change "board" in platformio.ini to match yours.
// 5. In the game, turn off "Use dummy data" in Settings.
//
// What it sends (one UDP packet, plain text JSON):
//   {"id":"plant1","lux":412.5,"tempC":22.4,"humidity":47.9}
// The game ignores packets whose id doesn't match the Plant Id in its GameConfig.

#include <Arduino.h>
#include <WiFi.h>
#include <WiFiUdp.h>
#include <Wire.h>
#include <Adafruit_BME280.h>

#if __has_include("secrets.h")
#include "secrets.h"
#else
#error "Copy include/secrets.example.h to include/secrets.h and put your Wi-Fi name and password in it."
#endif

// ---------- Settings: change these to match your setup ----------

const char* PLANT_ID = "plant1";   // must match Plant Id in the game's GameConfig
const int GAME_PORT = 5005;        // must match UDP Port in the game's Settings panel

// Where to send readings.
//   Leave it empty ("") to broadcast to every computer on your Wi-Fi. Easiest: no setup.
//   Or put your computer's IP address here, e.g. "192.168.1.42", if broadcasts don't arrive
//   (some school and office networks block them).
const char* GAME_COMPUTER_IP = "";

// I2C pins. SDA and SCL are the board's own I2C pins, the ones wired to its STEMMA QT socket.
// PlatformIO fills them in from the "board" in platformio.ini (Metro ESP32-S3: SDA 47, SCL 48).
// Only replace them with numbers if you wire the stick to different pins.
const int SDA_PIN = SDA;           // I2C data pin
const int SCL_PIN = SCL;           // I2C clock pin

const unsigned long SEND_EVERY_MS = 2000;

// ---------- Sensor addresses ----------

const uint8_t BME280_I2C_ADDRESS = 0x76;
const uint8_t LTR559_I2C_ADDRESS = 0x23;

// LTR559 registers (from the LTR-559ALS-01 datasheet)
const uint8_t LTR559_ALS_CONTROL = 0x80;   // gain and on/off
const uint8_t LTR559_ALS_MEAS_RATE = 0x85; // how long each reading takes, and how often
const uint8_t LTR559_PART_ID = 0x86;       // should read 0x92
const uint8_t LTR559_ALS_DATA = 0x88;      // 4 bytes: channel 1 then channel 0, low byte first

// Light settings. Gain 1x measures from about 1 to 64,000 lux, enough for direct sun.
// (Higher gain sees dimmer light, but maxes out sooner.)
const float LIGHT_GAIN = 1.0f;
const float LIGHT_INTEGRATION_MS = 100.0f;

// ---------- Globals ----------

Adafruit_BME280 bme;
WiFiUDP udp;
unsigned long lastSendTime = 0;
bool lightSensorOk = false;
bool bmeOk = false;

// ---------- Function list ----------
// In a .cpp file, C++ must know a function exists before it's used.
// These lines promise "these functions are written further down".
void connectToWifi();
IPAddress gameAddress();
bool startBme280();
bool startLtr559();
float readLux();
float luxFromChannels(uint16_t ch0, uint16_t ch1);
void writeRegister(uint8_t device, uint8_t reg, uint8_t value);
uint8_t readRegister(uint8_t device, uint8_t reg);
void scanI2cBus();

// ================================================================
// setup() runs once when the board powers on
// ================================================================

void setup()
{
  Serial.begin(115200);

  // This board talks to the computer over its own USB port, which takes a moment to connect.
  // Wait up to 3 seconds for the Serial Monitor, so the first messages aren't lost.
  while (!Serial && millis() < 3000)
  {
    delay(10);
  }
  Serial.println();
  Serial.println("Sprout sensor starting");

  Wire.begin(SDA_PIN, SCL_PIN);
  Serial.print("I2C on SDA pin ");
  Serial.print(SDA_PIN);
  Serial.print(", SCL pin ");
  Serial.println(SCL_PIN);

  bmeOk = startBme280();
  lightSensorOk = startLtr559();

  // If a sensor is missing, list what IS on the I2C bus. That tells you if it's a cable problem
  // (nothing found) or an address problem (something found, but not where we expected).
  if (!bmeOk || !lightSensorOk)
  {
    scanI2cBus();
  }

  connectToWifi();
}

// ================================================================
// loop() runs over and over, forever
// ================================================================

void loop()
{
  // Lost Wi-Fi? Try again before doing anything else.
  if (WiFi.status() != WL_CONNECTED)
  {
    connectToWifi();
  }

  // Only send every SEND_EVERY_MS. millis() is the time since power-on, in milliseconds.
  if (millis() - lastSendTime < SEND_EVERY_MS) return;
  lastSendTime = millis();

  if (!bmeOk || !lightSensorOk)
  {
    Serial.println("A sensor didn't start. Check the cable, then press the board's reset button.");
    return;
  }

  // 1. Read the sensors.
  bme.takeForcedMeasurement(); // wake the BME280 for one reading
  float temperatureC = bme.readTemperature();
  float humidity = bme.readHumidity();
  float lux = readLux();

  if (isnan(temperatureC) || isnan(humidity) || lux < 0)
  {
    Serial.println("Bad reading, skipping this one.");
    return;
  }

  // 2. Turn them into the JSON text the game expects.
  char json[128];
  snprintf(json, sizeof(json),
           "{\"id\":\"%s\",\"lux\":%.1f,\"tempC\":%.2f,\"humidity\":%.1f}",
           PLANT_ID, lux, temperatureC, humidity);

  // 3. Send it.
  udp.beginPacket(gameAddress(), GAME_PORT);
  udp.print(json);
  bool sent = udp.endPacket();

  Serial.print(sent ? "Sent " : "Send failed ");
  Serial.println(json);
}

// ================================================================
// Wi-Fi
// ================================================================

void connectToWifi()
{
  Serial.print("Connecting to Wi-Fi \"");
  Serial.print(WIFI_NAME);
  Serial.print("\"");

  WiFi.mode(WIFI_STA);
  WiFi.begin(WIFI_NAME, WIFI_PASSWORD);

  // Wait up to 20 seconds, printing a dot every half second.
  unsigned long startTime = millis();
  while (WiFi.status() != WL_CONNECTED && millis() - startTime < 20000)
  {
    delay(500);
    Serial.print(".");
  }
  Serial.println();

  if (WiFi.status() == WL_CONNECTED)
  {
    Serial.print("Connected. This board's IP address is ");
    Serial.println(WiFi.localIP());
    Serial.print("Sending readings to ");
    Serial.print(gameAddress());
    Serial.print(" port ");
    Serial.println(GAME_PORT);
  }
  else
  {
    Serial.println("Couldn't connect. Check the name and password in secrets.h. Trying again soon.");
  }
}

// The address readings go to: your computer's IP if you set one, otherwise the broadcast address.
IPAddress gameAddress()
{
  IPAddress address;
  if (strlen(GAME_COMPUTER_IP) > 0 && address.fromString(GAME_COMPUTER_IP))
  {
    return address;
  }

  // Broadcast address: our IP with every "host" bit set to 1.
  // e.g. IP 192.168.1.42 with mask 255.255.255.0 -> 192.168.1.255
  IPAddress ip = WiFi.localIP();
  IPAddress mask = WiFi.subnetMask();
  for (int i = 0; i < 4; i++)
  {
    address[i] = ip[i] | (~mask[i] & 0xFF);
  }
  return address;
}

// ================================================================
// BME280: temperature and humidity
// ================================================================

bool startBme280()
{
  if (!bme.begin(BME280_I2C_ADDRESS, &Wire))
  {
    Serial.println("BME280 not found at 0x76.");
    return false;
  }

  // "Forced mode": the chip sleeps between readings and only wakes when asked.
  // That keeps it from warming itself up, so the temperature stays accurate.
  bme.setSampling(Adafruit_BME280::MODE_FORCED,
                  Adafruit_BME280::SAMPLING_X1,   // temperature
                  Adafruit_BME280::SAMPLING_NONE, // pressure: not used
                  Adafruit_BME280::SAMPLING_X1,   // humidity
                  Adafruit_BME280::FILTER_OFF);

  Serial.println("BME280 ready.");
  return true;
}

// ================================================================
// LTR559: light
// There's no Arduino library for this chip, so we talk to it directly.
// I2C basics: to set a register, send its number then the value.
// To read, send its number, then ask for some bytes back.
// ================================================================

bool startLtr559()
{
  uint8_t partId = readRegister(LTR559_I2C_ADDRESS, LTR559_PART_ID);
  if (partId != 0x92)
  {
    Serial.print("LTR559 not found at 0x23 (part ID was 0x");
    Serial.print(partId, HEX);
    Serial.println(", expected 0x92).");
    return false;
  }

  // Turn the light sensor on (bit 0 = 1) with gain 1x (bits 2-4 = 000).
  writeRegister(LTR559_I2C_ADDRESS, LTR559_ALS_CONTROL, 0b00000001);

  // Integration time 100 ms (bits 3-5 = 000), new reading every 500 ms (bits 0-2 = 011).
  writeRegister(LTR559_I2C_ADDRESS, LTR559_ALS_MEAS_RATE, 0b00000011);

  delay(600); // wait for the first reading
  Serial.println("LTR559 ready.");
  return true;
}

// Returns light in lux, or -1 if the chip didn't answer.
float readLux()
{
  // Read all 4 data bytes in one go, starting at 0x88. The chip needs this order.
  Wire.beginTransmission(LTR559_I2C_ADDRESS);
  Wire.write(LTR559_ALS_DATA);
  if (Wire.endTransmission(false) != 0) return -1;
  if (Wire.requestFrom(LTR559_I2C_ADDRESS, (size_t)4, true) != 4) return -1;

  // Each channel is 2 bytes, low byte first. Read them one at a time, in order.
  uint8_t ch1Low = Wire.read();
  uint8_t ch1High = Wire.read();
  uint8_t ch0Low = Wire.read();
  uint8_t ch0High = Wire.read();

  uint16_t ch1 = ch1Low | (ch1High << 8); // infrared only
  uint16_t ch0 = ch0Low | (ch0High << 8); // visible + infrared

  return luxFromChannels(ch0, ch1);
}

// The LTR559 datasheet's formula. The chip sees two kinds of light (channel 0 and channel 1),
// and the mix tells it what sort of lamp or sunlight it's under. Each mix gets its own sum.
float luxFromChannels(uint16_t ch0, uint16_t ch1)
{
  uint32_t total = (uint32_t)ch0 + ch1;
  if (total == 0) return 0;

  float ratio = ch1 * 100.0f / total; // % of the light that's infrared

  float lux;
  if (ratio < 45)      lux = 1.7743f * ch0 + 1.1059f * ch1;
  else if (ratio < 64) lux = 4.2785f * ch0 - 1.9548f * ch1;
  else if (ratio < 85) lux = 0.5926f * ch0 + 0.1185f * ch1;
  else                 lux = 0;

  lux = lux / LIGHT_GAIN / (LIGHT_INTEGRATION_MS / 100.0f);
  if (lux < 0) lux = 0;
  return lux;
}

// ---------- I2C helpers ----------

void writeRegister(uint8_t device, uint8_t reg, uint8_t value)
{
  Wire.beginTransmission(device);
  Wire.write(reg);
  Wire.write(value);
  Wire.endTransmission();
}

uint8_t readRegister(uint8_t device, uint8_t reg)
{
  Wire.beginTransmission(device);
  Wire.write(reg);
  if (Wire.endTransmission(false) != 0) return 0;
  if (Wire.requestFrom(device, (size_t)1, true) != 1) return 0;
  return Wire.read();
}

// Knock on every I2C address and print the ones that answer.
// The Multi-Sensor Stick should show 0x23 (light), 0x6A (motion) and 0x76 (temperature/humidity).
void scanI2cBus()
{
  Serial.print("Devices found on the I2C bus:");
  int found = 0;
  for (uint8_t address = 1; address < 127; address++)
  {
    Wire.beginTransmission(address);
    if (Wire.endTransmission() == 0)
    {
      Serial.print(" 0x");
      Serial.print(address, HEX);
      found++;
    }
  }
  if (found == 0)
  {
    Serial.print(" none. Check the cable is pushed all the way in at both ends.");
  }
  Serial.println();
}
