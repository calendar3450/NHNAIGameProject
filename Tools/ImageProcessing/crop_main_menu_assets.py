from pathlib import Path

from PIL import Image


PROJECT_ROOT = Path(__file__).resolve().parents[2]
SOURCE_DIR = PROJECT_ROOT / "Assets" / "Art" / "UI" / "MainMenu" / "Source"
PROCESSED_DIR = PROJECT_ROOT / "Assets" / "Art" / "UI" / "MainMenu" / "Processed"


ALPHA_THRESHOLD = 8


def alpha_bounds(image: Image.Image) -> tuple[int, int, int, int]:
    rgba = image.convert("RGBA")
    mask = rgba.getchannel("A").point(
        lambda alpha: 255 if alpha >= ALPHA_THRESHOLD else 0
    )
    bounds = mask.getbbox()
    if bounds is None:
        raise ValueError(
            f"Image has no pixels with alpha >= {ALPHA_THRESHOLD}."
        )
    return bounds


def crop_title() -> None:
    source = Image.open(SOURCE_DIR / "ArcanaTriggerTitle.png").convert("RGBA")
    left, top, right, bottom = alpha_bounds(source)
    margin = 48
    crop_box = (
        max(0, left - margin),
        max(0, top - margin),
        min(source.width, right + margin),
        min(source.height, bottom + margin),
    )
    source.crop(crop_box).save(PROCESSED_DIR / "ArcanaTriggerTitle.png", "PNG")


def crop_buttons() -> None:
    names = ("StartButton.png", "QuitButton.png")
    sources = {
        name: Image.open(SOURCE_DIR / name).convert("RGBA") for name in names
    }
    bounds = {name: alpha_bounds(image) for name, image in sources.items()}
    content_width = max(right - left for left, _, right, _ in bounds.values())
    content_height = max(bottom - top for _, top, _, bottom in bounds.values())
    margin = 32
    output_size = (content_width + margin * 2, content_height + margin * 2)

    for name, source in sources.items():
        left, top, right, bottom = bounds[name]
        content = source.crop((left, top, right, bottom))
        output = Image.new("RGBA", output_size, (0, 0, 0, 0))
        offset = (
            margin + (content_width - content.width) // 2,
            margin + (content_height - content.height) // 2,
        )
        output.alpha_composite(content, offset)
        output.save(PROCESSED_DIR / name, "PNG")


def main() -> None:
    PROCESSED_DIR.mkdir(parents=True, exist_ok=True)
    crop_title()
    crop_buttons()

    for path in sorted(PROCESSED_DIR.glob("*.png")):
        with Image.open(path) as image:
            alpha_extrema = image.getchannel("A").getextrema()
            print(f"{path.name}: {image.width}x{image.height}, {image.mode}, alpha={alpha_extrema}")


if __name__ == "__main__":
    main()
