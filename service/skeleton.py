"""Draws the BlazePose skeleton on a camera picture."""
import cv2

from posture import P, visible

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


def draw_skeleton(frame, landmarks) -> None:
    height, width = frame.shape[:2]
    pixel = {p: (int(landmarks[p].x * width), int(landmarks[p].y * height)) for p in POINTS}
    for a, b in LINES:
        if visible(landmarks[a]) and visible(landmarks[b]):
            cv2.line(frame, pixel[a], pixel[b], (0, 220, 0), 2)
    for p in POINTS:
        if visible(landmarks[p]):
            cv2.circle(frame, pixel[p], 4, (0, 100, 255), -1)
