"""生成萌站工坊（WPF 桌面版）的应用图标 desktop/MoeSiteStudio/Assets/app.ico。

用法：
    python scripts/generate_app_icon.py
    python scripts/generate_app_icon.py --png preview.png   # 同时导出一张 512px PNG 预览

依赖：Pillow（pip install pillow）

新图标设计：水色 → 空色渐变圆角方块 + 白色「云朵星灵」（带笑脸与腮红）+ 右上角暖色四角星芒 + 点缀小星芒。
"""

from __future__ import annotations

import argparse
import math
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parent.parent
OUT_ICO = ROOT / "desktop" / "MoeSiteStudio" / "Assets" / "app.ico"

SIZE = 512
SS = 2
W = SIZE * SS

COLOR_START = (53, 183, 216)   # #35b7d8（水色）
COLOR_END = (107, 144, 248)    # #6b90f8（空色）
EYE_COLOR = (38, 74, 118, 255)
BLUSH_COLOR = (255, 138, 174, 150)
STAR_COLOR = (255, 248, 200, 255)


def lerp(a: float, b: float, t: float) -> float:
    return a + (b - a) * t


def diagonal_gradient(size: int, c1, c2) -> Image.Image:
    img = Image.new("RGBA", (size, size))
    px = img.load()
    denom = 2 * size - 2
    for y in range(size):
        for x in range(size):
            t = (x + y) / denom
            px[x, y] = (
                round(lerp(c1[0], c2[0], t)),
                round(lerp(c1[1], c2[1], t)),
                round(lerp(c1[2], c2[2], t)),
                255,
            )
    return img


def draw_sparkle(draw: ImageDraw.ImageDraw, cx: float, cy: float, radius: float, fill, pinch: float = 0.36, rotation: float = 0.0) -> None:
    """画四角星芒：四个尖角之间用向中心凹进的二次贝塞尔曲线连接。"""
    tips = []
    for i in range(4):
        angle = rotation - math.pi / 2 + math.pi * i / 2
        tips.append((cx + math.cos(angle) * radius, cy + math.sin(angle) * radius))
    points = []
    for i in range(4):
        x0, y0 = tips[i]
        x1, y1 = tips[(i + 1) % 4]
        mx, my = (x0 + x1) / 2, (y0 + y1) / 2
        ctrl_x = cx + (mx - cx) * pinch
        ctrl_y = cy + (my - cy) * pinch
        for step in range(14):
            t = step / 14
            bx = (1 - t) ** 2 * x0 + 2 * (1 - t) * t * ctrl_x + t**2 * x1
            by = (1 - t) ** 2 * y0 + 2 * (1 - t) * t * ctrl_y + t**2 * y1
            points.append((bx, by))
    draw.polygon(points, fill=fill)


def blurred_layer(layer: Image.Image, radius: float, mask: Image.Image | None = None) -> Image.Image:
    layer = layer.filter(ImageFilter.GaussianBlur(radius))
    if mask is not None:
        r, g, b, a = layer.split()
        a = ImageChops.multiply(a, mask)
        layer = Image.merge("RGBA", (r, g, b, a))
    return layer


