# Profiles and overlay

A **profile** says how the PC should be while one device is connected. The **overlay** is the menu you open with the controller, without leaving
the couch.

## Profiles

The app compares the name of the device that connected with the names in each profile. No name matches? The **Default profile** is used.

| Field | What it changes on the PC |
|---|---|
| **Resolution** | The resolution of the main monitor |
| **HDR** | HDR in Windows, on or off |
| **FPS limit** | The limit of frames per second, through RTSS |

Each one has the same three choices: **Follow the client** (what Moonlight asked for), a value of your own (**Fix**; for HDR, **Turn on** or
**Turn off**) or **Leave as is**.

To start, use **Follow the client** for the resolution and an FPS limit equal to the refresh rate of the device's screen: 60 for a 60 Hz TV. The app
never changes the refresh rate of your monitor.

Under the FPS limit, the app shows which limits run evenly on the PC's monitor: the ones that divide its refresh rate. On a 180 Hz monitor, they are
45, 60, 90 and 180. A limit of 120 may stutter if FreeSync or G-Sync is off on the PC. It is only a hint: the app never changes the limit by itself and
does not know whether FreeSync or G-Sync is on. Even with it on, some games may stutter.

### A resolution higher than your monitor's

The app only asks Windows for the resolution: the graphics card's driver has to offer it. On AMD, turn on **Virtual Super Resolution** in AMD
Software. On NVIDIA, choose the **DSR** factors in the NVIDIA Control Panel. If the driver refuses, the stream goes on at the resolution it had.

### When the device disconnects

By default, the PC stays ready and waits for the device to come back, with the same profile. To have it go back to normal right away, turn on
**Restore the PC on disconnect** in the profile.

## Open the overlay

During a stream, hold **L3 + R3** (press both sticks) for 3 seconds. The game is frozen, picture and sound, while the overlay is open, for up to
10 minutes.

| Button | What it does |
|---|---|
| D-pad | Moves |
| **A** | Chooses |
| **B** | Goes back or closes |
| **LB** and **RB** | Switch tabs |

It only reads the Xbox 360 controller that Sunshine creates with ViGEmBus. If the overlay does not open, see the **Dashboard**: it says what is
missing.

## What each tab has

| Tab | What for |
|---|---|
| **Home** | **Back to Playnite**, **Close the game** and **End session** |
| **Profiles** | Switch profiles now, or create one for this device |
| **Settings and features** | Resolution, HDR, FPS limit, RTSS numbers and the mouse |
| **Windows** | Bring a window to the front, close it or end the program |
| **Shortcuts** | Send keys to the game, such as Alt + Tab |
| **Controller** | Change the buttons that open the overlay and close the game |
| **Problem** | **Restore now**, **Desktop mode** and **Generate report** |

### Change something just for now

In **Settings and features**, left and right change the value and **A** applies it. To keep it for the next streams, press **X** and confirm: only
what you changed goes to the profile. Whatever you do here, the PC goes back to how it was before the stream at the end.

### End the session

**End session** closes the game and Playnite and ends the stream, without Moonlight's menu. Save your game first. If the game does not close in
15 seconds, a screen asks whether to end it or see it.

## Close the game with a button combo

This is off by default. On the **General** screen, turn on **Close the game with the controller**. During the stream, hold **View + Y** for 5 seconds:
the app asks the game to close, like clicking its X. If it does not close, hold again within 15 seconds to end it. What was not saved is lost.

Never closed this way: Windows, Sunshine, this app, Playnite and anything that was already open before the stream.

### Games that run as administrator

Windows does not let a common app close or freeze them. On the **General** screen, under **Games that run as administrator**, click **Allow closing
administrator games** and accept the Windows prompt. It happens once, and **Remove** undoes it.

## Change the buttons

- **For every device:** in the app, open the **Controller** screen and click **Record**.
- **For one device:** on the **Profiles** screen, click **Edit profile** and open **Controller**. This helps when the device's own controller already
  uses those buttons.
- **From the couch:** use the **Controller** tab of the overlay.

The buttons of the combo also reach the game when you press them. If that gets in the way, try **LT + RT + View**.
