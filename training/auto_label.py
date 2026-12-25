"""Take webcam photos, let a Gemma vision server label them, and accept or reject each one.

    python training/auto_label.py --server http://HOST:8080

SPACE freezes the picture and asks Gemma. Its labels are shown next to the photo, and
only the photos you accept are saved, in data/SESSION with labels_v2.jsonl.

Label the photos of an older session again, without review:
    python training/auto_label.py --server http://HOST:8080 --label-only data/SESSION

There, --history 3 also shows Gemma the 3 photos before each one. Those labels go to
labels_v2_history3.jsonl, so the same session can be labeled both ways and compared.

The server address can also come from the UNSLOUCH_GEMMA_URL environment variable.

Keys: N = save neutral pose (needed first), SPACE = take photo, A = accept, R = reject, Q = quit
"""
import argparse
import base64
import json
import os
import textwrap
import threading
import time
from datetime import datetime
from pathlib import Path

import cv2
import numpy as np
import requests

LABELS = {
    "forward_head": "head pushed forward relative to the shoulders, torso not leaning",
    "forward_torso_lean": "whole upper body leaning towards the screen",
    "slouching_down": "body sunk down in the chair, head and shoulders lower than normal",
    "lateral_lean": "upper body leaning to the left or right",
    "shoulder_asymmetry": "one shoulder clearly higher than the other",
}
VALUES = {"present": 1, "absent": 0, "unknown": None}
MAX_HISTORY_GAP = 10  # seconds; a longer gap means the photos do not belong together

VIDEO_HEIGHT, PANEL_WIDTH = 720, 600
WHITE, GREY = (235, 235, 235), (160, 160, 160)
ANSWERS = {  # answer: (text on screen, color as blue, green, red)
    "present": ("YES", (60, 160, 255)),
    "absent": ("no", (120, 220, 120)),
    "unknown": ("not sure", GREY),
}

SYSTEM_PROMPT = (
    "You label sitting posture for a machine learning dataset. Images come from a "
    "fixed, front-facing laptop webcam.\n\nPostures (several can be present at once):\n"
    + "\n".join(f"- {name}: {meaning}" for name, meaning in LABELS.items())
    + "\n\nFirst describe in one short sentence what the current image shows. If there is "
    "no person in it, say so and set person_detected to false. Then judge each posture on its own:\n"
    "- evidence: one short sentence on what you see for this posture only.\n"
    "- answer: present, absent, or unknown. Use unknown when the image does not show "
    "enough to decide; a wrong label is worse than unknown.\n"
    "- severity: mild if it is small but visible, clear if it is obvious, none if the "
    "posture is absent, unknown if the answer is unknown.\n"
    "- confidence: how sure you are of the answer. Use high only when the evidence is "
    "plain to see.\n"
    "overall is bad if any posture is present, good if all are absent, otherwise unknown.\n\n"
    "A bigger face alone does not mean bad posture: the person may just be sitting "
    "closer.\nIf a neutral reference image is given, it shows this person's normal "
    "posture. Judge the current image by how it differs from it.\n"
    "If earlier images are given, they are context only. The posture may have changed "
    "since then, so never carry a label over from them."
)


def one_of(*values: str) -> dict:
    return {"type": "string", "enum": list(values)}


def json_object(**properties: dict) -> dict:
    return {
        "type": "object",
        "properties": properties,
        "required": list(properties),
        "additionalProperties": False,
    }


def response_schema(has_neutral: bool) -> dict:
    """The JSON Gemma must answer with. It writes the fields in this order."""
    text = {"type": "string"}
    # One option per answer, so "absent" can never come with a severity like "clear".
    posture = {
        "anyOf": [
            json_object(
                evidence=text,
                answer=one_of(answer),
                severity=one_of(*severities),
                confidence=one_of("low", "medium", "high"),
            )
            for answer, severities in (
                ("present", ["mild", "clear"]),
                ("absent", ["none"]),
                ("unknown", ["unknown"]),
            )
        ]
    }
    return json_object(
        photo=json_object(
            description=text,  # first, so Gemma looks before it answers
            person_detected={"type": "boolean"},
            head_visible={"type": "boolean"},
            both_shoulders_visible={"type": "boolean"},
            facing_camera=one_of("yes", "partly", "no"),
            lighting=one_of("good", "poor"),
            activity=one_of(
                "using_computer", "using_phone", "eating_or_drinking", "touching_face", "other"
            ),
        ),
        **({"compared_with_neutral": text} if has_neutral else {}),
        postures=json_object(**{name: posture for name in LABELS}),
        overall=one_of("good", "bad", "unknown"),
    )


