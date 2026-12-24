# Unslouch

A Windows app that will use your laptop's front webcam to notice when you have been sitting badly for a while, and remind you.

**Status:** early development. The live pose view and the labeling tool work. Posture detection, reminders and the Windows app are not built yet. See [PLAN.md](PLAN.md).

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

Sit normally and press `N` to set your neutral pose. `Q` quits.

## Automatic labeling

Takes webcam photos and asks a Gemma vision model, running on a llama.cpp server, to label the posture in each one.

```powershell
.venv\Scripts\python training\auto_label.py --server http://HOST:8080
```

`N` saves your neutral pose, `Space` starts or pauses, `Q` quits. Gemma's labels are suggestions and need checking.

## Privacy

Photos and labels are saved in `data/`, which git ignores. The labeling tool sends photos to the server address you give it, so use one you trust.

The Windows app saves posture names and times, never images, in `%LOCALAPPDATA%\Unslouch`. Nothing is sent anywhere. While the app uses made-up data, that history goes to `history-demo.db`; delete the file with the app closed to start over.

## Windows app

Early version with made-up posture data. Needs the .NET 10 SDK.

```powershell
dotnet run --project app\Unslouch
```
