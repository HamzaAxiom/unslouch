"""Capture webcam frames and let a Gemma vision server label the posture in each.

Capture and label:
    python training/auto_label.py --server http://HOST:8080
Label images that were captured but not labeled yet (e.g. the server was off):
    python training/auto_label.py --server http://HOST:8080 --label-only data/SESSION

Add --history 3 to also show Gemma the 3 photos before each one. Those labels go to
labels_history3.jsonl, so the same session can be labeled both ways and compared.

The server address can also come from the UNSLOUCH_GEMMA_URL environment variable.

Keys: N = save neutral pose, SPACE = start/pause capturing, Q = quit
"""
import argparse
import base64
import json
import os
import queue
import threading
import time
from datetime import datetime
from pathlib import Path

import cv2
import requests

LABELS = {
    "forward_head": "head pushed forward relative to the shoulders, torso not leaning",
    "forward_torso_lean": "whole upper body leaning towards the screen",
    "slouching_down": "body sunk down in the chair, head and shoulders lower than normal",
    "lateral_lean": "upper body leaning to the left or right",
    "shoulder_asymmetry": "one shoulder clearly higher than the other",
}
VALUES = {"present": 1, "absent": 0, "unknown": None}
MAX_HISTORY_GAP = 10  # seconds; a longer gap means capturing was paused

SYSTEM_PROMPT = (
    "You label sitting posture for a machine learning dataset. Images come from a "
    "fixed, front-facing laptop webcam.\n\nLabels (several can be present at once):\n"
    + "\n".join(f"- {name}: {meaning}" for name, meaning in LABELS.items())
    + "\n\nFor each label answer present, absent, or unknown. Use unknown when the "
    "image does not show enough to decide; a wrong label is worse than unknown.\n"
    "A bigger face alone does not mean bad posture: the person may just be sitting "
    "closer.\nIf a neutral reference image is given, it shows this person's normal "
    "posture. Judge the current image by how it differs from it.\n"
    "If earlier images are given, they are context only. The posture may have changed "
    "since then, so never carry a label over from them.\n"
    "First describe the visible evidence in one or two short sentences, then label."
)

RESPONSE_SCHEMA = {
    "type": "object",
    "properties": {
        "evidence": {"type": "string"},
        "person_detected": {"type": "boolean"},
        **{name: {"type": "string", "enum": list(VALUES)} for name in LABELS},
    },
    "required": ["evidence", "person_detected", *LABELS],
    "additionalProperties": False,
}


def image_part(path: Path, max_side: int = 768) -> dict:
    img = cv2.imread(str(path))
    if img is None:
        raise ValueError(f"cannot read image {path}")
    scale = max_side / max(img.shape[:2])
    if scale < 1:
        img = cv2.resize(img, None, fx=scale, fy=scale, interpolation=cv2.INTER_AREA)
    data = base64.b64encode(cv2.imencode(".jpg", img)[1]).decode()
    return {"type": "image_url", "image_url": {"url": f"data:image/jpeg;base64,{data}"}}


def labels_path(session: Path, history: int) -> Path:
    return session / (f"labels_history{history}.jsonl" if history else "labels.jsonl")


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


def ask_gemma(server: str, image: Path, neutral: Path | None, earlier: list[Path]) -> dict:
    content = []
    if neutral is not None:
        content += [{"type": "text", "text": "Neutral reference:"}, image_part(neutral)]
    for number, path in enumerate(earlier, 1):
        content += [{"type": "text", "text": f"Earlier image {number}:"}, image_part(path)]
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
            "max_tokens": 400,
            "chat_template_kwargs": {"enable_thinking": False},
            "response_format": {
                "type": "json_schema",
                "json_schema": {"name": "posture", "strict": True, "schema": RESPONSE_SCHEMA},
            },
        },
        timeout=(5, 120),
    )
    response.raise_for_status()
    answer = json.loads(response.json()["choices"][0]["message"]["content"])
    detected = answer["person_detected"]
    return {
        "person_detected": detected,
        "labels": {n: VALUES[answer[n]] if detected else None for n in LABELS},
        "evidence": answer["evidence"],
    }


