# SceneForCodex environmental audio

Run **Debt Hunt → Scene Builders → Build Visual Prototype**. The builder owns one audio manager under `VisualPrototype_World/Boreal_Generated`, one cabin zone and three spatial emitters. It reuses the listener on the active player or review camera. Rebuilding vegetation also regenerates the audio bindings. No audio component is added per tree.

## Listening and tuning

- `Assets/Audio/Field/Environment.mixer` exposes MasterVolume, AmbienceVolume, SFXVolume, PlayerVolume and MusicVolume in dB. Call `AudioManager.SetVolume(bus, linear)` with 0–1 from a future settings UI. Music is reserved. For a networked scene call `Bind` with the local controller and its listener. The demo expects the existing offline player and no additional GameAudioLibrary footstep playback.
- FootstepController listens to NoiseSystem for walking, sprinting, crouching, jumping and landing. It uses the controller's cadence, horizontal travel, a ground ray, cached terrain weights and a grid of pebble clusters. Trail and mud use Dirt. Forest cover uses Grass or Dirt according to layer weights. Walk on rock colliders for Stone or the porch and cabin floor for Wood. Each surface profile has six clips, random gain and pitch, and no immediate clip repeat.
- Two continuous beds and three reusable positional voices provide changing wind, canopy, birds, creaking and distant calls. The cabin's oriented AudioZone blends the exterior levels, low-pass cutoff and short footstep reverb across the doorway. The two foliage shaders share a slow gust envelope.
- In Play Mode toggle **Running** on SpatialAudioEmitter, or call `SetRunning(bool)`. FieldGenerator starts on in this static demonstration. Assigning a real BaseGenerator makes IsRunning authoritative. The stove also requires the active Firebox light. The unlit FireRing starts silent. Doors remain static. These are sound switches only.
- The scene was saved after builder validation. Listening, balance and movement checks are left to the user.

## Sources

The following imported recordings are [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/). The project stores edited mono PCM at 32 kHz. Processing included level adjustment, filtering, timing, crossfades and layering.

| Files in Assets/Audio/Field | Origin and edits |
| --- | --- |
| Grass0–5, Stone0–5, Dirt0–5, Wood0–5 | Fantozzi, edited by qubodup, [Fantozzi's Footsteps](https://opengameart.org/content/fantozzis-footsteps-grasssand-stone), FLAC Sand and Stone variants from Fantozzi-footsteps.7z. Dirt0–5 are Sand and low-passed Stone steps, slowed down, with a synthesised thud and litter. Wood0–5 are synthesised knocks on a board with a quiet Stone step under them. |
| Gravel0–5 | Ali_6868, [Gravel Footsteps](https://freesound.org/people/Ali_6868/packs/21608/), from [footsteps_0.zip](https://opengameart.org/content/footsteps-on-different-surfaces). Only footsteps/gravel/0.ogg through 5.ogg, individually covered by footsteps/gravel/license.txt under CC0, layered with Fantozzi Stone. Other folders in that compilation have different licenses and are excluded. |
| Bird1, 2, 4, 6–10 | pauliuw, [Forest bird sounds](https://opengameart.org/content/forest-bird-sounds), numbered WAVs in forest_birds.7z, filtered and denoised. |
| Canopy, Distant | TinyWorlds, [Forest Ambience](https://opengameart.org/content/forest-ambience), Forest_Ambience.mp3, full loop and excerpt. |
| Bough | Department64, edited by AntumDeluge, [Tree Creaking](https://opengameart.org/content/tree-creaking), tree_creak_0.ogg. |
| Hearth | pagdev, [Fireplace Sound loop](https://opengameart.org/content/fireplace-sound-loop), fire.wav. |
| Embers | AntumDeluge, [Fire Crackling](https://opengameart.org/content/fire-crackling), fire-1_0.ogg. |

Everything else is made for this project by synthesis, without recordings: Breeze (28 s, seven noise bands with gusts of their own), SFX_Generator_Hum for the motor, and the other files in Assets/Audio/SFX and Assets/Audio/Music. Only SFX_Step_Ground, SFX_Step_Wood and SFX_Werewolf_Step contain steps from the table above. The CC0 declaration above applies only to the external recordings.
