# Install and first steps

Set aside about 15 minutes. You do this once, on the PC.

## What you need

- **Windows 11** (64-bit), up to date. Windows 10 and Arm PCs are not supported.
- **[Sunshine](https://github.com/SunshineStream/Sunshine/releases)**, already working with **[Moonlight](https://moonlight-stream.org)** on your
  device. If you have never streamed, do that first: it is easier to find a problem one step at a time.
- **[Playnite](https://playnite.link)**, the program that shows your games like a console. Open it once on the PC and finish its first questions.
- **[ViGEmBus](https://github.com/nefarius/ViGEmBus/releases)** 1.22, which creates the virtual controller.
- **[RTSS](https://www.guru3d.com/download/rtss-rivatuner-statistics-server-download/)** 7.3.7 or newer, only if you want to limit the FPS.

Sunshine's own hardware requirements apply, and a cable or 5 GHz Wi-Fi is recommended. The full table is in the
[README](../../README.md#requirements).

## Step 1: get the app

1. Open the [Releases page](https://github.com/joaovpaes/GameStreamingHelper/releases) and choose the version marked **Latest**.
2. Under **Assets**, download the `.zip` file.
3. Unzip **all of it** into a folder of yours, such as `C:\Programs\GameStreamingHelper`, and open `GameStreamingHelper.exe`.

It worked if the app's icon shows up next to the clock.

**Windows shows "Windows protected your PC"?** The app is not signed yet, so Windows does not know it. If you trust where you downloaded it from,
click **More info** and then **Run anyway**.

**From 0.3 there is also an installer:** the file that ends in `Setup.exe`. It needs no administrator, creates the Start menu shortcut and shows
up under **Installed apps** in Windows.

## Step 2: set up the app

On the **General** screen:

1. Turn on **Start with Windows**. The app must be open **before** the stream; if it is closed, the stream starts without a profile.
2. Under **Sunshine log file**, click **Browse...** and choose `sunshine.log`. It is usually in `C:\Program Files\Sunshine\config`.
3. Under **Playnite extension**, click **Install** and restart Playnite. With it, the app knows which game is open.

It worked if the **Dashboard** says **Log reader running.**

## Step 3: set up Sunshine

**From 0.3, the assistant does this step for you:** go to [The assistant](#the-assistant-from-03). By hand, open Sunshine's page on the PC
(`https://localhost:47990`) and:

1. In **Configuration** › **General**, set the log level to **Debug**.
2. In **Configuration** › **Input**, choose the **Xbox 360** controller and the **ViGEmBus** driver. The overlay only reads this kind of
   controller. Save and apply.
3. In **Applications**, edit the application that opens Playnite, or create one. Change `C:\Programs\GameStreamingHelper` to your folder and
   `YOUR_USER` to your Windows user name:

| Field | What to write |
|---|---|
| **Command** | `"C:\Programs\GameStreamingHelper\GameStreamingHelper.LaunchWait.exe" "C:\Users\YOUR_USER\AppData\Local\Playnite\Playnite.FullscreenApp.exe"` |
| **Command Preparations**, **Do** | `"C:\Programs\GameStreamingHelper\GameStreamingHelper.Trigger.exe" start` |
| **Command Preparations**, **Undo** | `"C:\Programs\GameStreamingHelper\GameStreamingHelper.Trigger.exe" end` |

Put these commands only in the application that opens Playnite. The first one opens Playnite and ends the stream when you close it; without it,
**End session**, **Desktop mode** and hiding the mouse and the taskbar do not work.

## Step 4: create the first profile

1. On the **Profiles** screen, click **New profile** and give it a name, such as "TV".
2. Under **Devices**, write the name of the device as Moonlight shows it to Sunshine. Not sure? Leave it empty and turn on **Default profile**:
   it is used when no name matches.
3. Under **Resolution**, **HDR** and **FPS limit**, choose what the PC should do. **Follow the client** uses what Moonlight asks for, **Fix** is
   always the same value and **Leave as is** changes nothing.
4. Click **Save**.

If a notice about RTSS appears, click **Repair** and accept the Windows prompt. It happens only once.

## Step 5: make the first stream

1. On your device, open Moonlight and choose the Playnite application.
2. Wait for the app's screen to leave. Playnite should show up in full screen, at the resolution of the profile.
3. Hold **L3 + R3** (press both sticks) for 3 seconds. The overlay opens on the right.
4. On the **Home** tab, choose **End session**.

It worked if the PC goes back to the resolution it had before.

Before you play for real, prepare each game once, on the PC: see [Per-game tuning](../ajuste-por-jogo.md#recommended-get-the-game-ready-before-you-stream).

## The assistant (from 0.3)

The assistant checks the PC, installs what is missing and sets up Sunshine, with a single administrator prompt. Nothing changes before you see it.

1. On the **General** screen, under **Features in testing**, turn on **Check whether the PC is ready to stream**. The **Health** screen shows up in
   the menu.
2. Open **Health** and click **Run the assistant**.
3. Follow the steps and click **Apply**. Windows asks for permission once: choose **Yes**.
4. In **Check**, click **Test**. The screen changes for 10 seconds and comes back by itself.

To undo what was changed in Sunshine, click **Undo** on the Sunshine line of the assistant, or on the **Sunshine settings** card, on the
**General** screen.

## Uninstall

1. On the **General** screen, turn off **Start with Windows** and click **Remove** on the Playnite extension and on the permission for games that
   run as administrator, if you used them. If the app set up Sunshine, click **Undo** on the **Sunshine settings** card.
2. Right-click the icon next to the clock and choose **Exit**.
3. In Sunshine, remove from the application what you added in step 3, and put the path of Playnite back in **Command**.
4. Delete the app's folder. If you used the installer, uninstall it in Windows, under **Installed apps**.
5. To erase settings and logs too, delete the folder `%LOCALAPPDATA%\GameStreamingHelper`.
