"""The hidden background program behind the Windows app. The app starts and stops it.

It owns the camera, checks your posture and sends the result to the app over a WebSocket
on this computer only. Nothing is saved, and the camera is off until the app asks for it.

From the app (JSON):
    {"command": "start", "camera": ID or null, "neutral": {...} or null}
    {"command": "stop"}                     turns the camera off
    {"command": "set_neutral"}              uses how you sit right now
    {"command": "preview", "on": true}

To the app:
    {"type": "status", "state": STATE, "active": [...], "message": "..."}   about once a second
        STATE is starting, no_person, no_neutral, checking or failed
    {"type": "neutral", "values": {...} or null}      null if you were not clearly visible
    binary messages: preview pictures (JPEG)
"""
import hmac
import json
import os
import queue
import socket
import sys
import threading
import time
from collections import deque

import cv2
import mediapipe as mp
from cv2_enumerate_cameras import enumerate_cameras
from websockets.exceptions import ConnectionClosed
from websockets.sync.server import serve

from posture import MODEL, POSTURE_MODEL, PostureModel, measure, median
from skeleton import draw_skeleton

vision = mp.tasks.vision

FRAME_SECONDS = 0.1  # check 10 pictures a second, which is plenty and saves battery
SAMPLES = 10  # the median of these, about one second, calms the jitter
STATUS_SECONDS = 1.0
LOST_SECONDS = 2.0  # a hand in front of your face should not count as leaving
RETRY_SECONDS = 3.0
# A posture starts at 50% and ends below 40%, so it does not flicker around one limit.
START_AT, KEEP_AT = 0.5, 0.4


class CameraError(Exception):
    """The message is shown in the app."""


def device_key(device_id: str) -> str:
    """The part of a device path that is the same in Windows (WinRT) and in DirectShow."""
    return device_id.lower().split("#{")[0]


def open_camera(device_id: str | None) -> cv2.VideoCapture:
    index = 0
    if device_id:
        cameras = enumerate_cameras(cv2.CAP_DSHOW)
        found = [c for c in cameras if device_key(c.path or "") == device_key(device_id)]
        if not found:
            raise CameraError("Your camera was not found. Connect it, or pick another one in Camera setup.")
        index = found[0].index
    cap = cv2.VideoCapture(index, cv2.CAP_DSHOW)
    if not cap.isOpened():
        cap.release()
        raise CameraError("The camera could not be opened. Another program may be using it.")
    return cap


class PoseReader:
    """BlazePose on a stream of pictures."""

    def __init__(self) -> None:
        self._landmarker = vision.PoseLandmarker.create_from_options(
            vision.PoseLandmarkerOptions(
                base_options=mp.tasks.BaseOptions(model_asset_path=str(MODEL)),
                running_mode=vision.RunningMode.VIDEO,
            )
        )
        self._start, self._last_ms = time.monotonic(), -1

    def read(self, frame) -> tuple[list | None, dict[str, float] | None]:
        """The landmarks to draw, and the posture numbers. Either can be None."""
        # Video mode needs timestamps that always increase.
        self._last_ms = max(self._last_ms + 1, int((time.monotonic() - self._start) * 1000))
        image = mp.Image(mp.ImageFormat.SRGB, cv2.cvtColor(frame, cv2.COLOR_BGR2RGB))
        result = self._landmarker.detect_for_video(image, self._last_ms)
        if not result.pose_landmarks:
            return None, None
        height, width = frame.shape[:2]
        landmarks = result.pose_landmarks[0]
        return landmarks, measure(landmarks, result.pose_world_landmarks[0], width, height)


