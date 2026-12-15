# Wallpaper contoh untuk gambar pratinjau: pegunungan saat fajar, bukan gradien ungu.
import numpy as np
from PIL import Image, ImageFilter
import sys
W, H = 2560, 1440
rng = np.random.default_rng(7)
y = np.linspace(0, 1, H)[:, None]
x = np.linspace(0, 1, W)[None, :]
# Langit: biru abu di atas, kabut hangat di dekat cakrawala, matahari tertutup kabut di kanan.
top = np.array([38, 52, 70]); mid = np.array([120, 136, 150]); hor = np.array([226, 196, 160])
t = np.clip(y / 0.62, 0, 1)
sky = np.where(t[..., None] < 0.6, top + (mid - top) * (t[..., None] / 0.6), mid + (hor - mid) * ((t[..., None] - 0.6) / 0.4))
sky = np.broadcast_to(sky, (H, W, 3)).copy()
sun = np.exp(-(((x - 0.68) / 0.22) ** 2 + ((y - 0.6) / 0.12) ** 2))
sky += sun[..., None] * np.array([40, 26, 6])

def ridge(base, amp, rough, seed):
    r = np.random.default_rng(seed)
    n = np.zeros(W)
    for o in range(7):
        f = 2 ** o * 3
        ph = r.uniform(0, 2 * np.pi, 3)
        xs = np.linspace(0, 1, W)
        n += (np.sin(xs * f * np.pi + ph[0]) + 0.5 * np.sin(xs * f * 2.3 * np.pi + ph[1])) * amp / (rough ** o)
    return base - n

img = sky
layers = [
    (0.58, 0.05, 1.7, 1, np.array([132, 140, 150]), 0.0),
    (0.66, 0.06, 1.8, 2, np.array([92, 104, 116]), 0.0),
    (0.75, 0.07, 1.9, 3, np.array([58, 70, 82]), 0.0),
    (0.86, 0.06, 2.0, 4, np.array([30, 38, 46]), 0.0),
    (0.97, 0.05, 2.1, 5, np.array([14, 18, 22]), 0.0),
]
for base, amp, rough, seed, col, _ in layers:
    edge = ridge(base, amp, rough, seed)[None, :]
    mask = (y > edge).astype(float)
    # Kabut: bagian bawah tiap lapisan sedikit lebih gelap.
    shade = np.clip((y - edge) / 0.25, 0, 1)[..., None]
    c = col * (1 - 0.25 * shade)
    img = img * (1 - mask[..., None]) + c * mask[..., None]
img += rng.normal(0, 3.2, img.shape)
im = Image.fromarray(np.clip(img, 0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.6))
im.save(sys.argv[1])
