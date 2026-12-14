# -*- coding: utf-8 -*-
import argparse
import json
import sys
from pathlib import Path

from PIL import Image, ImageChops


def compare_images(reference_path, actual_path, output_path, threshold):
    with Image.open(reference_path) as reference_image:
        reference = reference_image.convert("RGB")
    with Image.open(actual_path) as actual_image:
        actual = actual_image.convert("RGB")

    if reference.size != actual.size:
        raise ValueError(
            f"截图尺寸不同：基准 {reference.width}x{reference.height}，"
            f"当前 {actual.width}x{actual.height}"
        )

    channel_differences = ImageChops.difference(reference, actual).split()
    maximum_difference = ImageChops.lighter(
        ImageChops.lighter(channel_differences[0], channel_differences[1]),
        channel_differences[2],
    )
    changed_pixels = maximum_difference.point(lambda value: 255 if value > threshold else 0)
    changed_count = changed_pixels.histogram()[255]
    total_pixels = reference.width * reference.height
    bounds = changed_pixels.getbbox()

    dimmed_actual = Image.blend(actual, Image.new("RGB", actual.size, "black"), 0.45)
    highlighted = Image.new("RGB", actual.size, (255, 0, 190))
    output = Path(output_path)
    output.parent.mkdir(parents=True, exist_ok=True)
    Image.composite(highlighted, dimmed_actual, changed_pixels).save(output)

    return {
        "reference": str(Path(reference_path)),
        "actual": str(Path(actual_path)),
        "diff": str(Path(output_path)),
        "width": reference.width,
        "height": reference.height,
        "threshold": threshold,
        "changedPixels": changed_count,
        "changedPercent": round(changed_count / total_pixels * 100, 4),
        "changedBounds": list(bounds) if bounds else None,
    }


def main():
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")

    parser = argparse.ArgumentParser(description="生成 WPF 页面截图的像素差异图。")
    parser.add_argument("--reference", required=True, help="基准 PNG 路径")
    parser.add_argument("--actual", required=True, help="当前 PNG 路径")
    parser.add_argument("--output", required=True, help="差异图 PNG 输出路径")
    parser.add_argument("--threshold", type=int, default=24,
                        help="单通道像素差异阈值，默认 24")
    args = parser.parse_args()

    if not 0 <= args.threshold <= 255:
        parser.error("--threshold 必须在 0 到 255 之间")

    result = compare_images(args.reference, args.actual, args.output, args.threshold)
    print(json.dumps(result, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    main()