def load_image(path: Path) -> np.ndarray:
    img = cv2.imread(str(path))
    if img is None:
        raise ValueError(f"cannot read image {path}")
    return img


def image_part(img: np.ndarray, max_side: int = 768) -> dict:
    scale = max_side / max(img.shape[:2])
    if scale < 1:
        img = cv2.resize(img, None, fx=scale, fy=scale, interpolation=cv2.INTER_AREA)
    data = base64.b64encode(cv2.imencode(".jpg", img)[1]).decode()
    return {"type": "image_url", "image_url": {"url": f"data:image/jpeg;base64,{data}"}}


def labels_path(session: Path, history: int) -> Path:
    return session / (f"labels_v2_history{history}.jsonl" if history else "labels_v2.jsonl")


def previous_images(image: Path, count: int) -> list[Path]:
    """Up to `count` photos taken just before `image`, oldest first."""
    if not count:
        return []
    earlier = sorted(p for p in image.parent.glob("*.jpg") if p.name < image.name)
    found, newer = [], image
    for path in reversed(earlier[-count:]):
        if newer.stat().st_mtime - path.stat().st_mtime > MAX_HISTORY_GAP:
            break
        found.append(path)
        newer = path
    return found[::-1]


def ask_gemma(
    server: str, image: np.ndarray, neutral: np.ndarray | None, earlier: list[np.ndarray]
) -> dict:
    content = []
    if neutral is not None:
        content += [{"type": "text", "text": "Neutral reference:"}, image_part(neutral)]
    for number, previous in enumerate(earlier, 1):
        content += [{"type": "text", "text": f"Earlier image {number}:"}, image_part(previous)]
    content += [
        {"type": "text", "text": "Current image:"},
        image_part(image),
        {"type": "text", "text": "Label the posture in the current image only."},
    ]
    response = requests.post(
        f"{server}/v1/chat/completions",
        json={
            "messages": [
                {"role": "system", "content": SYSTEM_PROMPT},
                {"role": "user", "content": content},
            ],
            "temperature": 0,
            "max_tokens": 1200,
            "chat_template_kwargs": {"enable_thinking": False},
            "response_format": {
                "type": "json_schema",
                "json_schema": {
                    "name": "posture",
                    "strict": True,
                    "schema": response_schema(neutral is not None),
                },
            },
        },
        timeout=(5, 120),
    )
    response.raise_for_status()
    answer = json.loads(response.json()["choices"][0]["message"]["content"])
    detected = answer["photo"]["person_detected"]
    return {
        # Short form for training: 1 = present, 0 = absent, null = unknown.
        "labels": {
            n: VALUES[answer["postures"][n]["answer"]] if detected else None for n in LABELS
        },
        **answer,
    }


def save_label(
    session: Path, image_name: str, result: dict, *, used_neutral: bool, reviewed: bool,
    history: int = 0, earlier_names: list[str] | None = None,
) -> None:
    row = {
        "image": image_name,
        "used_neutral": used_neutral,
        "earlier_images": earlier_names or [],
        "source": "gemma",
        "reviewed": reviewed,  # True = a person accepted these labels
        **result,
    }
    with open(labels_path(session, history), "a", encoding="utf-8") as f:
        f.write(json.dumps(row, ensure_ascii=False) + "\n")


