# Desktop cat cursor for Windows: development plan

Working name: **Oyen** (Indonesian nickname for orange cats). Change it freely.

## Goal

A small cat that replaces the mouse arrow anywhere on the Windows desktop. It chases the pointer, swats on click and naps when idle. Free, and ours.

**Ours means original.** The site in the video says its name, artwork, animations and code may not be copied. The idea of a cat following the pointer is not theirs alone (Neko did it decades ago). So we make our own cat, name, motion, sounds and code, and never extract files from their site or app.

![Prototype cat from 8 angles](prototype-turnaround.png)

## What the recording shows

| Seen in the video | Our version |
|---|---|
| Cat turns smoothly through every angle | Simple 3D skeleton, drawn flat |
| Small dot marks the exact click point | Real Windows cursor becomes the dot |
| Cat trails the dot and stops just behind it | Spring-style follow |
| Click: paw hits the dot, small impact lines | Swat |
| Legs stretch out when moving fast | Walk and run cycles blended by speed |
| Soft shadow and thick pale outline | Same general technique, our own look |
| Large demo cat gets dizzy (stars) or happy (hearts) | Phase 2 |

The site also lists rolls, naps, meows, colour, size, sounds and pause. Those were not visible on the small cat in the recording.

## Technical decisions

| Topic | Decision | Reason |
|---|---|---|
| Language | C# on .NET 10 | Direct access to Windows features, no game engine |
| Drawing | Body made of circles and tapered limbs, rotated in 3D, painted flat | No 3D models or sprite sheets; any angle, colour or size |
| Window | Small, transparent, always on top, clicks pass through | Never blocks the apps underneath |
| Click point | Replace the arrow with a dot cursor using `SetSystemCursor` | Windows draws the dot itself, so aiming has no added lag |
| Text and resize cursors | Leave as normal | Typing and resizing stay precise |
| Clicks | Raw Input; the mouse, and key presses only while "Type along with me" is on | No global hook |
| Settings | Tray icon and a JSON file | Simple |

### Prototype result (this PC, 74 Hz monitor)

- 75 fps for 4 seconds, every window update succeeded
- 1.9 ms typical per frame, 2.8 ms at the 99th percentile (budget: 13.5 ms)
- 40 MB RAM, 16% of one CPU core while constantly animating, before optimisation

These were the throwaway prototype's numbers. Phase 1 results are below. Raw Input is only needed from phase 2.

## Phases

### 1. Usable cat (built)
- Transparent click-through window, tray icon with Pause and Quit
- Dot cursor, with a watchdog that restores the arrow
- Follow, turn, walk, run, sit

![Poses](phase1-poses.png)

Measured on this PC: 74.8 fps in constant motion using 6-9% of one core; 0.4% of one core at rest; about 45 MB RAM plus a small watchdog process. The arrow came back after pause, quit and a forced kill.

Still to check by hand: an hour of normal work, a second monitor, display scaling above 100%, fullscreen games.

### 2. Reactions and new design (built)

Design: **A, Bakpao** (chubby kitten) in **grey tabby**, with a quiet face: two wide round eyes, no nose or mouth. Two other designs and three other coats are ready in `CatStyle.cs`; see `cat-designs.png` and `cat-coats.png`. Switch them from the tray menu.

![Reactions](phase2-reactions.png)

| Trigger | Reaction |
|---|---|
| Left or right click | Swat with one paw or the other; the paw stays down while you hold |
| Middle click | Hop; held: runs on a treadmill (since 1.3.0) |
| Back / forward button | Tumbles to the left / right (since 1.4.0) |
| Drag (hold left and move) | Crouch with both paws on the pointer |
| Scroll | Curl into a ball and roll, in the scroll direction |
| Volume or mute change | "Meong!" bubble |
| Shake gently | Closed happy eyes and hearts |
| Shake hard | Falls over with stars, then gets up |
| Windows busy cursor | Small spinner above the head |
| Sitting undisturbed for 20 s | Curls up and naps; wakes on movement, click or scroll |

**CPU use** (12-thread CPU, 75 fps, measured after the first few seconds)

| | Before | Now |
|---|---|---|
| Moving constantly | 11-18% of one core | 2.7% of one core = 0.22% of the CPU |
| Sitting | about 1.4% of one core | 0.5% of one core = 0.04% of the CPU |
| Napping | 1-1.9% of one core | 0.8% of one core = 0.07% of the CPU |

This comes from a dedicated renderer (`Canvas.cs`, 0.08 ms per frame) and from collecting mouse events once per frame. Startup takes a little more for a few seconds while .NET compiles the program.

