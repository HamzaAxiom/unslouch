# Unslouch: plan

A Windows app that uses only the laptop's front webcam to notice when you have been sitting badly for a while, and reminds you.

It is not a medical tool. It compares you with your own neutral pose and does not diagnose anything.

## Phase 1 defaults

These are starting assumptions and can change.

| Decision | Default |
|---|---|
| Users | One person (the developer) |
| Camera | Built-in laptop webcam, fixed position. If it moves, set the neutral pose again. |
| Reminder | After about 60 seconds of continuous bad posture |
| Platform | Windows only |

### Labels

More than one can be true at once. **Neutral** means none of them are.

| Label | Meaning | From the front camera |
|---|---|---|
| `forward_head` | Head pushed forward relative to the shoulders | Hard, needs testing |
| `forward_torso_lean` | Whole upper body leaning towards the screen | Hard, needs testing |
| `slouching_down` | Sinking down in the chair | Needs testing |
| `lateral_lean` | Upper body leaning left or right | Should be easy |
| `shoulder_asymmetry` | One shoulder clearly higher than the other | Should be easy |

An unknown label is stored as unknown, never as "absent".

## Architecture

Two programs on the same laptop:

| Python service | C# / WinUI 3 app |
|---|---|
| Owns the webcam | Window, tray icon, settings |
| BlazePose, features, model | Shows current posture and live preview |
| Tells the app which postures it sees | Decides when posture has been bad for too long, and reminds you |
| Saves nothing | Saves history and the neutral pose |
| | Starts and stops the Python service |

They communicate over one WebSocket: posture updates and preview pictures one way, and commands such as "set neutral pose" and "stop" the other way.

Rules:

1. The service is a hidden background process started by the app, not a real Windows Service. Windows Services run outside the desktop session, which makes webcam access unreliable.
2. Only Python touches the camera. Preview images are sent only while the window is open.
3. The service listens on `127.0.0.1` only, and asks for a secret that only the app knows. Otherwise any web page could read your posture.
4. Training and live use share the same feature code.

### Folders

```
unslouch/
├── service/     # live Python code: camera, pose, features, service
├── training/    # recording, plots, training
├── app/         # C# WinUI 3 app
├── data/        # recordings, never committed
└── models/      # model files
```

## Track A: detection (Python)

| Phase | Work | Move on when |
|---|---|---|
| 1. Define | Agree on labels and the reminder rule | Each label can be acted out clearly |
| 2. Small recording | 2-3 short guided sessions | Landmarks look stable on this webcam |
| 3. Can we see it? | Plot the features for each pose | We know which labels are detectable from the front |
| 4. Simple rules | Thresholds relative to the neutral pose | We have a baseline score on an unseen session |
| 5. LightGBM | Record more sessions, then train | It clearly beats the rules. Otherwise keep the rules. |
| 6. Service | A small background program around the detector | It runs reliably in the background |

**Phase 3 is the main decision point.** If `forward_head` and `forward_torso_lean` look the same from the front, merge them into one label before building a larger dataset.

### Recording and labels

- Labels come from the recording itself: the script names a pose, you hold it, and those frames get that label. Transitions are skipped.
- Record neutral both near and far from the camera, so the model does not learn "bigger face = bad posture".
- Hips are often out of view, so features rely mainly on the face and shoulders, relative to the neutral pose.
- Keep whole sessions aside for testing. Neighbouring frames are nearly identical, so a random split would give a falsely high score.
- Gemma 4 12B on the desktop is an optional second opinion for natural recordings after phase 4, ideally with a side view from a phone. Its labels are always reviewed.

## Track B: app (C# / WinUI 3)

Runs alongside Track A and is also for learning WinUI.

1. Empty window: XAML and project structure
2. Tray icon and a test notification
3. Connect to a fake service that sends made-up posture data
4. Live preview, current posture, and a "set neutral pose" button
5. Switch to the real service
6. Later: daily history chart

## Known problems

- **Neck pushed forward (`forward_head`) is the posture that matters most, and Gemma often fails on it.** Seen in the first labeling tests on 2026-12-25. Fix later. Ideas to try:
  - Compare the measured BlazePose numbers with the neutral pose. With only the neck forward, the face should get bigger while the shoulders stay the same width.
  - Collect photos with only the neck forward. So far it only appears together with leaning in and slouching.
  - Let the person correct a wrong label instead of only rejecting it, so these photos are kept.

## Finish line

The app runs for a full day, catches real slouching, and is not annoying enough to turn off.

## Not now

- Phone version
- Support for other people
- Packaging and an installer