def label_image(server: str, session: Path, image: Path, history: int) -> bool:
    """Label one saved image without review. Failures stay unlabeled."""
    neutral = session / "neutral.jpg"
    start = time.perf_counter()
    try:
        earlier = previous_images(image, history)
        result = ask_gemma(
            server,
            load_image(image),
            load_image(neutral) if neutral.exists() else None,
            [load_image(p) for p in earlier],
        )
    except (requests.RequestException, ValueError, KeyError) as exc:
        print(f"{image.name}: FAILED ({exc})")
        return False
    save_label(
        session, image.name, result, used_neutral=neutral.exists(), reviewed=False,
        history=history, earlier_names=[p.name for p in earlier],
    )

    if not result["photo"]["person_detected"]:
        summary = "no person"
    else:
        postures = result["postures"]
        present = [
            f"{n} ({postures[n]['severity']})" for n, v in result["labels"].items() if v == 1
        ]
        unknown = [n for n, v in result["labels"].items() if v is None]
        summary = ", ".join(present) or ("none present" if unknown else "neutral")
        if unknown:
            summary += f"  (unknown: {', '.join(unknown)})"
    print(f"{image.name}: {summary}  [{time.perf_counter() - start:.1f}s]")
    return True


def label_missing(server: str, session: Path, history: int) -> None:
    labels_file = labels_path(session, history)
    done = set()
    if labels_file.exists():
        lines = labels_file.read_text(encoding="utf-8").splitlines()
        done = {json.loads(line)["image"] for line in lines if line.strip()}
    todo = [p for p in sorted((session / "images").glob("*.jpg")) if p.name not in done]
    print(f"{len(todo)} image(s) to label, {len(done)} already done")
    failed = sum(not label_image(server, session, p, history) for p in todo)
    if failed:
        print(f"{failed} failed. Run the same command again to retry them.")


class GemmaRequest:
    """Asks Gemma in the background, so the window keeps responding."""

    def __init__(self, server: str, photo: np.ndarray, neutral: np.ndarray) -> None:
        self.photo = photo
        self.started = time.monotonic()
        self.result: dict | None = None
        self.error = ""
        threading.Thread(target=self._run, args=(server, neutral), daemon=True).start()

    def _run(self, server: str, neutral: np.ndarray) -> None:
        try:
            self.result = ask_gemma(server, self.photo, neutral, [])
        except Exception as exc:  # anything uncaught here would leave the window waiting
            self.error = f"{type(exc).__name__}: {exc}"


Line = tuple[str, float, tuple[int, int, int]]  # text, size, color


def wrapped(text: str, size: float, color: tuple[int, int, int], width: int = 62) -> list[Line]:
    text = text.encode("ascii", "replace").decode()  # OpenCV can only draw plain letters
    return [(line, size, color) for line in textwrap.wrap(text, width)]


def panel_lines(request: GemmaRequest | None, has_neutral: bool, saved: int) -> list[Line]:
    """The text shown beside the video."""
    if request is None:
        if not has_neutral:
            return [("Sit normally, then press N", 0.8, WHITE),
                    ("This saves your neutral pose", 0.6, GREY)]
        return [("SPACE = take a photo", 0.8, WHITE), (f"Saved: {saved}", 0.6, WHITE),
                *([] if saved else [("N = take the neutral pose again", 0.6, GREY)]),
                ("Q = quit", 0.6, GREY)]
    if request.error:
        return [("Gemma did not answer", 0.8, WHITE), *wrapped(request.error[:300], 0.6, GREY),
                ("R = go back", 0.7, WHITE)]
    if request.result is None:
        seconds = time.monotonic() - request.started
        return [(f"Asking Gemma... {seconds:.0f} s", 0.8, WHITE), ("R = cancel", 0.6, GREY)]

    lines = [("A = accept     R = reject", 0.8, WHITE)]
    if not request.result["photo"]["person_detected"]:
        return [*lines, ("Gemma sees no person", 0.7, WHITE)]
    for name, posture in request.result["postures"].items():
        answer, color = ANSWERS[posture["answer"]]
        if posture["answer"] == "present":
            answer += f", {posture['severity']}"
        title = name.replace("_", " ").capitalize()
        lines.append((f"{title}: {answer}  ({posture['confidence']} confidence)", 0.75, color))
        lines += wrapped(posture["evidence"], 0.6, GREY)[:3]
    return lines