def make_icon() -> Image.Image:
    canvas = Image.new("RGBA", (W, W), (0, 0, 0, 0))

    # 1) 圆角方块遮罩 + 水色→空色渐变背景
    mask = Image.new("L", (W, W), 0)
    ImageDraw.Draw(mask).rounded_rectangle([0, 0, W - 1, W - 1], radius=int(W * 0.235), fill=255)
    grad = diagonal_gradient(W // 2, COLOR_START, COLOR_END).resize((W, W), Image.BICUBIC)
    grad.putalpha(mask)
    canvas.alpha_composite(grad)

    # 2) 左上柔光 + 右下淡阴影，增加立体感
    highlight = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    ImageDraw.Draw(highlight).ellipse([-0.28 * W, -0.34 * W, 0.56 * W, 0.50 * W], fill=(255, 255, 255, 74))
    canvas.alpha_composite(blurred_layer(highlight, W * 0.11, mask))
    shade = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    ImageDraw.Draw(shade).ellipse([0.30 * W, 0.56 * W, 1.18 * W, 1.28 * W], fill=(18, 38, 88, 78))
    canvas.alpha_composite(blurred_layer(shade, W * 0.12, mask))

    # 3) 云朵投影 + 云朵轮廓遮罩
    cloud_mask = Image.new("L", (W, W), 0)
    dc = ImageDraw.Draw(cloud_mask)
    dc.rounded_rectangle([0.215 * W, 0.585 * W, 0.785 * W, 0.755 * W], radius=0.088 * W, fill=255)
    dc.ellipse([0.195 * W, 0.490 * W, 0.435 * W, 0.705 * W], fill=255)
    dc.ellipse([0.300 * W, 0.385 * W, 0.575 * W, 0.665 * W], fill=255)
    dc.ellipse([0.450 * W, 0.355 * W, 0.735 * W, 0.645 * W], fill=255)
    dc.ellipse([0.600 * W, 0.470 * W, 0.805 * W, 0.695 * W], fill=255)

    shadow = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    shadow_alpha = ImageChops.offset(cloud_mask, 0, int(0.022 * W))
    shadow.paste((26, 58, 120, 96), mask=shadow_alpha)
    canvas.alpha_composite(blurred_layer(shadow, W * 0.018, mask))

    # 4) 云朵本体（白色 → 淡蓝白 的柔和渐变）
    cloud_fill = Image.new("RGBA", (W, W), (0, 0, 0, 255))
    cf = cloud_fill.load()
    for y in range(W):
        t = min(1.0, max(0.0, (y - 0.33 * W) / (0.44 * W)))
        col = (
            round(lerp(255, 232, t)),
            round(lerp(255, 244, t)),
            round(255),
        )
        for x in range(W):
            cf[x, y] = (col[0], col[1], col[2], 255)
    cloud_fill.putalpha(cloud_mask)
    canvas.alpha_composite(cloud_fill)

    # 5) 云朵星灵的表情：闭眼微笑 + 腮红 + 小嘴
    face = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    df = ImageDraw.Draw(face)
    eye_w = int(0.017 * W)
    for ex in (0.425, 0.575):
        cx, cy = ex * W, 0.625 * W
        rx, ry = 0.038 * W, 0.034 * W
        df.arc([cx - rx, cy - ry, cx + rx, cy + ry], start=196, end=344, fill=EYE_COLOR, width=eye_w)
    df.arc([0.470 * W, 0.640 * W, 0.530 * W, 0.693 * W], start=18, end=162, fill=EYE_COLOR, width=int(0.012 * W))
    canvas.alpha_composite(face)
    blush = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    db = ImageDraw.Draw(blush)
    for bx in (0.330, 0.670):
        cx, cy = bx * W, 0.676 * W
        rx, ry = 0.038 * W, 0.024 * W
        db.ellipse([cx - rx, cy - ry, cx + rx, cy + ry], fill=BLUSH_COLOR)
    canvas.alpha_composite(blurred_layer(blush, W * 0.004))

    # 6) 右上角大星芒（暖黄光晕 + 亮白星体）+ 小星芒点缀
    star_glow = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    draw_sparkle(ImageDraw.Draw(star_glow), 0.742 * W, 0.250 * W, 0.190 * W, (255, 224, 130, 190), pinch=0.40)
    canvas.alpha_composite(blurred_layer(star_glow, W * 0.030))
    stars = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    ds = ImageDraw.Draw(stars)
    draw_sparkle(ds, 0.742 * W, 0.250 * W, 0.146 * W, STAR_COLOR, pinch=0.30)
    draw_sparkle(ds, 0.742 * W, 0.250 * W, 0.074 * W, (255, 255, 255, 235), pinch=0.34)
    draw_sparkle(ds, 0.208 * W, 0.300 * W, 0.066 * W, (255, 255, 255, 232), pinch=0.32)
    draw_sparkle(ds, 0.790 * W, 0.690 * W, 0.050 * W, (255, 255, 255, 205), pinch=0.34)
    ds.ellipse([0.238 * W, 0.790 * W, 0.262 * W, 0.814 * W], fill=(255, 255, 255, 165))
    ds.ellipse([0.760 * W, 0.115 * W, 0.780 * W, 0.135 * W], fill=(255, 255, 255, 150))
    canvas.alpha_composite(stars)

    return canvas.resize((SIZE, SIZE), Image.LANCZOS)


def main() -> None:
    parser = argparse.ArgumentParser(description="生成萌站工坊应用图标 app.ico")
    parser.add_argument("--png", default="", help="可选：同时输出一张 512px PNG 预览到指定路径")
    args = parser.parse_args()

    icon = make_icon()
    OUT_ICO.parent.mkdir(parents=True, exist_ok=True)
    icon.save(
        OUT_ICO,
        format="ICO",
        sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)],
    )
    if args.png:
        icon.save(args.png)
    print("wrote", OUT_ICO)


if __name__ == "__main__":
    main()

