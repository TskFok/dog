from __future__ import annotations

import pathlib
import shutil

import tensorflow as tf
import tensorflow_hub as hub


ROOT = pathlib.Path(__file__).resolve().parents[1]
BUILD_DIR = ROOT / "build"
SAVED_MODEL_DIR = BUILD_DIR / "yamnet_saved_model"
MODELS_DIR = ROOT / "models"


def main() -> None:
    MODELS_DIR.mkdir(exist_ok=True)
    BUILD_DIR.mkdir(exist_ok=True)

    model = hub.load("https://tfhub.dev/google/yamnet/1")

    if SAVED_MODEL_DIR.exists():
        shutil.rmtree(SAVED_MODEL_DIR)

    tf.saved_model.save(
        model,
        str(SAVED_MODEL_DIR),
        signatures=model.signatures["serving_default"],
    )

    class_map_path = pathlib.Path(model.class_map_path().numpy().decode("utf-8"))
    shutil.copyfile(class_map_path, MODELS_DIR / "class_map.csv")

    print(f"SavedModel: {SAVED_MODEL_DIR}")
    print(f"Class map: {MODELS_DIR / 'class_map.csv'}")


if __name__ == "__main__":
    main()
