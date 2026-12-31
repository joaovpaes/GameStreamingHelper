# Download, update and test

Which version to choose, how to change versions and how to help test the next one.

## Which version to choose

| Version | Name on GitHub, for example | Who it is for |
|---|---|---|
| **Stable** | `v0.2.0`, marked **Latest** | Everyone. It passed the tests |
| **Candidate** | `v0.2.0-rc.2`, marked **Pre-release** | Those who want to help: it becomes the stable one if nothing breaks |
| **Preview** | `v0.2.0-preview.8`, marked **Pre-release** | Those who want what is new and accept that something may fail |

They are all on the [Releases page](https://github.com/joaovpaes/GameStreamingHelper/releases). The notes of each version say what changed and what
does not work yet.

## Check the download (optional)

Each version comes with a `SHA256SUMS.txt` file, with a code for each download. In PowerShell, run `Get-FileHash` followed by the path of the file. The
code must be the same as the one in the list.

## Update

Do it with no stream on. Your settings and profiles stay.

**With the zip:**

1. Right-click the icon next to the clock and choose **Exit**.
2. Unzip the new version over the app's folder, replacing everything, and open `GameStreamingHelper.exe`.
3. On the **General** screen, if **Update** or **Reinstall** appears, click it. After updating the Playnite extension, restart Playnite.

**With the installer (from 0.3):** download and open the `Setup.exe` of the new version. To be told when a stable version is out, turn on **Tell me when
a new version of the app is out** on the **General** screen, under **Features in testing**. The app only downloads and installs when you click.

### Coming from the old name, SunshineHelper

SunshineHelper is the old name of this app, used until `v0.2.0-rc.1`. Coming from it takes a few more steps, once: they are in the
[notes of `v0.2.0`](../releases/v0.2.0.md#how-to-update).

## Go back to the previous version

1. Close the app: icon next to the clock, **Exit**.
2. Unzip the old version over the app's folder and open it.
3. On the **General** screen, click **Update** or **Reinstall** if they appear.

Before updating, keep a copy of the folder `%LOCALAPPDATA%\GameStreamingHelper`: an older version may not read settings saved by a newer one.

## Features in testing

On the **General** screen, **Features in testing** shows what is new and has not finished its tests. Each one is off until you turn it on, and you can
turn it off at any time. If nothing is in testing in your version, the card does not appear.

## Help test

You do not need to know how to program. Play as you usually do and tell what happened, good or bad, in an
[issue](https://github.com/joaovpaes/GameStreamingHelper/issues/new/choose). A report from a device the author does not have is worth a lot. The ones
already tested are in the [README](../../README.md#tested-devices).
