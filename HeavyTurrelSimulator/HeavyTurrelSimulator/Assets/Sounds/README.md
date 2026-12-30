# Sound asset slots

The teleprinter uses two alternating hammer strikes (48 ms each) and a carriage return (220 ms).
These mono 48 kHz PCM clips were edited from original Sound foley. Missing clips stay silent.

- `teleprinter-strike-a.wav`
- `teleprinter-strike-b.wav`
- `teleprinter-return.wav`

The sound system looks for the following files at runtime and falls back to Windows development cues when they are absent:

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
