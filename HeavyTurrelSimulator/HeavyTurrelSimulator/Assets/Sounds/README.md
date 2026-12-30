# Sound asset slots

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

Optional effects below fall back to Windows development cues.

- `marker.wav`
- `construction.wav`
- `he-impact.wav`
- `star-impact.wav`
- `error.wav`

WAV is recommended for short effects. `WpfSoundService` also uses `MediaPlayer`, so supported Windows media formats can be mapped later without coupling gameplay code to the audio implementation.