class Checker:
    """Runs the camera and answers one app. Commands arrive through a queue."""

    def __init__(self, send) -> None:
        self._send = send
        self.commands: queue.Queue[dict] = queue.Queue()
        self._pose: PoseReader | None = None
        self._model: PostureModel | None = None
        self._cap: cv2.VideoCapture | None = None
        self._camera_id: str | None = None
        self._neutral: dict[str, float] | None = None
        self._on = self._preview = False
        self._reset()

    def run(self) -> None:
        """Returns after a "quit" command or when the app is gone."""
        try:
            while self._handle_commands():
                try:
                    self._check_one_picture()
                except CameraError as error:
                    self._close_camera()
                    self._status("failed", message=str(error))
                    self._wait(RETRY_SECONDS)
        except ConnectionClosed:
            pass
        finally:
            self._close_camera()

    def _handle_commands(self) -> bool:
        while True:
            try:
                # With the camera off there is nothing to do but wait.
                command = self.commands.get(block=not self._on)
            except queue.Empty:
                return True
            match command["command"]:
                case "start":
                    if command["camera"] != self._camera_id:
                        self._close_camera()
                    self._camera_id, self._neutral = command["camera"], command["neutral"]
                    self._on = True
                case "stop":
                    self._on = False
                    self._close_camera()
                case "preview":
                    self._preview = command["on"]
                case "set_neutral":
                    self._set_neutral()
                case "quit":
                    return False

    def _set_neutral(self) -> None:
        clear = self._on and len(self._recent) == SAMPLES
        if clear:
            self._neutral = median(self._recent)
            self._active = []
        self._send(json.dumps({"type": "neutral", "values": self._neutral if clear else None}))

    def _check_one_picture(self) -> None:
        if self._cap is None:
            if self._last_state != "failed":  # keep showing the problem while retrying
                self._status("starting")
            self._load_models()
            self._cap = open_camera(self._camera_id)
            self._reset()
        ok, frame = self._cap.read()
        if not ok:
            raise CameraError("The camera stopped. Check that it is connected and switched on.")
        now = time.monotonic()
        if now < self._next_frame:
            return
        self._next_frame = now + FRAME_SECONDS

        landmarks, values = self._pose.read(frame)
        if values:
            self._recent.append(values)
            self._last_seen = now
        elif now - self._last_seen > LOST_SECONDS:
            self._recent.clear()
            self._active = []

        if self._preview:
            self._send_picture(frame, landmarks)
        self._send_status(now)

    def _load_models(self) -> None:
        if self._pose is None:
            for path in (MODEL, POSTURE_MODEL):
                if not path.exists():
                    raise CameraError(f"The file {path.name} is missing. The README says how to get it.")
            self._model = PostureModel()
            self._pose = PoseReader()

    def _send_status(self, now: float) -> None:
        if len(self._recent) < SAMPLES:
            # Just after starting, wait a moment before saying nobody is there.
            starting = self._last_state in ("", "starting") and now - self._last_seen <= LOST_SECONDS
            state = "starting" if starting else "no_person"
        elif self._neutral is None:
            state = "no_neutral"
        else:
            state = "checking"
            chances = self._model.predict(median(self._recent), self._neutral)
            self._active = [
                name for name, chance in chances.items()
                if chance >= (KEEP_AT if name in self._active else START_AT)
            ]
        if state != self._last_state or now >= self._next_status:
            self._status(state)

    def _status(self, state: str, message: str = "") -> None:
        self._last_state = state
        self._next_status = time.monotonic() + STATUS_SECONDS
        self._send(json.dumps({
            "type": "status",
            "state": state,
            "active": self._active if state == "checking" else [],
            "message": message,
        }))

    def _send_picture(self, frame, landmarks) -> None:
        if landmarks:
            draw_skeleton(frame, landmarks)
        mirrored = cv2.flip(frame, 1)
        self._send(cv2.imencode(".jpg", mirrored, [cv2.IMWRITE_JPEG_QUALITY, 80])[1].tobytes())

    def _wait(self, seconds: float) -> None:
        """Waits, but not longer than until the next command."""
        end = time.monotonic() + seconds
        while time.monotonic() < end and self.commands.empty():
            time.sleep(0.05)

    def _close_camera(self) -> None:
        if self._cap is not None:
            self._cap.release()
            self._cap = None
        self._reset()

    def _reset(self) -> None:
        self._recent: deque[dict[str, float]] = deque(maxlen=SAMPLES)
        self._active: list[str] = []
        self._last_state = ""
        self._last_seen = time.monotonic()
        self._next_frame = self._next_status = 0.0


def answer_app(connection) -> None:
    checker = Checker(connection.send)
    thread = threading.Thread(target=checker.run)
    thread.start()
    try:
        for message in connection:
            checker.commands.put(json.loads(message))
    finally:
        checker.commands.put({"command": "quit"})
        thread.join()


def main() -> None:
    token = os.environ.get("UNSLOUCH_TOKEN")
    if not token:
        raise SystemExit("The Unslouch app starts this program. To see the camera, run read_pose.py")

    def check_token(connection, request):
        # Web pages can reach local ports too. They do not know this secret.
        given = request.headers.get("Authorization", "")
        if not hmac.compare_digest(given.encode(), f"Bearer {token}".encode()):
            return connection.respond(401, "Unauthorized\n")
        return None

    listener = socket.create_server(("127.0.0.1", 0))  # 0 = any free port
    with serve(answer_app, sock=listener, process_request=check_token) as server:

        def quit_with_app() -> None:
            sys.stdin.buffer.read()  # ends when the app closes or crashes
            # In case the camera hangs. Normally the program has ended long before this.
            threading.Timer(3, os._exit, [1]).start()
            server.shutdown()

        threading.Thread(target=quit_with_app, daemon=True).start()
        print(listener.getsockname()[1], flush=True)  # the app reads this line
        server.serve_forever()
    # Connections may still be open, and their threads would keep the program alive.
    os._exit(0)


if __name__ == "__main__":
    main()
