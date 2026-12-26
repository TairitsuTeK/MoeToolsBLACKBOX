"""生成萌站工坊的应用图标（PNG + ICO）。

用法：python scripts/generate_icons.py
依赖：Pillow（pip install pillow）

图标设计：水色渐变圆角方块 + 中心白色四角星芒 + 两颗小星芒。
"""

import math
from pathlib import Path

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parent.parent
ICONS_DIR = ROOT / "src-tauri" / "icons"

SIZE = 512  # 最终尺寸
SS = 2  # 超采样倍数（先画 1024 再缩小，边缘更平滑）
W = SIZE * SS

COLOR_START = (53, 183, 216)  # #35b7d8（水色）
COLOR_END = (107, 144, 248)  # #6b90f8（空色）


def lerp_color(a, b, t):
    return tuple(round(a[i] + (b[i] - a[i]) * t) for i in range(3))


def draw_sparkle(draw: ImageDraw.ImageDraw, cx, cy, radius, fill, waist=0.26, rotation=0.0):
    """画一个四角星芒：四个尖角之间用向中心凹进的曲线连接。"""
    tips = []
    for i in range(4):
        angle = rotation - math.pi / 2 + math.pi * i / 2
        tips.append((cx + math.cos(angle) * radius, cy + math.sin(angle) * radius))

    points = []
    for i in range(4):
        x0, y0 = tips[i]
        x1, y1 = tips[(i + 1) % 4]
        mx, my = (x0 + x1) / 2, (y0 + y1) / 2
        # 控制点向中心收缩，形成内凹的弧线
        ctrl_x = cx + (mx - cx) * (0.55 + waist)
        ctrl_y = cy + (my - cy) * (0.55 + waist)
        for step in range(12):
            t = step / 12
            bx = (1 - t) ** 2 * x0 + 2 * (1 - t) * t * ctrl_x + t**2 * x1
            by = (1 - t) ** 2 * y0 + 2 * (1 - t) * t * ctrl_y + t**2 * y1
            points.append((bx, by))
    draw.polygon(points, fill=fill)


def make_icon() -> Image.Image:
    # 1) 对角线渐变背景
    img = Image.new("RGBA", (W, W), (0, 0, 0, 0))
    px = img.load()
    denom = 2 * W - 2
    for y in range(W):
        for x in range(W):
            t = (x + y) / denom
            r, g, b = lerp_color(COLOR_START, COLOR_END, t)
            px[x, y] = (r, g, b, 255)

    # 2) 圆角矩形遮罩
    mask = Image.new("L", (W, W), 0)
    ImageDraw.Draw(mask).rounded_rectangle(
        [0, 0, W - 1, W - 1], radius=int(W * 0.235), fill=255
    )
    img.putalpha(mask)

    draw = ImageDraw.Draw(img)
    # 3) 中心大星芒 + 两颗小星芒 + 点缀圆点
    draw_sparkle(draw, W * 0.5, W * 0.52, W * 0.34, (255, 255, 255, 255), waist=0.24)
    draw_sparkle(draw, W * 0.74, W * 0.25, W * 0.09, (255, 255, 255, 238), waist=0.28)
    draw_sparkle(draw, W * 0.235, W * 0.75, W * 0.062, (255, 255, 255, 205), waist=0.28)
    r = W * 0.022
    draw.ellipse([W * 0.235 - r, W * 0.235 - r, W * 0.235 + r, W * 0.235 + r], fill=(255, 255, 255, 175))

    return img.resize((SIZE, SIZE), Image.LANCZOS)


def main() -> None:
    ICONS_DIR.mkdir(parents=True, exist_ok=True)
    icon = make_icon()
    icon.save(ICONS_DIR / "icon.png")
    icon.resize((32, 32), Image.LANCZOS).save(ICONS_DIR / "32x32.png")
    icon.resize((128, 128), Image.LANCZOS).save(ICONS_DIR / "128x128.png")
    icon.resize((256, 256), Image.LANCZOS).save(ICONS_DIR / "128x128@2x.png")
    icon.save(
        ICONS_DIR / "icon.ico",
        format="ICO",
        sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)],
    )
    print("icons written to", ICONS_DIR)


if __name__ == "__main__":
    main()
