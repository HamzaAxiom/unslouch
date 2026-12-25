# Unslouch

A Windows app that will use your laptop's front webcam to notice when you have been sitting badly for a while, and remind you.

**Status:** early development. The live pose view, the labeling tool and most of the Windows app work, but the app still shows made-up postures. Posture detection is not built yet. See [PLAN.md](PLAN.md).

Unslouch is not a medical tool.

## Setup

Needs Python 3.11. Run in PowerShell from the project folder:

```powershell
python -m venv .venv
.venv\Scripts\python -m pip install -r requirements.txt
mkdir models
curl.exe -o models\pose_landmarker_full.task https://storage.googleapis.com/mediapipe-models/pose_landmarker/pose_landmarker_full/float16/latest/pose_landmarker_full.task
```

## Live pose view

Shows the webcam with a BlazePose skeleton and posture numbers. Runs entirely on the laptop.

```powershell
.venv\Scripts\python service\read_pose.py
```

Sit normally and press `N` to set your neutral pose. `Q` quits. Once the neutral pose is set and you have trained a model, it also shows the chance of each posture.

## Automatic labeling

Takes a webcam photo when you press `Space` and asks a Gemma vision model, running on a llama.cpp server, to label the posture in it. You accept or reject each one.

```powershell
.venv\Scripts\python training\auto_label.py --server http://HOST:8080
```

Press `N` first to save your neutral pose, because Gemma compares every photo with it. Then:

- `Space` freezes the picture and asks Gemma, which takes some seconds.
- `A` accepts and saves the photo with its labels. `R` rejects it, and nothing is saved.
- `Q` quits.

For each posture you see Gemma's answer, how severe it is, how sure it is and why.

## Training

Trains one small LightGBM model per posture on the photos you accepted, and saves them in `models/posture.json`. Run it again whenever you have more photos.

```powershell
.venv\Scripts\python training\train.py
```

It hides each photo in turn, trains on the others and shows how often the answer was right. With only a few photos, the model is just a demo.

## Privacy

Your neutral photo and the photos you accept are saved with their labels in `data/`, which git ignores. The labeling tool sends every photo you take to the server address you give it, so use one you trust.

The Windows app saves posture names and times, never images, in `%LOCALAPPDATA%\Unslouch`. Nothing is sent anywhere. While the app uses made-up data, that history goes to `history-demo.db`, which the app first fills with 30 made-up days.

## Windows app

Early version with made-up posture data. Needs the .NET 10 SDK.

```powershell
dotnet run --project app\Unslouch
```

The first time, it opens on the camera setup. That page only lists your cameras for now, and does not turn one on.

Closing the window hides the app in the tray, next to the clock. Click its icon for your status, or right-click it to quit. Quit before building again, because Windows locks the file of a running app.
