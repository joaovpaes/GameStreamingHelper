# If the PC shuts down

Before changing anything, the app writes down on the disk how your PC was. That is why it can put everything back even after a crash or a power cut.

## What happens in each case

| What happened | How the PC goes back |
|---|---|
| The device lost the connection | The PC waits for it to come back. Open Moonlight and continue where you stopped |
| Sunshine closed or crashed | The app puts the PC back in a few seconds |
| The app crashed | The PC goes back as soon as the app is opened again. A game that was frozen is let go |
| The PC restarted, or the power went out | Windows brings the resolution back by itself. The app does the rest after you sign in |

## Let it work by itself

Turn on **Start with Windows** on the **General** screen. After a power cut, what is left to put back (such as HDR and the FPS limit) depends on the app
being open, and it only opens after you sign in to Windows.

## Turn off the PC after playing

1. End the stream first: overlay (L3 + R3) › **Home** › **End session**, or quit the game from Moonlight.
2. Wait for the screen to go back to normal, and shut down Windows as usual.

If you shut down with the stream on, nothing is damaged: it is the same as the last line of the table above.

## Something did not go back

1. Open the app. Just by opening, it tries again.
2. Still wrong? On the **Dashboard**, if **Restore now** is there, click it.
3. As a last resort, set it by hand: resolution and HDR in Windows, under **Settings** › **System** › **Display**; the FPS limit in RTSS.

Then tell us, with the diagnostic package: the **Log** screen, **Generate report**. The app should have done this for you.

## What the app does not cover yet

- **Before you sign in to Windows**, the app is not open and changes nothing.
- **It does not turn on or wake up** the PC or the monitor.
- **It only takes care of the main monitor.**