It also blinks and flicks its tail. Shaking is ignored while a button is held, so selecting text or drawing does not set it off.

Mouse events come from Raw Input, and nothing is blocked or delayed. The keyboard is only listened to while **Type along with me** is on (since 1.2.0, see phase 4).

Checked by simulation: every reaction triggers, blends without jumps, and fits its window. Checked on the desktop: click and scroll events, click-through, pause, quit, forced kill, CPU.
Not checked on the desktop: volume, busy cursor, shaking and dragging by hand.

### 3. Settings (built)

![Tray menu](phase3-menu.png)

- Right-click the tray icon: design (4), coat (4), size (4), sounds (off, soft, normal; off by default)
- Hide in fullscreen apps, on by default: the cat leaves and the normal arrow returns while a game, video or slideshow fills the screen
- Start with Windows, off by default: adds one entry to the current user's startup list
- Choices are saved in `bin/oyen-settings.json`; a missing or damaged file falls back to the defaults
- Sounds are calculated by the program (`Sound.cs`), so there is nothing to license: tap, meow, purr, dizzy

Checked by simulation: every menu entry, saving and loading, damaged files, the startup entry (under a test name), one sound per event.
Checked on the desktop: changing design, coat and size while running, settings after a restart, fullscreen hiding, and all earlier checks again.
Not checked: how the sounds sound to a person, a second monitor, scaling above 100%, exclusive-fullscreen games, an actual Windows restart.

If the program folder is moved, switch Start with Windows on again.

### 4. Extras and installer (built)

![Animals](animals.png)

- **Four animals** on the same skeleton: Rubah (fox), Kelinci (rabbit), Guguk (puppy), Kancil (mouse-deer), each with its own coats, word and call
- **Yarn ball**, from the tray menu: grab and throw it with the mouse; it bounces off the screen edges. When the pointer rests, the pet plays with it until the pointer moves again; by default for as long as that takes. **Yarn play time** in the tray menu can limit a game to 30 seconds, 1, 5 or 15 minutes; then the pet returns to the pointer and may nap, and moving the pointer allows a new game (since 1.0.5). **Yarn starts after** sets how long the pointer must rest first: 1 to 30 seconds or 1 minute, 3 seconds by default (since 1.1.1)
- **Installer**: `dist/OyenSetup.exe`, 33 MB, one file. Installs for the current user without administrator rights and includes the .NET runtime, so nothing else is needed. Uninstall from Windows' list of installed apps

To rebuild the installer, run `Oyen/installer/package.ps1` (about 50 seconds). It needs Inno Setup 6, but not a working `dotnet build`. The .NET runtime comes from `dist/runtime`, a copy checked against Microsoft's signatures; keep that folder.

Checked: every design and coat, play behaviour and throws by simulation; grabbing area, install, run on the bundled runtime, and uninstall on this PC.
Not checked: another PC, a PC without .NET.

Version 1.0.1 fixes 1.0.0, which exited at once when started from its own folder (by the installer, the Start menu or a double-click) because `Oyen.deps.json` was missing. `tests/install.ps1` now starts it each of those ways, using a trial installer from `package.ps1 -Trial`.

Version 1.0.2 makes the yarn draggable in practice: a larger ball, a grab area of at least 22 px around its middle, no kicking it away while the pointer approaches, and the ball follows the drag until released. `tests/drag.ps1` checks this with a real mouse drag.

Version 1.0.3 attaches the carried ball to the paw tips instead of the pointer, with the arms stretched out onto it (`yarn-carry.png`).

Version 1.3.0 changes the middle button; the hands-up pose is gone. A quick click is a hop: the pet crouches when the button goes down, jumps with its paws in the air and lands with a squash, 0.6 seconds in all. Holding the button for a quarter of a second brings out a treadmill, and the pet runs on the spot, faster the further the pointer is from where the button went down (which is how fast a page scrolls by itself). On the treadmill it is seen from the side, looking left if the pointer went left. Apps where autoscroll starts with a click cannot be told apart from a plain click: there the pet hops. Pictures: `middle-mockup.png` and `middle-mockup.gif`.

Version 1.4.0 gives the back and forward buttons of a mouse a reaction. Back is a tumble to the left and forward one to the right, as the arrows of a browser point, whichever way the pet faces. It curls up, rolls once about one body width to the side with a soft swish, and slides back to the pointer, 0.7 seconds in all. Quick clicks keep it curled and rolling until the last one. Pictures: `roll-mockup.png` and `roll-mockup.gif`.

