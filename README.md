# Symbiote Cursor

A Windows cursor that shapeshifts on command. Press **Alt+C**: black ooze swallows the arrow, tendrils burst out, and it settles into a goo creature with three glowing green eyes that keeps writhing. Press **Alt+C** again and it melts back into your normal arrow.

The creature is an original design, drawn entirely in code.

![All 32 frames of the transformation](docs/frames.png)

The creature stays put, but it keeps moving:

![Idle loop](docs/idle.png)

## Install

Needs Windows 10 or 11. Uses only the PowerShell and .NET Framework that ship with Windows.

```powershell
git clone <this repo>
cd symbiote-cursor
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
| Alt+C | The arrow turns into the creature (0.8 s), then stays that way |
| Alt+C again | The creature melts back into your normal arrow (0.8 s) |
| Tray icon, right-click | **Transform / change back**, or **Exit** |

- Pressing Alt+C while a change is still playing does nothing, so holding the keys won't make it flicker.
- Ctrl+Alt+C and Win+Alt+C are ignored.
- The arrow, the text I-beam and the hand pointer all transform.
- The cursor's tip never moves, so your clicks still land where you point.

## Uninstall

```powershell
powershell -ExecutionPolicy Bypass -File "$env:LOCALAPPDATA\SymbioteCursor\uninstall.ps1"
```

This stops the listener, puts your normal cursors back, and removes the Startup shortcut and the install folder.

## How it works

### 1. Drawing the cursors (`src/SymbioteGen.cs`, run by `build.ps1`)

Every frame is drawn in code with System.Drawing on a 64×64 canvas. Windows scales the cursor to your cursor-size setting.

1. **Two outlines, one point count.** The arrow and the creature's teardrop head are each resampled to 200 points by arc length. Both start at the tip, so point *k* on one matches point *k* on the other. Morphing is a straight blend between them.
2. **Tendrils.** Each point is pushed outward along its normal by a mix of wobbling spikes. Five free strands curl out from the body. All of this is held back near the tip, so the hotspot stays still.
3. **Ooze.** The fill starts white. Black spreads in from a growing circle, and the outline flips from black to white as the ooze covers it.
4. **Eyes.** Three glowing green slits, a halo, and a dark pupil open as the creature settles.
5. **Timeline.** Smoothstep curves drive the morph, the ooze, the tendrils and the eyes, all from one value *t* between 0 and 1.

The build writes four animated cursors. Each is a RIFF `ACON` file whose frames are 32-bit cursors with alpha.

| File | Frames | Use |
| --- | --- | --- |
| `symbiote-in.ani` | 16 × 50 ms | arrow to creature |
| `symbiote-idle.ani` | 24 × 83 ms, looping | creature idling |
| `symbiote-out.ani` | 16 × 50 ms | creature back to arrow |
| `symbiote-morph.ani` | 32 × 50 ms | the full round trip in one go (not used by the listener) |

The idle loop swings the animation phase back and forth on a sine wave, so the last frame flows into the first with no jump.

### 2. Listening for Alt+C (`src/SymbioteCursor.cs`, run by `run.ps1`)

- A low-level keyboard hook (`WH_KEYBOARD_LL`) watches for `WM_SYSKEYDOWN` of C with the Alt flag set. Every key is passed on untouched, and nothing is logged or stored.
- `SetSystemCursor` swaps in the `.ani` files. A timer moves through *normal → morphing in → creature → morphing out → normal*.
- Changing back calls `SystemParametersInfo(SPI_SETCURSORS)`, which reloads whatever cursor scheme you had. The swap isn't saved, so a restart also brings your normal cursor back.
- A named mutex keeps it to one copy at a time.

### Why PowerShell and not an .exe

The code is compiled in memory by `Add-Type` each time it starts, instead of being shipped as an .exe. Smart App Control and similar app-control policies block unsigned executables, but this runs through the PowerShell that ships with Windows.

## Customizing

- **Different key:** change `VK_C` (and the Alt check) in `Hook()` in `src/SymbioteCursor.cs`.
- **Different look:** edit `SymbioteGen.cs`. Eye colour is `glow`, body colour is `black`, and the tendrils are set in `Spikes` and `Strands`. Then run `.\build.ps1` and restart the listener from the tray.
- **Speed:** `RateJiffies` sets the frame time in 1/60 s units. Keep `MorphMs` in the listener equal to 16 frames × that time.

## License

[MIT](LICENSE)
