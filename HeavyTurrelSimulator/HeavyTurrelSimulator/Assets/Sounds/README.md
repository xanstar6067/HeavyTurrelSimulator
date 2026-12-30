# Sound asset slots

The interior uses four mono 48 kHz PCM clips edited from original Sound recordings. `nest-engine.wav` (11 s) and `nest-vent.wav` (9 s) overlap their own next copy by 1.5 s. Preserve the equal-power fades at both ends when replacing these files. The two loops run independently of weapon actions.

`nest-hull-a.wav` and `nest-hull-b.wav` play at varying volume and stereo balance. The first creak comes after 6–13 seconds and subsequent creaks are spaced 14–33 seconds apart. The main sound switch stops all layers.

The teleprinter uses two alternating hammer strikes (48 ms each) and a carriage return (220 ms).
These mono 48 kHz PCM clips were edited from original Sound foley. Missing clips stay silent.

- `teleprinter-strike-a.wav`
- `teleprinter-strike-b.wav`
- `teleprinter-return.wav`

The gun panel uses four mono 48 kHz PCM clips edited from original Sound foley. The drum ratchet slows down over the 440 ms reel animation. Repeated changes restart the clip.

- `panel-toggle-on.wav` (STAR)
- `panel-toggle-off.wav` (HE)
- `panel-button.wav`
- `panel-drums.wav`

Gun mechanisms use mono 48 kHz PCM edited from original Sound effects. Action clips start after validation. Each load and shot has its own player so the two guns can overlap. Missing gun clips stay silent.

- `shell-load.wav` — rammer and breech, with the lock timed to the 650 ms loading cycle.
- `propellant-load.wav` — one block per 350 ms feed cycle.
- `turret-traverse.wav` — shared drive, long enough for the maximum three-second motion.
- `turret-brake.wav` — replaces the drive when the last aiming gun stops.
- `cannon-fire.wav` — blast, recoil and hull reverberation.

Impact sounds are mono 48 kHz PCM edited from original Sound effects. The listener is the gun marker, falling back to the projectile origin. Damage and photos are immediate. Sound arrives 130 ms per km later (compressed game time), with volume falling continuously as distance increases. Each band has progressively softer highs and more reflected sound.

| Range | High explosive | Illumination |
| --- | --- | --- |
| Under 5 km | `he-impact.wav` | `star-impact.wav` |
| 5 to under 12 km | `he-impact-mid.wav` | `star-impact-mid.wav` |
| 12 km and beyond | `he-impact-far.wav` | `star-impact-far.wav` |

Map tools use mono 48 kHz PCM edited from original Sound foley. Missing clips stay silent.

- `map-paper-a.wav` and `map-paper-b.wav` alternate when dragging, zooming or fitting the sheet. Rustles are spaced at least 450 ms apart.
- `map-mark.wav` accompanies a marker. `map-pencil.wav` touches down at the start of a line and `map-line.wav` plays when the firing line or azimuth is committed.
- `map-pin.wav` plants the compass point and `map-circle.wav` draws the circle. Cancelling a draft skips the final stroke.

The optional `error.wav` falls back to the Windows error sound.

WAV is recommended for short effects. `WpfSoundService` also uses `MediaPlayer`, so supported Windows media formats can be mapped later without coupling gameplay code to the audio implementation.
