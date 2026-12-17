# Symbiote Cursor

A Windows cursor that shapeshifts on command. Press **Alt+C** and black ooze swallows the arrow. Each press after that morphs it into another form: an eyed creature, a three-talon claw, a many-legged crawler, then a serrated blade, and finally back to your normal arrow. Each form stays until the next press, and it keeps writhing while it waits.

The forms are original designs, drawn entirely in code.

![The four forms: creature, claw, crawler, blade](docs/forms.png)

The full Alt+C cycle, one row per press:

![Every frame of the cycle](docs/cycle.png)

## Install

Needs Windows 10 or 11. Uses only the PowerShell and .NET Framework that ship with Windows.

```powershell
git clone https://github.com/T78564747/venom-cursor
cd venom-cursor
powershell -ExecutionPolicy Bypass -File .\install.ps1
```

The install script:

- copies the files to `%LOCALAPPDATA%\SymbioteCursor`
- draws the cursors
- adds a **Symbiote Cursor** shortcut to your Startup folder, so it runs at sign-in
- starts it right away

## Use

| Keys | What happens |
| --- | --- |
| Alt+C | Morph into the next form (0.8 s), then stay in it: arrow → creature → claw → crawler → blade → arrow |
| Alt+Shift+C | Melt straight back into your normal arrow from any form |
| Tray icon, right-click | **Next shape**, **Back to arrow**, or **Exit** |

- Pressing the keys while a morph is still playing does nothing, so holding them won't make it flicker.
- Ctrl+Alt+C and Win+Alt+C are ignored.
- The arrow, the text I-beam and the hand pointer all change.
- The cursor's tip never moves, so your clicks still land where you point.
- Hover over the tray icon to see which form you're in.

## Uninstall

```powershell
powershell -ExecutionPolicy Bypass -File "$env:LOCALAPPDATA\SymbioteCursor\uninstall.ps1"
```

This stops the listener, puts your normal cursors back, and removes the Startup shortcut and the install folder.

## How it works

### 1. Drawing the cursors (`src/SymbioteGen.cs`, run by `build.ps1`)

Every frame is drawn in code with System.Drawing on a 64×64 canvas. Windows scales the cursor to your cursor-size setting.

1. **Every form is one outline of 200 points.** Each outline starts at the cursor tip and runs down the left side first. So point *k* on any form matches point *k* on any other, and morphing is a straight blend between them.
   - The **arrow** is the classic arrow shape.
   - The **creature** is a teardrop head.
   - The **claw** is a hand-drawn polygon of three talons.
   - The **crawler** is a round body with seven pointed legs. Its front leg reaches the tip.
   - The **blade** has a smooth edge and a serrated edge.
2. **Tendrils.** Each point is pushed outward along its normal by a mix of wobbling spikes, and five free strands curl out from the body. All of this is held back near the tip, so the hotspot stays still. The tendrils surge in the middle of every morph.
3. **Ooze.** Leaving the arrow, the fill turns from white to black as a growing circle of ooze covers it. Returning to the arrow, the ooze is the last thing to go.
4. **Eyes and veins.** Each form has its own glowing green details: three slit eyes, one eye with veins up the talons, a cluster of four eyes, or a pulsing vein. The old form's details fade out and the new form's fade in as it settles.
5. **Seamless loops.** Morphs start and end at the same animation phase where the idle loop starts. Each idle loop swings that phase back and forth on a sine wave, so there's never a jump.

The build writes animated cursors as RIFF `ACON` files whose frames are 32-bit cursors with alpha:

| Files | Frames | Use |
| --- | --- | --- |
| `trans-<from>-<to>.ani` | 16 × 50 ms | one form morphing into the next, or any form back to the arrow |
| `idle-<form>.ani` | 24 × 83 ms, looping | a form holding its shape |

### 2. Listening for the keys (`src/SymbioteCursor.cs`, run by `run.ps1`)

- A low-level keyboard hook (`WH_KEYBOARD_LL`) watches for `WM_SYSKEYDOWN` of C with the Alt flag set, and checks Shift to choose between "next" and "back to arrow". Every key is passed on untouched, and nothing is logged or stored.
- `SetSystemCursor` plays the right `trans-*.ani`. After 0.8 s, a timer swaps in the new form's `idle-*.ani`.
- Going back to the arrow calls `SystemParametersInfo(SPI_SETCURSORS)`, which reloads whatever cursor scheme you had. The swap isn't saved, so a restart also brings your normal cursor back.
- A named mutex keeps it to one copy at a time.

### Why PowerShell and not an .exe

The code is compiled in memory by `Add-Type` each time it starts, instead of being shipped as an .exe. Smart App Control and similar app-control policies block unsigned executables, but this runs through the PowerShell that ships with Windows.

## Customizing

- **Add or reorder forms:** add a `Form` in `BuildForms()` in `src/SymbioteGen.cs`. Its outline must start at the tip (3, 3) and go down the left side first. Then list it in `Cycle` there and in `Forms` in `src/SymbioteCursor.cs`, in the same order.
- **Different keys:** change `VK_C`, and the Alt and Shift checks, in `Hook()` in `src/SymbioteCursor.cs`.
- **Different colours:** `Glow` is the eye and vein colour. The body colours are `black` and `white` in `Render()`.
- **Speed:** `RateJiffies` sets the frame time in 1/60 s units. Keep `MorphMs` in the listener equal to 16 frames × that time.

After any change, run `.\install.ps1` again to rebuild and restart.

## License

[MIT](LICENSE)
