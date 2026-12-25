"""Train LightGBM on the photos you accepted in auto_label.py.

    python training/train.py

Uses every session in data/ that has a neutral photo, and only labels a person accepted.
Saves the model to models/posture.json. Run it again whenever you have more photos.
"""
import json
import sys
from pathlib import Path

import cv2
import lightgbm as lgb
import mediapipe as mp
import numpy as np

ROOT = Path(__file__).parents[1]
sys.path.insert(0, str(ROOT / "service"))
from posture import FEATURES, MODEL, MODEL_URL, POSTURE_MODEL, features, measure  # noqa: E402

# Very small trees, because there are few photos. Raise min_data_in_leaf with more data.
PARAMS = {
    "objective": "binary",
    "num_leaves": 3,
    "min_data_in_leaf": 1,
    "min_data_in_bin": 1,
    "min_sum_hessian_in_leaf": 0,
    "learning_rate": 0.1,
    "verbose": -1,
    "seed": 0,
    "deterministic": True,
    "num_threads": 1,
}
ROUNDS = 30


def read_photo(landmarker, path: Path) -> dict[str, float] | None:
    """Posture numbers for one photo, or None if head and shoulders are not clear."""
    img = cv2.imread(str(path))
    if img is None:
        return None
    rgb = cv2.cvtColor(img, cv2.COLOR_BGR2RGB)
    result = landmarker.detect(mp.Image(mp.ImageFormat.SRGB, rgb))
    if not result.pose_landmarks:
        return None
    height, width = img.shape[:2]
    return measure(result.pose_landmarks[0], result.pose_world_landmarks[0], width, height)


def load_photos(landmarker, data: Path) -> tuple[list[list[float]], list[dict], int]:
    """Features and labels of all accepted photos, and how many could not be measured."""
    x, y, skipped = [], [], 0
    for labels_file in sorted(data.glob("*/labels_v2.jsonl")):
        lines = labels_file.read_text(encoding="utf-8").splitlines()
        rows = [row for row in map(json.loads, filter(None, lines)) if row["reviewed"]]
        if not rows:
            continue
        neutral = read_photo(landmarker, labels_file.parent / "neutral.jpg")
        if neutral is None:
            print(f"{labels_file.parent.name}: neutral photo missing or not clear, skipped")
            skipped += len(rows)
            continue
        for row in rows:
            values = read_photo(landmarker, labels_file.parent / "images" / row["image"])
            if values is None:
                skipped += 1
                continue
            x.append(features(values, neutral))
            y.append(row["labels"])
    return x, y, skipped


def train(x: np.ndarray, y: np.ndarray) -> lgb.Booster:
    return lgb.train(PARAMS, lgb.Dataset(x, y, feature_name=list(FEATURES)), ROUNDS)


def correct_when_left_out(x: np.ndarray, y: np.ndarray) -> int:
    """Hide each photo in turn, train on the others, and count the right answers."""
    right = 0
    for i in range(len(y)):
        rest = np.arange(len(y)) != i
        if len(set(y[rest])) == 2:
            guess = train(x[rest], y[rest]).predict(x[i : i + 1])[0] >= 0.5
        else:
            guess = y[rest][0]
        right += bool(guess) == bool(y[i])
    return right


def main() -> None:
    if not MODEL.exists():
        raise SystemExit(f"Model missing. Download {MODEL_URL}\nto {MODEL}")
    options = mp.tasks.vision.PoseLandmarkerOptions(
        base_options=mp.tasks.BaseOptions(model_asset_path=str(MODEL))
    )
    with mp.tasks.vision.PoseLandmarker.create_from_options(options) as landmarker:
        rows, labels, skipped = load_photos(landmarker, ROOT / "data")
    print(f"{len(rows)} photo(s) used, {skipped} skipped (head and both shoulders not clear)")
    if not rows:
        raise SystemExit("Nothing to train on. Accept some photos in auto_label.py first.")

    models = {}
    print(f"\n{'posture':<20}{'yes':>5}{'no':>5}{'model right':>14}{'always same answer':>21}")
    for name in labels[0]:
        known = [i for i, label in enumerate(labels) if label[name] is not None]
        x = np.array([rows[i] for i in known])
        y = np.array([labels[i][name] for i in known])
        yes, no = int(sum(y)), len(y) - int(sum(y))
        if not yes or not no:
            print(f"{name:<20}{yes:>5}{no:>5}   not trained, needs photos with and without it")
            continue
        right = correct_when_left_out(x, y)
        print(f"{name:<20}{yes:>5}{no:>5}{f'{right}/{len(y)}':>14}{f'{max(yes, no)}/{len(y)}':>21}")
        models[name] = train(x, y).model_to_string()

    if not models:
        raise SystemExit("No posture could be trained yet.")
    POSTURE_MODEL.write_text(
        json.dumps({"features": list(FEATURES), "photos": len(rows), "models": models}),
        encoding="utf-8",
    )
    print(f"\nSaved {POSTURE_MODEL}")
    if len(rows) < 100:
        print("With this few photos the model is only a demo.")


if __name__ == "__main__":
    main()