Version 1.5.0 adds **Typing sound**: Paw tap (as before, and the default), Membrane, Mechanical and Super clicky. Like every sound they are calculated, not recorded: a membrane key is a dull thump, a mechanical key a clack when the stem hits the bottom and a lighter one when it comes back up, and a click switch adds a thin metal snap before each of the two. Every keyboard has five slightly different keys and never plays the same one twice in a row. A new key cuts off the one before it, but never a meow. Choosing a keyboard in the menu plays five presses of it.

Version 1.9.0 is the first step towards 2.0: a paused or hidden cat uses no processor time at all. Before, a timer still looked ten times a second for volume changes, signals and fullscreen apps (31 ms of processor time in 30 seconds). Now that timer stops, and the program sleeps until Windows reports something: a click on the tray icon, a signal from `--pause`, `--quit` or `--set`, another window coming to the front, or an app leaving fullscreen. Only then does it look for three seconds whether it may come back. Measured on the installed copy: 0 ms in 30 seconds. One thing changed with it: with a fullscreen app on one screen, moving the pointer to another screen no longer brings the cat back by itself; clicking a window there does.

Version 1.9.2 is the second step: the cat house. The tray menu has **Cat house** with three places: *Follows the pointer*, *In its house* and *In the carrier*; the choice is kept, so a cat that was at home goes back there after a restart. Going home, the cat jumps into a portal on the desktop (`CatBrain.Leave`), the normal arrow returns, and the cat comes up out of a portal in the house (`ArriveByPortal`); closing the house sends it back to the pointer the same way. The house (`House.cs`) is a normal window: resize it, maximise it, or press F11 for the whole screen. The room is laid out by `RoomPlan`: furniture grows with the height of the window and a wider window has more floor. `HomeLife` moves an imaginary pointer about the floor at walking pace, and the cat follows it as it follows the real one, so it walks, sits, naps, and now and then hops or rolls. The carrier is a small picture that stays on top: drag it, double-click it for the house, right-click it for a menu; its place is kept. Pause freezes both; a fullscreen app hides the carrier. The furniture is decoration for now; activities, petting and feeding are the next steps.

Version 1.9.3 is the third step: the cat uses its furniture. `HomeLife` is now a small script that picks what to do next: stroll (with a hop or a roll now and then), rest where it is, nap in its bed, play with the ball of yarn that lies in the room, climb the cat tree in two jumps and sit on top, or jump onto the window sill and look out with its back to the room. On the floor it still follows the imaginary pointer; on furniture it is put down in place (`CatBrain.Place`, `HomeSide`) and a jump is drawn by the house itself. Places are kept as positions in the room, so resizing the window moves the cat with its furniture. In a simulated hour it does each of the six things at least five times. Feeding and petting are the last step.

Version 2.0.0 is the fourth step: looking after the cat. Over the cat the pointer becomes a hand; stroking it (or a click) makes it purr and stay where it is until a moment after the last stroke, and does not wake it. Passing over it is not enough. The kibble jar stands on the shelf, or on a small one under the window when the room is narrow. Click it and a scoop hangs under the hand; click the bowl to drop it (dragging works too, and beside the bowl the kibble goes back into the jar). Food in the bowl calls the cat away from anything it is doing; it eats a scoop in six seconds. Five scoops make a meal, then the jar shuts for two to three hours, picked at random. The rules are in `Feeding.cs` and the numbers in the settings file (`Scoops`, `Bowl`, `FullUntil`), so a restart changes nothing. An unfed cat is never sad. The self-tests now run in parts at the same time: `tests/selftest.ps1`. Picture: `house-step4.png`.

Version 2.1.0 adds two typing sounds cut from real recordings, **Real mechanical 1** and **2**, with seven different presses each. `sounds/cut.py` holds the cutting points; it starts each press right at its first click, fades out before the next one, removes rumble and evens out the loudness. The cuts are 44100 Hz and built into `Oyen.dll`.

Version 2.2.0: when an app goes fullscreen the cat first jumps into a portal, and only when it is gone does the normal arrow return; when the app is gone the cat comes back up out of a portal. If the jump cannot be shown (a game may have the screen to itself) the cat hides after two seconds anyway. Pausing still hides it at once. `Whereabouts.cs` now decides about hiding, pausing and going home together, without any Windows calls, so the self-test can try every order of events. That also fixed a cat that stayed out for good when it was paused on its way home.

