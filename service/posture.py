"""Posture numbers and the trained model, shared by the live view and the training script."""
import json
import math
from pathlib import Path

import lightgbm as lgb
import mediapipe as mp
import numpy as np

P = mp.tasks.vision.PoseLandmark

MODELS = Path(__file__).parents[1] / "models"
MODEL = MODELS / "pose_landmarker_full.task"
MODEL_URL = (
    "https://storage.googleapis.com/mediapipe-models/pose_landmarker/"
    "pose_landmarker_full/float16/latest/pose_landmarker_full.task"
)
POSTURE_MODEL = MODELS / "posture.json"

# What the model sees: how much each number changed from the neutral pose.
FEATURES = (
    "shoulder_tilt", "head_tilt", "head_side", "head_height",
    "face_ratio", "head_depth", "shoulder_width", "shoulder_drop",
)
# Left and right count the same, so only the size of these changes matters.
SIDEWAYS = {"shoulder_tilt", "head_tilt", "head_side"}

NEEDED = (P.NOSE, P.LEFT_EAR, P.RIGHT_EAR, P.LEFT_SHOULDER, P.RIGHT_SHOULDER)
MIN_VISIBILITY = 0.5


def visible(point) -> bool:
    inside = 0 <= point.x <= 1 and 0 <= point.y <= 1
    return inside and point.visibility >= MIN_VISIBILITY


def measure(landmarks, world, width: int, height: int) -> dict[str, float] | None:
    """Posture numbers for one frame, or None if head or shoulders are not visible."""
    if not all(visible(landmarks[p]) for p in NEEDED):
        return None
    nose, l_ear, r_ear, l_sh, r_sh = (
        np.array([landmarks[p].x * width, landmarks[p].y * height]) for p in NEEDED
    )
    shoulder_width = float(np.linalg.norm(l_sh - r_sh))
    if shoulder_width < 1:
        return None
    ears, shoulders = (l_ear + r_ear) / 2, (l_sh + r_sh) / 2

    def tilt(left, right) -> float:
        # Positive = the person's own left side is lower.
        return math.degrees(math.atan2(left[1] - right[1], left[0] - right[0]))

    shoulder_z = (world[P.LEFT_SHOULDER].z + world[P.RIGHT_SHOULDER].z) / 2
    ear_z = (world[P.LEFT_EAR].z + world[P.RIGHT_EAR].z) / 2
    return {
        "shoulder_tilt": tilt(l_sh, r_sh),
        "head_tilt": tilt(l_ear, r_ear),
        "head_side": float(nose[0] - shoulders[0]) / shoulder_width,
        "head_height": float(shoulders[1] - ears[1]) / shoulder_width,
        "face_ratio": float(np.linalg.norm(l_ear - r_ear)) / shoulder_width,
        "head_depth": (shoulder_z - ear_z) * 100,  # smaller z is nearer the camera
        "shoulder_width": shoulder_width / width * 100,
        "shoulder_drop": float(shoulders[1]) / height * 100,
    }


def median(samples) -> dict[str, float]:
    return {name: float(np.median([s[name] for s in samples])) for name in FEATURES}


def features(values: dict[str, float], neutral: dict[str, float]) -> list[float]:
    changes = []
    for name in FEATURES:
        if name == "shoulder_width":
            change = values[name] / neutral[name] - 1  # 0.1 = 10% wider, so nearer the camera
        else:
            change = values[name] - neutral[name]
        changes.append(abs(change) if name in SIDEWAYS else change)
    return changes


class PostureModel:
    """One small LightGBM model per posture."""

    def __init__(self, path: Path = POSTURE_MODEL) -> None:
        saved = json.loads(path.read_text(encoding="utf-8"))
        if saved["features"] != list(FEATURES):
            raise ValueError("The model was trained with other features. Run training/train.py again.")
        self.photos: int = saved["photos"]
        self.boosters = {n: lgb.Booster(model_str=m) for n, m in saved["models"].items()}

    def predict(self, values: dict[str, float], neutral: dict[str, float]) -> dict[str, float]:
        """The chance of each posture, from 0 to 1."""
        row = np.array([features(values, neutral)])
        return {name: float(b.predict(row)[0]) for name, b in self.boosters.items()}
