"""Compose Luma's own WPF renders, without capturing the Windows desktop."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter

root = Path(__file__).resolve().parents[1]
checks = root / 'obj' / 'check'


def load(name):
    return Image.open(checks / (name + '.png')).convert('RGBA')


bar = load('LiveBar')
size = (bar.width, round(bar.width * 9 / 16))
scene = load('Orbit').resize(size, Image.Resampling.LANCZOS)
scene.alpha_composite(bar, (0, scene.height - bar.height))
home = load('Home')
menu = scene.copy()
menu.alpha_composite(home, (1, menu.height - bar.height - home.height + 4))
menu.convert('RGB').save(root / 'Pratinjau.jpg', quality=94, subsampling=0)

files = load('Files')
x, y = (scene.width - files.width)//2, (scene.height - bar.height - files.height)//2
mask = Image.new('L', files.size)
ImageDraw.Draw(mask).rounded_rectangle((0, 0, files.width-1, files.height-1), 10, fill=255)
files.putalpha(mask)
shadow = Image.new('RGBA', scene.size)
shadow.paste((0, 0, 0, 140), (x, y+8, x+files.width, y+8+files.height))
scene.alpha_composite(shadow.filter(ImageFilter.GaussianBlur(18)))
scene.alpha_composite(files, (x, y))
scene.convert('RGB').save(root / 'Pratinjau Files.jpg', quality=94, subsampling=0)