Version 1.2.3 changes the volume meow. Every change of the volume gets its own meow, so the volume keys can be pressed again and again; the volume is looked at ten times a second. A change while the main mouse button is down is a slider being dragged: that gets one meow, and the bubble stays and follows the level until the button is let go. The call is spelled as loud as the volume (`CatPainter.Shout`): each letter is an equal share and becomes a capital once the volume has reached it, so meow! Meow! MEow! MEOw! MEOW! at 0, 25, 50, 75 and 100%; muted counts as 0. Cats now say "Meow!" instead of "Meong!". Picture: `meow-volume.png`.

Versions 1.2.1 and 1.2.2 fix layering. Before, every body part was painted whole, in an order guessed again for each frame, so legs, tail pieces and tail tips could jump in front of the body from one frame to the next, and patches were flat stickers that shrank and vanished when the pet turned. Now `Canvas.cs` paints the solid parts on a layer that knows the depth of every pixel (`Solid`), so a part is hidden exactly where another is in front, and borders between parts that run through each other are smooth. Markings (`Patch`) are part of the surface: they turn with the body and bend round its edge. Eyes and other face marks (`Mark`, `Line`) are hidden by whatever is in front of them. The white chest piece of fluffy and tuxedo pets, which never showed, is gone. The pet and the yarn keep their order while they stand side by side, and the two-second "stay on top" refresh raises only the one in front and puts the other right behind it (since 1.2.2; in 1.2.1 that refresh could leave the pet in front of yarn that was lower on the screen). Check on the desktop: `tests/layers.ps1`. Check: `Oyen.exe --layers <folder>` turns six designs slowly and reports the largest change between two steps.

Version 1.2.0 adds **Type along with me**, off by default. From the second key press in a row the pet pulls out a keyboard and taps along, one paw tap and one click sound per key. It puts the keyboard away 2 seconds after the last key, or when the pointer moves. Typing also calls it back from the yarn. Privacy rule: the behaviour code only learns that *a* key was pressed. `Win32.cs` keeps the code of the key being held, to ignore Windows repeating it, and that is never logged, saved or sent. The keys that light up are random. The yarn settings have their own menu section. Pictures: `typing-mockup.png` and `typing-mockup.gif`.

Version 1.1.0 adds the yarn portal: after a game the pet travels back to the pointer through it. See `PORTAL-PLAN.md`.

The installer is not digitally signed, so Windows SmartScreen will warn people who download it.

## Risks

| Risk | Handling |
|---|---|
| App crashes and leaves the dot cursor behind | Small watchdog process restores cursors with `SPI_SETCURSORS`; the app also restores at startup |
| Restored cursor has the wrong size | Reload the user's scheme instead of copying cursors; test at larger cursor sizes |
| Some apps and games draw their own cursor | Expected; auto-hide the cat there |
| Exclusive fullscreen games hide the overlay | Expected; pause |
| Anti-cheat dislikes overlays | Quit it before competitive games; never inject into other programs |

## Before phase 1

The .NET SDK 10.0.300 on this PC is damaged: `Microsoft.Build.dll` is missing, so `dotnet build` fails. Visual Studio 2026's command-line C# compiler also fails (`System.Memory.dll` missing).

- **Proper fix:** repair the .NET 10 SDK from Settings > Apps > Installed apps, or reinstall it.
- **Meanwhile:** the SDK's inner compiler still works. The prototype was built that way, so phase 1 is not blocked. Single-file `.exe` packaging does need the repair.

## Project layout

```
Oyen/
  build.ps1            builds bin/Oyen.exe
  src/CatBrain.cs      movement and behaviour (no Windows calls)
  src/CatPainter.cs    skeleton, poses, drawing
  src/Canvas.cs        fast drawing of capsules and ellipses
  src/CatStyle.cs      designs and coats
  src/Settings.cs      saved choices, start with Windows
  src/TrayMenu.cs      right-click menu
  src/Sound.cs         calculated sounds
  src/Portal.cs        yarn portal: opening, closing and drawing
  src/Yarn.cs          yarn ball: movement and drawing
  src/Volume.cs        notices volume changes
  src/Overlay.cs       transparent window and animation loop
  src/Win32.cs         Windows functions, cursor swap and restore
  src/Program.cs       startup, tray, watchdog
  src/SelfTest.cs      movement and drawing checks
  installer/           packaging script and installer definition
  tests/install.ps1    installs, runs and uninstalls a trial copy
  tests/typing.ps1     typing along on the desktop, and its CPU use
  tests/drag.ps1       drags and throws the yarn with the real mouse
  tests/live.ps1       desktop test: cursor, click-through, pause, quit, forced kill, CPU
```
