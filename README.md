# Skyborne

A standalone Meta Quest game built with Unity and OpenXR. You arrive as a detective in a cliffside town where a thousand shearwaters circle three singing stars.

![The opening drive into town](Docs/drive-opening.png)

[Download Skyborne.apk for Quest](https://github.com/pishty1/skyborne/releases/latest/download/Skyborne.apk) · [Installation instructions and checksum](https://github.com/pishty1/skyborne/releases/latest) · [Run in Unity or build for Quest](#run-or-rebuild)

## The road into town

Martin Bell, forty-six, has been missing for a week. “Start from the beginning.” A steam train crosses the arches above the birches. Follow two shearwaters down through the pines as the detective's car passes under the old railway viaduct. The view dips towards the roof and settles behind the wheel. Martin is the detective's fifth missing person this year. The other four all came home. The detective has booked two nights at the Mile End Hotel. At first light he pulls up outside. The opening ends at reception with an offer of tea.

The full drive takes about 38 seconds. The descent takes 14 seconds, with a short blink at the roof. On Quest the horizon stays level, so look slightly down to follow the car. Once seated, look right for the rangefinder, district map, ferry ticket and Martin's case file. Lean between the headrests to see the overnight case and felt hat. You can pull in early at any point.

Use either trigger to advance, and A or X to cycle through questions and responses. In the editor, use Enter or left-click to advance and Space to cycle. Tap B, Y or H to hide or show subtitles and interaction prompts. The interview subtitles fade with the voices. The check-in prompt appears as the car stops. After the welcome, press the trigger to replay. A or X selects the optional older quay scene, then the trigger confirms. Hold the same control for one second to skip the arrival, or to replay it from Spindle Quay during free play.

The exterior uses [Hotel Building](https://poly.pizza/m/3sW0YXrpkTP) by Angelo Merkelkerp under [CC BY 3.0](https://creativecommons.org/licenses/by/3.0/), adapted with new scale, palette, signs and lighting. See the [hotel export notes](ArtSource/Arrival/Hotel/README.md).

For environment work, choose **Skyborne → Open Arrival Set** in Unity. The [art workflow](ArtSource/Arrival/README.md) covers the Blender sources, editable staging, game exports and camera reviews. The [railway and woodland source notes](ArtSource/Arrival/Quaternius/README.md) list the CC0 assets and export steps. Run `python3 Tools/Arrival/train_sound.py` to recreate the whistle and wheel sounds.

## Morning at the baker's window

From the open window in Oven Row, you can hear the flock. Look up until a gold chevron settles over a passing bird, then squeeze an index trigger. The bird calls in the voice of whichever star is physically closest to it. Its wingtips flash and your notes name the star it heard. Look at that star, hold a grip and release. Nearby birds open their wings in a wave and the lamp beside the bread takes on the star's colour. You can do all of this from the sill. The ferry landing and bell keeper's terrace each have a lamp of their own.

The detective arrives in morning light. A day lasts eight minutes of play. Watch the first light reach the high rock and roll into the clouds below. At dawn, listen for two nearby birds trading rising whistles. As the sun sets across the valley, the birds trade lower, falling calls. Calls grow sparse under starlight. The three singing gravity stars stay visible through the night.

Beyond the waterfalls, snow fills the gullies above forested foothills. A six-arch stone viaduct leads to a copper-domed observatory. Across the valley, a village steps down three wooded cliffs. Both landmarks light their windows as evening falls. After dark, look above the dome for a slow curtain of green and violet aurora.

| Action | Quest Touch controllers | Unity Editor |
| --- | --- | --- |
| Look around | Turn or lean your head | Hold the right mouse button and drag |
| Ask the marked bird which star it hears, from a town station | Squeeze either index trigger on the scout page | Left-click |
| Borrow your scout's view, or return to the place you left | Click either thumbstick | Press C |
| Glide straight and level from a borrowed view | Look in the direction you want to go and hold either stick forward. Release to stop | Look, then hold W. Release to stop |
| Switch to the marked bird while airborne or at the overlook | Squeeze either index trigger | Left-click |
| Switch to the next bird while airborne or at the overlook | Press A or X | Press Space |
| Draw nearby birds toward a star, then send them outward | Look at a star, hold either grip, then release | Aim, hold G, then release |
| Face the scout's star, your sighting clue or the active star | Push a stick forward on foot or right in a bird's view | Press F |
| Face the bird's course while airborne | Pull either stick back | Press V |
| Move to the next town viewpoint or overlook while on foot | Pull either stick back | Press V |
| Check the bird under the chevron in town, then rejoin a confirmed bird | Squeeze either index trigger | Left-click |
| Turn between the scout page and your last three distinct rides in town | Press A or X | Press Space |
| Watch sunrise or sunset while on foot | Push either stick left for sunrise or right for sunset | Press [ for sunrise or ] for sunset |
| Show or hide your notes | Press B or Y | Press H |

## Borrowing a bird's view

After listening to a bird, click a stick if you want to see the valley from where it is. The scout hovers, the horizon stays level and you can turn or lean freely. Look toward a gap in the flock and hold a stick forward to glide in that direction at up to 1.4 metres per second. You can look sideways as the birds pass. Releasing the stick stops the glide, and clicking a stick brings you back to your original town station and heading. Changing stations or birds and deliberately facing a star use a short blink.

Look at a crystal until its name appears, then hold a grip. Its pull bends nearby flights into orbits at different heights. Watch the charge bar and count as the sound opens into a chord. Jade sounds like breath across a flute, Amber like bowed metal, and Violet like a voice inside glass. A band of light takes a different shape around each star.

Release to send a wave from the star. Each bird catches it in turn, opens its wings, and briefly takes on the star's color. Jade fans birds outward, Amber lifts them, and Violet sends neighboring flights peeling into spirals. If the wave reaches the bird you're riding, the releasing controller gives a soft second pulse.

Listen for a bird answering as the wave reaches it. A longer hold can draw a second voice from farther along the wave. From a borrowed view or the overlook, look toward a singer's bright wingtips and squeeze a trigger to visit it. If you are looking away from the crystals, the grip uses the currently active star. To answer a scout from town, aim at the star it heard before gripping.

## A resident's view

Pull a stick back to move from **Oven Row** to **Spindle Quay**, then **Belfry Ward**, the stone overlook and back to Oven Row. From a flight notes page, clicking a stick resumes your last ride. From the scout page, it visits the bird you last heard.

At the baker's window, bread cools on a woven cloth while smoke rises from the morning ovens. At Spindle Quay, listen to the cable wheels as the passenger car leaves for the upper village. Belfry Ward's clock keeps valley time and the bronze bell rings the waking hours. Footbridges link the lower streets. The baker, porter and lantern keeper keep their own hours, and the houses along each street go dark at different times.

Your sighting notes remember the last three different birds you rode. Compare the wingtips, tail silhouette and flight habit with the bird under the gold chevron. The notes give a live patch of sky relative to the nearest apparent star. Read its clock face with twelve straight up. A fist held at arm's length spans roughly ten degrees. Push a stick forward to face that star. Squeeze the trigger to check your guess. A familiar bird calls back and catches the light. Squeeze again to ride it. B or Y puts the notes away or brings them back. Looking around, taking your time and making another guess all keep the same flock in flight.

## Install

Download [Skyborne.apk](https://github.com/pishty1/skyborne/releases/latest/download/Skyborne.apk), enable developer mode on the Quest, connect it over USB, and allow USB debugging. With Android platform tools available, run this command from your download folder.

```sh
adb install -r Skyborne.apk
```

Open **Skyborne** from **Unknown Sources** in the headset's app library. The package identifier is `com.skyborne.flock`.

## Run or rebuild

Open this folder in Unity **6000.3.28f1**. Open `Assets/Scenes/Skyborne.unity` and press Play for the desktop controls. The scene creates the flock, landscape, and riding camera when Play starts.

Install Android Build Support with its SDK, NDK, and OpenJDK for that editor version. For a local headset test, choose **Skyborne → Build Quest QA APK**, then run `adb install -r Builds/QA/Skyborne.apk` from the project directory. This uses the workstation’s debug certificate. A headset running the original 1.9 sideload can update in place when the QA build uses that original certificate.

With the QA build installed and one Quest connected, run `python3 Tests/quest_startup.py asleep` to check the sleep/wake cold start. Use `awake` to check a normal launch. Each check restarts Skyborne, waits for the opening scene and OpenXR focus, checks Android for a crash or input timeout, then closes the app and restores the headset’s wake state.

For distribution, start Unity with the following environment variables from your release secret store and choose **Skyborne → Build Quest Release APK**.

| Environment variable | Value |
| --- | --- |
| `SKYBORNE_RELEASE_KEYSTORE` | Path to the shared release keystore outside the project |
| `SKYBORNE_RELEASE_ALIAS` | Signing key alias |
| `SKYBORNE_RELEASE_STORE_PASSWORD` | Keystore password |
| `SKYBORNE_RELEASE_KEY_PASSWORD` | Signing key password |
| `SKYBORNE_RELEASE_CERT_SHA256` | Expected SHA-256 fingerprint from the approved release certificate |

The release build signs the APK, checks its signature and certificate fingerprint, then writes `Builds/Skyborne.apk`. Use the same release identity across workstations. Android requires compatible signing certificates for an in-place update. Moving a headset from a debug build to a separately signed release requires a signing-key migration or a fresh install.

The fixed-step flock simulation, spatial grid, flight speeds, and rider limits are in `Assets/Scripts/FlockSimulation.cs`. `Assets/Scripts/GravityTrio.cs` integrates mutual gravity between unequal masses, with softened forces, short-range repulsion and a gentle restoring force that keeps the wells in the caldera. `Assets/Scripts/FlockWorld.cs` interpolates bird and well poses and draws three levels of bird detail in instanced batches. The trails, spatial audio, and flock steering use the same moving wells.
