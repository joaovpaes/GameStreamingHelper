# Troubleshooting and FAQ

Find what you see on the left and start with the first item on the right.

| What you see | Go to |
|---|---|
| The screen does not change when the stream starts | [The stream starts without a profile](#the-stream-starts-without-a-profile) |
| L3 + R3 does nothing | [The overlay does not open](#the-overlay-does-not-open) |
| The game or Playnite is stuck and you are far from the PC | [Something got stuck](#something-got-stuck-during-the-stream) |
| The game runs, but stays hidden behind the waiting screen | [The game is hidden](#the-game-is-hidden-behind-the-waiting-screen) |
| The resolution, HDR or FPS limit is not what you chose | [Part of the profile was not applied](#part-of-the-profile-was-not-applied) |
| The game drops or closes when the overlay opens | [The game does not like to be frozen](#the-game-does-not-like-to-be-frozen) |
| Blurry picture, stutter or wrong colors | [Per-game tuning](../ajuste-por-jogo.md#if-something-does-not-look-right) |
| The PC did not go back to normal | [If the PC shuts down](If-the-PC-shuts-down.md#something-did-not-go-back) |

## Fix a problem

### The app does not open

- **Nothing happens:** `PresentationFramework.dll` must be in the same folder as `GameStreamingHelper.exe`. Unzip the whole file again.
- **"Windows protected your PC":** the app is not signed yet. Click **More info** and **Run anyway**, if you trust where it came from.
- **It says SunshineHelper is open:** that is the old name of this app. Quit it with the icon next to the clock, and try again.

### The stream starts without a profile

1. Was the app open before the stream? It must be. Turn on **Start with Windows** on the **General** screen.
2. In Sunshine, does the application you chose in Moonlight have the two commands of
   [step 3 of the installation](Install-and-first-steps.md#step-3-set-up-sunshine)? Without them, the app does not know a stream has started.
3. Open the **Devices** screen. If the device is there with another name, put that name in the profile, or make a **Default profile**.
4. **"The Trigger is gone" on the Dashboard:** the antivirus may have removed the file Sunshine opens. If you trust where you downloaded the app from, restore it in the antivirus history.

### The overlay does not open

1. There must be a stream on: outside it, the buttons do nothing.
2. Look at the **Dashboard**. In Sunshine, under **Configuration** › **Input**, the controller must be **Xbox 360** and the driver, **ViGEmBus**.
3. Hold for the whole 3 seconds, with only those two buttons pressed.
4. Is the game in exclusive full screen? Windows may hide the overlay over it. Change the game to a borderless window.
5. Over a game that runs as administrator, allow it first: see
   [Games that run as administrator](Profiles-and-overlay.md#games-that-run-as-administrator).

### Something got stuck during the stream

Try in this order. Each one is stronger than the one before:

1. Overlay › **Home** › **Close the game**. If it does not close, choose it again within 15 seconds.
2. Overlay › **Windows**: press **Y** on the stuck program to end it.
3. Overlay › **Problem** › **Desktop mode**: shows Windows, for you to answer a message or a sign-in. Do not open games from there.
4. Overlay › **Problem** › **Restore now**: puts the resolution, HDR and FPS limit back without ending the stream.
5. **From 0.3, the rescue mode:** end the stream in Moonlight and open **Resgate (Rescue)**, next to Playnite. It works even with this app stuck. Put it in
   Moonlight beforehand: on the **General** screen, click **Apply** on the **Sunshine settings** card.

### The game is hidden behind the waiting screen

Some games open through a small program of their own, and the app takes that program for the game. You also notice it when the overlay does not freeze
the game. Tell Playnite what the real game is:

1. In Playnite, on the PC, right-click the game › **Edit…** › **Actions**.
2. In the action that opens the game, set **Tracking Mode** to **Process name**.
3. In **Tracking Path**, write the name of the game's program as in Task Manager, without `.exe`. Upper and lower case matter.
4. Save and open the game again.

If the list of actions is empty, the store is what opens the game: tell us about it in an
[issue](https://github.com/joaovpaes/GameStreamingHelper/issues/new/choose).

### Part of the profile was not applied

The overlay and the **Dashboard** say which part it was and why.

- **Resolution:** the driver of the graphics card does not offer it. Choose another one, or see
  [A resolution higher than your monitor's](Profiles-and-overlay.md#a-resolution-higher-than-your-monitors).
- **HDR:** the PC's monitor has to support it. If it does not, choose **Leave as is** in the profile.
- **FPS limit:** RTSS must be open. If the **Profiles** screen shows **Repair**, click it and accept the Windows prompt.

### The game does not like to be frozen

Online games may drop the connection, and some with anti-cheat do not allow it. To leave a game out:

1. Quit the app with the icon next to the clock, and open `%LOCALAPPDATA%\GameStreamingHelper\settings.json` in Notepad.
2. Inside `"controller"` › `"overlay"`, write the name of the game's program, without `.exe`: `"pauseExceptions": ["MyGame"]`.
3. Save and open the app. It worked if the **Controller** screen shows "1 game" under **Exceptions**.

A game that is not frozen may keep receiving the buttons while the overlay is open.

## Report a problem

1. On the **Log** screen, click **Generate report**. From the couch: overlay › **Problem** › **Generate report**.
2. Open the file and **read it before sending**. The app hides keys, passwords, addresses, and your Windows user name, but not the names of devices, games
   and programs. Nothing is sent by itself.
3. Open an [issue](https://github.com/joaovpaes/GameStreamingHelper/issues/new/choose), tell what you did and what happened, and attach the file.

## Frequently asked questions

### Does it replace Sunshine or Moonlight?

No. Sunshine still streams and Moonlight still plays. The app only takes care of the PC around them.

### Does it work with Apollo, Vibepollo or other versions of Sunshine?

It is made for and tested with the official Sunshine only.

### Do I have to use Playnite?

Yes, to have everything. It is the only launcher the app works with. Games from Steam, Xbox and other stores show up inside it.

### Which devices does it work with?

Any that runs Moonlight. The overlay needs a controller connected to the device.

### Does it configure my games?

No. That is up to you, and [Per-game tuning](../ajuste-por-jogo.md) helps.

### Can I use more than one monitor?

You can have them, but the app only takes care of the main one.

### Does it send my data anywhere?

No. There is no telemetry. The app installed by `Setup.exe` asks the project's GitHub page once a day whether a new version is out,
and sends nothing about you or the PC. Apart from that, it only goes to the internet when you ask it to download a program.

### Why does Windows warn about the app?

Because it is not signed yet. The code is open, and you can
[check the download](Download-update-and-test.md#check-the-download-optional).