def draw_view(frame: np.ndarray, lines: list[Line]) -> np.ndarray:
    # Mirror the preview only, never the saved photo.
    scale = VIDEO_HEIGHT / frame.shape[0]
    video = cv2.resize(cv2.flip(frame, 1), None, fx=scale, fy=scale)
    panel = np.full((video.shape[0], PANEL_WIDTH, 3), 30, np.uint8)
    y = 12
    for text, size, color in lines:
        y += int(size * (48 if size >= 0.7 else 40))
        cv2.putText(panel, text, (16, y), cv2.FONT_HERSHEY_SIMPLEX, size, color, 1, cv2.LINE_AA)
    return np.hstack([video, panel])


def save_photo(session: Path, request: GemmaRequest) -> None:
    images = session / "images"
    images.mkdir(exist_ok=True)
    path = images / f"{datetime.now():%H%M%S_%f}.jpg"
    if not cv2.imwrite(str(path), request.photo):
        raise SystemExit(f"Could not save {path}")
    save_label(session, path.name, request.result, used_neutral=True, reviewed=True)


def capture(server: str, camera: int, out: Path) -> None:
    cap = cv2.VideoCapture(camera, cv2.CAP_DSHOW if os.name == "nt" else cv2.CAP_ANY)
    if not cap.isOpened():
        raise SystemExit(f"Could not open camera {camera}")

    session = out / datetime.now().strftime("%Y%m%d_%H%M%S")
    window = "Unslouch auto label"
    cv2.namedWindow(window, cv2.WINDOW_NORMAL | cv2.WINDOW_KEEPRATIO | cv2.WINDOW_GUI_NORMAL)
    cv2.resizeWindow(window, 1300, 600)

    print(__doc__.strip().splitlines()[-1])
    neutral: np.ndarray | None = None
    request: GemmaRequest | None = None  # set while the picture is frozen
    saved = rejected = 0
    try:
        while True:
            # Keep reading while frozen, so the next photo is never an old frame.
            ok, frame = cap.read()
            if not ok:
                print("Camera stopped sending frames")
                break

            # Read once, before drawing: only labels that were on screen can be accepted.
            shown_result = request is not None and request.result is not None
            lines = panel_lines(request, neutral is not None, saved)
            cv2.imshow(window, draw_view(request.photo if request else frame, lines))
            key = cv2.waitKey(1) & 0xFF
            if key == ord("q"):
                break
            if request is None:
                if key == ord("n") and not saved:
                    session.mkdir(parents=True, exist_ok=True)
                    if not cv2.imwrite(str(session / "neutral.jpg"), frame):
                        raise SystemExit(f"Could not save the neutral pose in {session}")
                    neutral = frame.copy()
                elif key == ord(" ") and neutral is not None:
                    request = GemmaRequest(server, frame.copy(), neutral)
            elif key == ord("a") and shown_result:
                save_photo(session, request)
                saved += 1
                request = None
            elif key == ord("r"):
                rejected += shown_result
                request = None
    finally:
        cap.release()
        cv2.destroyAllWindows()
        print(f"Accepted {saved}, rejected {rejected}")
        if saved:
            print(f"Saved in {session}")


def main() -> None:
    parser = argparse.ArgumentParser(
        description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter
    )
    parser.add_argument("--server", default=os.environ.get("UNSLOUCH_GEMMA_URL"))
    parser.add_argument("--camera", type=int, default=0)
    parser.add_argument("--history", type=int, default=0, help="earlier photos to show Gemma, only with --label-only")
    parser.add_argument("--out", type=Path, default=Path(__file__).parents[1] / "data")
    parser.add_argument("--label-only", type=Path, metavar="SESSION")
    args = parser.parse_args()

    if args.history < 0:
        parser.error("--history cannot be negative")
    if args.history and not args.label_only:
        parser.error("--history only works with --label-only")
    if not args.server:
        parser.error("give --server or set UNSLOUCH_GEMMA_URL")
    server = args.server.rstrip("/")
    try:
        requests.get(f"{server}/health", timeout=5).raise_for_status()
    except requests.RequestException as exc:
        raise SystemExit(f"Gemma server is not ready at {server}: {exc}")

    if args.label_only:
        label_missing(server, args.label_only, args.history)
    else:
        capture(server, args.camera, args.out)


if __name__ == "__main__":
    main()
