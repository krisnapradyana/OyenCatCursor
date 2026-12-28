# Portal animation

When a yarn game ends, the pet drops through a portal and pops out of another one beside the pointer. Status: built in version 1.1.0 with look A (yarn) at 0.9 s. Checked by simulation for all designs, at 30 to 240 frames per second, with nine kinds of interruption at 70 moments each. Not yet checked on the desktop; `tests/drag.ps1 -Portal` does that.

![All designs](portal-all-designs.png)

![Animation sheet](portal-sheet.png)

## When it plays

| What happens | Animation |
|---|---|
| The pointer moves during a game | Quick version, as on the sheet: 0.9 s |
| Play time runs out | Relaxed version: a stretch first, then the same steps 1.5 times slower, ending in a sit |
| The pointer is already close (under 4 body lengths) | No portal; it just walks over |
| The yarn is grabbed, or a drag starts | No portal, or the current one is cut short; the paws must be on the yarn at once |
| Paused, hidden by a fullscreen app, or yarn put away | Cancelled cleanly |

The yarn stays where it is. The real pointer is never delayed, only the pet.

## Where the second portal opens

- On the pet's usual resting side of the pointer, about 1.5 body lengths away, and always fully on the screen.
- It follows the pointer until it starts to open, then stays put. If the pointer has moved on when the pet lands, the pet runs after it as normal.
- It also works from one monitor to another.

## Clicks during the trip

A click is remembered, and the pet swats as soon as it has landed. Scroll, volume and shaking are ignored until then. The click itself always reaches the app underneath at once.

## How it will be built

| Part | Work |
|---|---|
| `CatBrain.cs` | A `Trip` with its own clock: leaving, away, arriving. It decides position, height above the ground, squash and how open each portal is |
| `CatPainter.cs` | Height above the ground, squash and stretch, and hiding what is below the portal's front rim. The shadow stays on the ground |
| New `Portal.cs` | Draws the portal: rim, inside, opening, closing, sparks |
| `Canvas.cs` | Cutting along the rim, still with the fast renderer |
| `Overlay.cs` | Two click-through windows under the pet, so the first portal can close while the second one opens |
| `Sound.cs` | A soft falling "whoop" in and a rising "pop" out, following the Sounds setting |
| Tray menu | "Portal travel" on or off, on by default |

Most poses already exist (paws up, sit, run). New ones: a short look at the pointer, and a stretch for the relaxed version.

## Order of work

1. Trip timing and position, tested without drawing
2. Portal drawing and the cut along the rim, for all eight designs
3. Second window, sounds, setting
4. Desktop test and installer 1.1.0

## Done when

- All eight designs go in and out without the body showing below the rim
- No joint jumps between frames, except while the pet is out of sight
- Moving, clicking or grabbing the yarn at any moment of the trip never leaves the pet stuck or invisible
- CPU stays under 1% of the whole CPU
- The normal arrow still comes back after quitting or a forced kill in the middle of a trip

## Later, optionally

Also use the portal when the pointer jumps very far, such as to another monitor.
