# Sprout sensor firmware: handoff

Context for continuing the ESP32 firmware in VS Code with the PlatformIO extension.

## The project

**Sprout: Plant Pet** is a Unity 6 (6000.5) teaching game for mixed-to-beginner students. A 3D plant on screen reacts to real readings from a sensor next to a real plant.

- **Sensor:** Pimoroni Multi-Sensor Stick (PIM745). It connects over Qw/ST (STEMMA QT / Qwiic), runs at 3.3 V, and talks I2C.

  | Chip | Measures | I2C address | Used? |
  |---|---|---|---|
  | LTR559 | Light (lux) | `0x23` | Yes |
  | BME280 | Temperature (°C) and humidity (%) | `0x76` | Yes (pressure ignored) |
  | LSM6DS3 | Motion | `0x6A` | No |

- **Board:** Adafruit Metro ESP32-S3 (PlatformIO board `adafruit_metro_esp32s3`). The stick plugs into its STEMMA QT socket: SDA = GPIO 47, SCL = GPIO 48. It reads the stick and sends the readings to the game over Wi-Fi (UDP).
- **Game health rules** (in Unity, not the firmware):
  - Each reading has a good range: light 200–25,000 lux, temperature 16–28 °C, humidity 30–70%.
  - All three in range: health regrows. Each one out of range drains health.
  - Below 10 lux counts as night. The plant can sleep in the dark for 12 game-hours in a row.

## The contract with the game (don't break this)

The firmware sends one UDP packet every 2 s to port **5005**. Each packet is plain-text JSON:

```json
{"id":"plant1","lux":412.5,"tempC":22.4,"humidity":47.9}
```

On the Unity side, this is handled in `Assets/Scripts/PlantSensor.cs`:

- Packets are parsed with `JsonUtility`, so key names must match exactly: `id`, `lux`, `tempC`, `humidity`.
- A packet is rejected if any of these is true:
  - `id` doesn't match `GameConfig.plantId` (`"plant1"`)
  - `lux` is outside 0–100000
  - `tempC` is outside −40–85
  - `humidity` is outside 0–100
  - a key is missing
- If no packet arrives for 15 s, the game marks the sensor offline. Health doesn't change while it's offline.
- The port can be changed in the game's Settings panel.
- The game listens on all network interfaces, so a broadcast packet or one sent straight to the PC's IP both work.
- In the game, turn **off** "Use dummy data" in Settings to read the real sensor. It's on by default.

## Files in this folder

```
Firmware/SproutSensor/
  platformio.ini              env adafruit_metro_esp32s3, Arduino framework, 115200 monitor, Adafruit libs
  src/main.cpp                the firmware
  include/secrets.example.h   copy to include/secrets.h and add Wi-Fi name and password
  HANDOFF.md                  this file
```

The repo's `.gitignore` covers `Firmware/**/secrets.h`, `Firmware/**/.pio/` and `Firmware/**/.vscode/`.

## How `src/main.cpp` works

- **Settings at the top:**
  - `PLANT_ID`, `GAME_PORT`
  - `GAME_COMPUTER_IP` (empty means broadcast)
  - `SDA_PIN` / `SCL_PIN`: set to the board's own `SDA` / `SCL`, which PlatformIO fills in from the board definition (47 / 48 on the Metro ESP32-S3).
  - `SEND_EVERY_MS` 2000
- **Startup:** waits up to 3 s for the USB serial port (the S3 uses native USB, so early messages are otherwise lost). Prints the I2C pins. If a sensor is missing, it scans the I2C bus and prints every address that answers.
- **BME280:** uses the Adafruit BME280 library in *forced mode*, so the chip sleeps between reads and doesn't warm itself up.
  - Temperature and humidity are sampled at x1. Pressure sampling is off.
  - The address constant is `BME280_I2C_ADDRESS`. Don't call it `BME280_ADDRESS`: the Adafruit library already defines a macro with that name (as `0x77`), and the clash breaks the build.
- **LTR559:** there's no Arduino library, so the firmware talks to its registers directly. These were checked against Pimoroni's own Python driver (`pimoroni/ltr559-python`).
  - `PART_ID` `0x86` must read `0x92`.
  - `ALS_CONTROL` `0x80` is set to `0x01`: active, gain 1x. That covers about 1–64k lux, enough for direct sun, but low-light resolution is coarse (about 1.8 lux per count).
  - `ALS_MEAS_RATE` `0x85` is set to `0x03`: 100 ms integration, a new reading every 500 ms.
  - `ALS_DATA` `0x88` is read as 4 bytes in one go: channel 1 low and high, then channel 0 low and high.
  - Lux uses the datasheet formula, which picks the coefficients by the ratio `ch1 / (ch0 + ch1)`. The cutoffs are 45 / 64 / 85%.
- **Wi-Fi:**
  - Connects in station mode, waiting up to 20 s. It retries in `loop()` if the connection drops.
  - Sends to the subnet broadcast address (worked out from the IP and subnet mask) unless `GAME_COMPUTER_IP` is set.
- **JSON:** built with `snprintf`, so there's no ArduinoJson dependency.
- **Serial monitor:** prints each packet it sends and clear error messages if a sensor is missing.
- **Code style:** it's written for beginners. Plain names, comments that explain *why*, no clever tricks. Keep it that way.

## Status

Done:
- Sketch written, then converted from `.ino` to a PlatformIO project.
- Portability fixes: bytes read one at a time; `Wire.requestFrom(addr, (size_t)n, true)`.
- Switched to the Metro ESP32-S3: I2C pins now come from the board definition (the old 21/22 don't work on an S3).
- **Compiles** with no warnings (espressif32 9.0.0): about 25% RAM, 49% flash.
- **Runs on the real board.** Both sensors are detected, Wi-Fi connects, and packets go out every 2 s.
- **Broadcast works on the home network.** A listener on the Mac received the packets from the board on port 5005.

Not done yet:
1. **Readings not yet checked against a reference.** First run, indoors in the evening: about 21 lux, 28.9 °C, 25% humidity.
   - 28.9 °C is above the game's 28 °C limit, and probably warmer than the room. Together with the low humidity, that suggests the sensor is warmed by something nearby (often the board itself). Compare with a room thermometer, and try moving the stick away from the board on a longer cable.
   - To check the light sensor responds, shine a phone torch on it. The value should jump to thousands.
2. **The game hasn't been checked with the real sensor yet.** Run the game in Play mode with dummy data off and confirm the HUD shows the live readings. macOS may ask to allow incoming connections for the Unity Editor the first time. Click Allow.
3. **School Wi-Fi may block broadcasts.** If the game never goes online there, set `GAME_COMPUTER_IP` to the PC's IP.

## Open choices (ask before changing)

- **Temperature offset:** if the sensor reads high even away from the board, a fixed correction (for example `TEMPERATURE_OFFSET_C`) could be added. Humidity would then need recalculating too.
- **Light gain:** auto-gain (switching to a higher gain in dim light) would improve night readings, but it adds complexity for students.
- **Motion sensor:** the LSM6DS3 is deliberately unused. "Tap to pet" was considered and turned down.

## Working preferences

- If anything is low-confidence, pause and ask before going ahead.
- For Unity Editor work, use the Unity plugin with the Unity pipeline package (`unity command ...`), not direct file hacks.
- The project's audience is beginner students: favour clarity over cleverness.
