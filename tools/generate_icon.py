from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter


def rounded_mask(size, radius):
    mask = Image.new("L", size, 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, size[0] - 1, size[1] - 1), radius, fill=255)
    return mask


def make_icon():
    n = 1024
    # Warm terracotta gradient inside a rounded-square tile.
    gradient = Image.new("RGBA", (n, n))
    pixels = gradient.load()
    start = (218, 126, 94)
    end = (181, 78, 55)
    for y in range(n):
        for x in range(n):
            t = min(1.0, max(0.0, (x * 0.36 + y * 0.64) / n))
            pixels[x, y] = (
                int(start[0] + (end[0] - start[0]) * t),
                int(start[1] + (end[1] - start[1]) * t),
                int(start[2] + (end[2] - start[2]) * t),
                255,
            )
    gradient.putalpha(rounded_mask((n, n), 224))

    # Soft light bloom in the upper-left, clipped by the tile.
    glow = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    ImageDraw.Draw(glow).ellipse((-180, -250, 680, 510), fill=(255, 226, 202, 72))
    glow = glow.filter(ImageFilter.GaussianBlur(90))
    tile = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    tile.alpha_composite(glow)
    gradient = Image.alpha_composite(gradient, Image.composite(tile, Image.new("RGBA", (n, n), (0, 0, 0, 0)), rounded_mask((n, n), 224)))

    # Draw the planner at 2x for crisp edges, then reduce.
    s = 2
    canvas = Image.new("RGBA", (n * s, n * s), (0, 0, 0, 0))
    d = ImageDraw.Draw(canvas)
    def box(x, y, w, h):
        return (x * s, y * s, (x + w) * s, (y + h) * s)

    # Ground shadow under the page.
    shadow = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    ImageDraw.Draw(shadow).rounded_rectangle(box(210, 330, 604, 508), 82 * s, fill=(86, 32, 20, 95))
    shadow = shadow.filter(ImageFilter.GaussianBlur(30 * s))
    canvas.alpha_composite(shadow)

    # Binder loops behind the page.
    for x in (328, 652):
        d.rounded_rectangle(box(x - 12, 224, 68, 150), 34 * s, fill=(143, 54, 35, 130))
        d.rounded_rectangle(box(x, 214, 48, 146), 24 * s, fill=(255, 242, 230, 255))

    # Paper page and its warm header band.
    page = Image.new("RGBA", canvas.size, (0, 0, 0, 0))
    pd = ImageDraw.Draw(page)
    pd.rounded_rectangle(box(208, 294, 608, 516), 68 * s, fill=(255, 250, 242, 255))
    pd.rounded_rectangle(box(208, 294, 608, 150), 68 * s, fill=(247, 221, 201, 255))
    pd.rectangle(box(208, 390, 608, 54), fill=(247, 221, 201, 255))
    # Subtle separator below the header.
    pd.rectangle(box(208, 443, 608, 5), fill=(232, 192, 171, 255))
    canvas.alpha_composite(page)

    # Planner cells, three rows of small rounded blocks.
    rows_y = (500, 590, 680)
    cols_x = (278, 402, 526, 650)
    for r, y in enumerate(rows_y):
        for c, x in enumerate(cols_x):
            if r == 1 and c == 2:
                continue
            shade = (238, 216, 201, 255) if r != 0 else (244, 227, 214, 255)
            d.rounded_rectangle(box(x, y, 94, 60), 22 * s, fill=shade)

    # The highlighted "done" day.
    d.rounded_rectangle(box(526, 590, 94, 60), 22 * s, fill=(207, 109, 80, 255))
    check = [(548, 621), (566, 638), (601, 605)]
    d.line([(x * s, y * s) for x, y in check], fill=(255, 251, 245, 255), width=11 * s, joint="curve")
    # Round the ends of the check stroke.
    for x, y in check:
        rad = 5.5 * s
        d.ellipse((x * s - rad, y * s - rad, x * s + rad, y * s + rad), fill=(255, 251, 245, 255))

    canvas = canvas.resize((n, n), Image.Resampling.LANCZOS)
    gradient.alpha_composite(canvas)

    assets = Path(__file__).resolve().parent.parent / "Assets"
    assets.mkdir(parents=True, exist_ok=True)
    gradient.resize((256, 256), Image.Resampling.LANCZOS).save(assets / "App-preview.png")
    gradient.save(assets / "App.ico", format="ICO", sizes=[(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)])


if __name__ == "__main__":
    make_icon()