def label_image(server: str, session: Path, image: Path, history: int) -> bool:
    """Label one image and append it to the labels file. Failures stay unlabeled."""
    neutral = session / "neutral.jpg"
    neutral = neutral if neutral.exists() else None
    start = time.perf_counter()
    try:
        earlier = previous_images(image, history)
        result = ask_gemma(server, image, neutral, earlier)
    except (requests.RequestException, ValueError, KeyError) as exc:
        print(f"{image.name}: FAILED ({exc})")
        return False
    row = {
        "image": image.name,
        "used_neutral": neutral is not None,
        "earlier_images": [p.name for p in earlier],
        "source": "gemma",
        "reviewed": False,
        **result,
    }
    with open(labels_path(session, history), "a", encoding="utf-8") as f:
        f.write(json.dumps(row, ensure_ascii=False) + "\n")

    if not result["person_detected"]:
        summary = "no person"
    else:
        present = [n for n, v in result["labels"].items() if v == 1]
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


def capture(server: str, camera: int, interval: float, out: Path, history: int) -> None:
    cap = cv2.VideoCapture(camera, cv2.CAP_DSHOW if os.name == "nt" else cv2.CAP_ANY)
    if not cap.isOpened():
        raise SystemExit(f"Could not open camera {camera}")

    session = out / datetime.now().strftime("%Y%m%d_%H%M%S")
    images = session / "images"
    images.mkdir(parents=True)

    # Gemma is slower than the camera, so labeling runs in its own thread.
    jobs: queue.Queue[Path | None] = queue.Queue()
    failures = []

    def worker() -> None:
        while (path := jobs.get()) is not None:
            if not label_image(server, session, path, history):
                failures.append(path)

    thread = threading.Thread(target=worker, daemon=True)
    thread.start()

    print(__doc__.strip().splitlines()[-1])
    capturing, has_neutral, count, next_shot = False, False, 0, 0.0
    try:
        while True:
            ok, frame = cap.read()
            if not ok:
                print("Camera stopped sending frames")
                break

            now = time.monotonic()
            if capturing and now >= next_shot:
                path = images / f"{datetime.now():%H%M%S_%f}.jpg"
                cv2.imwrite(str(path), frame)
                jobs.put(path)
                count += 1
                next_shot = now + interval

            view = cv2.flip(frame, 1)  # mirror the preview only, never saved images
            status = (
                f"{'CAPTURING' if capturing else 'PAUSED'}  saved {count}  waiting {jobs.qsize()}"
                f"  neutral {'set' if has_neutral else 'NOT SET (press N)'}"
            )
            color = (0, 0, 255) if capturing else (0, 200, 0)
            cv2.putText(view, status, (10, 28), cv2.FONT_HERSHEY_SIMPLEX, 0.6, color, 2)
            cv2.imshow("Unslouch auto label", view)

            key = cv2.waitKey(1) & 0xFF
            if key == ord("q"):
                break
            if key == ord(" "):
                capturing, next_shot = not capturing, 0.0
            if key == ord("n"):
                if count:
                    print("Neutral is fixed once capturing has started. Restart to change it.")
                else:
                    cv2.imwrite(str(session / "neutral.jpg"), frame)
                    has_neutral = True
    finally:
        cap.release()
        cv2.destroyAllWindows()

    if jobs.qsize():
        print(f"Finishing {jobs.qsize()} waiting image(s). Ctrl+C to leave them for later.")
    jobs.put(None)
    try:
        while thread.is_alive():
            thread.join(0.5)
    except KeyboardInterrupt:
        print("Stopped early.")
        failures.append(session)
    print(f"Saved in {session}")
    if failures:
        print(f"Some images are unlabeled. Use --label-only {session}"
              + (f" --history {history}" if history else ""))


def main() -> None:
    parser = argparse.ArgumentParser(
        description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter
    )
    parser.add_argument("--server", default=os.environ.get("UNSLOUCH_GEMMA_URL"))
    parser.add_argument("--camera", type=int, default=0)
    parser.add_argument("--interval", type=float, default=2.0, help="seconds between captures")
    parser.add_argument("--history", type=int, default=0, help="earlier photos to show Gemma")
    parser.add_argument("--out", type=Path, default=Path(__file__).parents[1] / "data")
    parser.add_argument("--label-only", type=Path, metavar="SESSION")
    args = parser.parse_args()

    if args.history < 0:
        parser.error("--history cannot be negative")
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
        capture(server, args.camera, args.interval, args.out, args.history)


if __name__ == "__main__":
    main()
