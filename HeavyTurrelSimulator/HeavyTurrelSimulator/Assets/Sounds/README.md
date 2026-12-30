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

Optional action sounds are listed below. Missing shell, propellant, traverse and fire clips leave the panel button audible on its own. Other missing actions use Windows development cues.

- `marker.wav`
- `construction.wav`
- `shell-load.wav`
- `propellant-load.wav`
- `turret-traverse.wav`
- `cannon-fire.wav`
- `he-impact.wav`
- `star-impact.wav`
- `error.wav`

WAV is recommended for short effects. `WpfSoundService` also uses `MediaPlayer`, so supported Windows media formats can be mapped later without coupling gameplay code to the audio implementation.
