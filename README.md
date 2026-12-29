# Oyen

A small cat that lives next to your mouse pointer on Windows. It follows the pointer across the whole desktop, swats when you click, naps when you rest, and plays with a ball of yarn.

"Oyen" is the Indonesian nickname for orange cats.

![Four cat designs in eight poses](cat-designs.png)

## What it does

| You do this | The cat does this |
|---|---|
| Move the pointer | Follows it; walks, then runs when you move fast |
| Rest the pointer | Sits beside it, and naps after a while |
| Left or right click | Swats the pointer with a paw |
| Hold and drag | Puts both paws on the pointer and walks along |
| Middle click | Hops |
| Hold the middle button | Runs on a treadmill, faster the further you move the pointer |
| Back or forward button | Tumbles to the left or to the right |
| Scroll | Rolls up into a ball and spins |
| Change the volume | Meows, and spells how loud it is: `meow!` `Meow!` `MEow!` `MEOw!` `MEOW!` |
| Shake the pointer gently | Purrs, with hearts |
| Shake it hard | Gets dizzy and falls over |
| Type (optional) | Pulls out a keyboard and types along with you |

There is also a ball of yarn you can grab and throw. When you leave the pointer alone, the cat plays with it, and travels back to the pointer through a portal when you return.

![The cat types along](typing-mockup.gif) ![Hop and treadmill](middle-mockup.gif)

## Install

1. Download `OyenSetup.exe` from the [Releases](../../releases) page.
2. Run it. It installs for your user only and does not ask for administrator rights.
3. The cat appears next to your pointer, and a cat icon appears in the system tray.

Needs Windows 10 (version 1809 or later) or Windows 11, 64-bit. Nothing else has to be installed.

**The installer is not digitally signed.** Windows SmartScreen will warn about it: choose **More info**, then **Run anyway**. Some antivirus programs may also be suspicious, because the app floats on top of other windows and can notice key presses (see Privacy).

To remove it, use **Settings → Apps → Installed apps → Oyen**.

## Settings

Right-click the tray icon. Double-click it to pause.

- **Design:** four cats (Original, Bakpao, Kampung, Anggora) and four other animals (fox, rabbit, puppy, mouse-deer).
- **Coat, Size, Sounds.** Sounds are off at first.
- **Yarn ball**, how long the pointer must rest before a game starts, and how long a game lasts.
- **Portal travel.**
- **Petting and feeding.** In its house you can stroke the cat, and bring it kibble from the jar to the bowl. After five scoops the jar shuts for two to three hours.
- **Cat house.** Sends the cat home through a portal: to its house, a window you can resize or make fullscreen (F11), or to a small carrier that stays on top. Your normal pointer comes back meanwhile.
- **Type along with me.** Off at first.
- **Typing sound.** Paw tap (the default), Membrane, Mechanical, Super clicky, or one of two real mechanical keyboards. Heard only when Sounds are on.
- **Hide in fullscreen apps**, so it stays out of games and videos.
- **Start with Windows.**

![The other animals](animals.png)

## Privacy

- Oyen never connects to the internet.
- It sees mouse buttons and the wheel so that the cat can react. Clicks pass straight through the cat to whatever is under it.
- It only notices key presses while **Type along with me** is on. Even then it only learns that *a* key was pressed, not which one. Nothing is saved, logged or sent. The keys that light up on the cat's keyboard are random.
- It reads the system volume and never changes it.
- Settings are kept in `oyen-settings.json` next to the program.

## How it works

- C# on .NET 10, with WinForms for the tray menu.
- The cat is a small 3D skeleton of tapered limbs, drawn flat by the program's own software renderer. Every pixel knows its depth, so body parts hide each other correctly from any angle.
- The cat, the yarn and the portals are transparent windows that stay on top and let clicks through.
- While it runs, the normal arrow is replaced by a small dot. A second small process puts your own cursor back if the app is ever closed by force.
- Sounds are calculated by the program, except the two real mechanical keyboards. Those are single presses cut by `Oyen/sounds/cut.py` from two recordings: "Mechanical keyboard typing HD" by virtualzero and "Mechanical keyboard" from the Freesound community.
- It is built to stay light: on the PC it was developed on it uses under 1% of the CPU.

`PLAN.md` has the full design notes and the history of each version.

## Build it yourself

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and, for the installer, [Inno Setup 6](https://jrsoftware.org/isinfo.php).

```powershell
.\Oyen\build.ps1
```

This makes `Oyen\bin\Oyen.exe`. The script calls the C# compiler inside the SDK directly. `Oyen\Oyen.csproj` is there for a normal `dotnet build`, but has not been tested.

```powershell
.\Oyen\installer\package.ps1
```

This makes `dist\OyenSetup.exe`, with the .NET runtime included.

## Tests

```powershell
.\Oyen\tests\selftest.ps1
```

This runs the behaviour and drawing checks without touching the mouse or the desktop, and saves pictures of the poses in `%TEMP%\oyen-selftest`. The parts run at the same time, so it takes about 20 seconds. The exit code is the number of failed parts.

The scripts in `Oyen\tests` check a running or freshly installed copy on the real desktop. Some of them move the mouse or close the cat, so read a script before you run it.

## Original work

The idea of a pet that follows the pointer is old (Neko did it in the 1980s). Everything in this project is its own: the name, the designs, the animation, the calculated sounds and the code.
