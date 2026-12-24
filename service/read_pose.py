"""Show the webcam with a live BlazePose skeleton and a few posture numbers.

    python service/read_pose.py

Keys: N = set neutral pose (sit normally first), Q = quit
"""
import argparse
import math
import os
import time
from collections import deque
from pathlib import Path

import cv2
import mediapipe as mp
import numpy as np

vision = mp.tasks.vision
P = vision.PoseLandmark

MODEL = Path(__file__).parents[1] / "models" / "pose_landmarker_full.task"
MODEL_URL = (
    "https://storage.googleapis.com/mediapipe-models/pose_landmarker/"
    "pose_landmarker_full/float16/latest/pose_landmarker_full.task"
)

# name: (text on screen, decimals). Lengths are in shoulder widths unless noted,
# so they stay the same when the whole body moves nearer or further away.
MEASURES = {
    "shoulder_tilt": ("Shoulder tilt (deg)", 1),
    "head_tilt": ("Head tilt (deg)", 1),
    "head_side": ("Head sideways", 2),
    "head_height": ("Head height above shoulders", 2),
    "face_ratio": ("Face size / shoulder width", 2),
    "head_depth": ("Head in front of shoulders (cm, estimate)", 1),
    "shoulder_width": ("Shoulder width (% of image)", 1),
    "shoulder_drop": ("Shoulder position (% from top)", 1),
}

LINES = [
    (P.LEFT_EAR, P.RIGHT_EAR),
    (P.LEFT_SHOULDER, P.RIGHT_SHOULDER),
    (P.LEFT_SHOULDER, P.LEFT_ELBOW),
    (P.LEFT_ELBOW, P.LEFT_WRIST),
    (P.RIGHT_SHOULDER, P.RIGHT_ELBOW),
    (P.RIGHT_ELBOW, P.RIGHT_WRIST),
    (P.LEFT_SHOULDER, P.LEFT_HIP),
    (P.RIGHT_SHOULDER, P.RIGHT_HIP),
    (P.LEFT_HIP, P.RIGHT_HIP),
]
POINTS = sorted({int(p) for line in LINES for p in line} | {int(P.NOSE)})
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
    return {name: float(np.median([s[name] for s in samples])) for name in MEASURES}


def draw_skeleton(frame, landmarks) -> None:
    height, width = frame.shape[:2]
    pixel = {p: (int(landmarks[p].x * width), int(landmarks[p].y * height)) for p in POINTS}
    for a, b in LINES:
        if visible(landmarks[a]) and visible(landmarks[b]):
            cv2.line(frame, pixel[a], pixel[b], (0, 220, 0), 2)
    for p in POINTS:
        if visible(landmarks[p]):
            cv2.circle(frame, pixel[p], 4, (0, 100, 255), -1)


def draw_panel(view, lines: list[str]) -> np.ndarray:
    """Put the text beside the video so it never covers the person."""
    panel = np.full((view.shape[0], 520, 3), 30, np.uint8)
    for i, text in enumerate(lines):
        cv2.putText(panel, text, (12, 32 + i * 30), cv2.FONT_HERSHEY_SIMPLEX, 0.5,
                    (235, 235, 235), 1, cv2.LINE_AA)
    return np.hstack([view, panel])


def main() -> None:
    parser = argparse.ArgumentParser(
        description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter
    )
    parser.add_argument("--camera", type=int, default=0)
    args = parser.parse_args()
    if not MODEL.exists():
        raise SystemExit(f"Model missing. Download {MODEL_URL}\nto {MODEL}")

    cap = cv2.VideoCapture(args.camera, cv2.CAP_DSHOW if os.name == "nt" else cv2.CAP_ANY)
    if not cap.isOpened():
        raise SystemExit(f"Could not open camera {args.camera}")

    options = vision.PoseLandmarkerOptions(
        base_options=mp.tasks.BaseOptions(model_asset_path=str(MODEL)),
        running_mode=vision.RunningMode.VIDEO,
    )
    recent = deque(maxlen=15)  # about half a second, to calm the jitter
    frame_times = deque(maxlen=30)
    neutral = None
    start, last_ms = time.perf_counter(), -1

    try:
        with vision.PoseLandmarker.create_from_options(options) as landmarker:
            while True:
                ok, frame = cap.read()
                if not ok:
                    print("Camera stopped sending frames")
                    break
                height, width = frame.shape[:2]

                # Video mode needs timestamps that always increase.
                last_ms = max(last_ms + 1, int((time.perf_counter() - start) * 1000))
                image = mp.Image(mp.ImageFormat.SRGB, cv2.cvtColor(frame, cv2.COLOR_BGR2RGB))
                t0 = time.perf_counter()
                result = landmarker.detect_for_video(image, last_ms)
                pose_ms = (time.perf_counter() - t0) * 1000

                values, hips = None, False
                if result.pose_landmarks:
                    landmarks = result.pose_landmarks[0]
                    values = measure(landmarks, result.pose_world_landmarks[0], width, height)
                    hips = visible(landmarks[P.LEFT_HIP]) and visible(landmarks[P.RIGHT_HIP])
                    draw_skeleton(frame, landmarks)
                if values:
                    recent.append(values)
                else:
                    recent.clear()

                frame_times.append(time.perf_counter())
                span = frame_times[-1] - frame_times[0]
                fps = (len(frame_times) - 1) / span if span else 0
                lines = [f"FPS {fps:.0f}   pose {pose_ms:.0f} ms   hips {'visible' if hips else 'not visible'}"]
                if recent:
                    now = median(recent)
                    for name, (label, digits) in MEASURES.items():
                        text = f"{label}: {now[name]:.{digits}f}"
                        if neutral:
                            text += f"   change {now[name] - neutral[name]:+.{digits}f}"
                        lines.append(text)
                else:
                    lines.append("Head and both shoulders must be visible")
                lines += ["", "Neutral set" if neutral else "Sit normally, then press N", "N = neutral   Q = quit"]

                # Mirror the picture only; measurements use the original frame.
                cv2.imshow("Unslouch pose", draw_panel(cv2.flip(frame, 1), lines))
                key = cv2.waitKey(1) & 0xFF
                if key == ord("q"):
                    break
                if key == ord("n") and len(recent) == recent.maxlen:
                    neutral = median(recent)
    finally:
        cap.release()
        cv2.destroyAllWindows()


if __name__ == "__main__":
    main()
