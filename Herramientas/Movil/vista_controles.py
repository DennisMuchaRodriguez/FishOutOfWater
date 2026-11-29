"""Vista previa de los controles táctiles en un celular 20:9 (2400 x 1080).

Usa las mismas posiciones y tamaños que Assets/Scritps/Mobile/TouchControls.cs (en unidades de 720 de alto) y dibuja
encima, aproximado, el HUD del casco (arcos de munición y misión, medidores de arriba) para ver que no se tapen.
Si cambias la distribución de los botones en TouchControls.cs, cambia aquí los mismos números.

    python3 Herramientas/Movil/vista_controles.py            (desde la raíz del proyecto)
"""
import os
import sys
from PIL import Image, ImageDraw, ImageFilter, ImageFont
W, H = 2400, 1080
u = H / 720.0
bg = Image.open('Itch/fondo_1920x1080.jpg').convert('RGBA')
# recorta a 20:9
sc = max(W / bg.width, H / bg.height)
bg = bg.resize((int(bg.width * sc), int(bg.height * sc)), Image.LANCZOS)
x0 = (bg.width - W) // 2; y0 = (bg.height - H) // 2
img = bg.crop((x0, y0, x0 + W, y0 + H))
d = ImageDraw.Draw(img, 'RGBA')
def P(x, y):  # coordenadas de Unity (y arriba) a imagen
    return (x, H - y)
try:
    font = ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf', int(12 * u))
    fontb = ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf', int(15 * u))
except Exception:
    font = fontb = ImageFont.load_default()
ACC = (64, 184, 255); ORA = (255, 122, 47); YEL = (255, 200, 64); PUR = (150, 120, 240); GRN = (70, 235, 190); DEEP = (33, 97, 255); CRE = (232, 244, 255); RED = (255, 51, 36)
INK = (2, 5, 15)
def circle(c, r, fill=None, outline=None, width=1):
    x, y = P(*c)
    d.ellipse([x - r, y - r, x + r, y + r], fill=fill, outline=outline, width=width)
def button(cx, cy, r, color, icon, label, fill_frac=None):
    circle((cx, cy), r, fill=INK + (115,))
    circle((cx, cy), r, outline=color + (205,), width=max(2, int(r * 0.07)))
    if fill_frac is not None:
        x, y = P(cx, cy); rr = r * 0.86
        d.arc([x - rr, y - rr, x + rr, y + rr], -90, -90 + 360 * fill_frac, fill=color + (240,), width=max(2, int(r * 0.06)))
    ic = Image.open('Assets/Resources/Tactil/%s.png' % icon).convert('RGBA')
    s = int(r * 2 * 0.56)
    ic = ic.resize((s, s), Image.LANCZOS)
    x, y = P(cx, cy)
    img.alpha_composite(ic, (int(x - s / 2), int(y - s / 2)))
    if label:
        tw = d.textlength(label, font=font)
        d.text((x - tw / 2, y + r + 3 * u), label, font=font, fill=CRE + (210,))
R = (W, 0)
def br(ox, oy): return (W + ox * u, oy * u)
def tl(ox, oy): return (ox * u, H + oy * u)
def tr(ox, oy): return (W + ox * u, H + oy * u)
# HUD del casco con la geometría de VisorAmmoHUD / VisorMissionHUD (lienzo Expand 800x450 -> s px por unidad)
import math
s = H / 450.0
hud = (110, 200, 255, 150)
inset = ((1 - 0.97) * (W / s) * 0.5 + 14) * s
def arc_widget(side, yoff):
    rx = W - inset if side > 0 else inset
    yc = (225 + 18 + yoff) * s
    cxa = rx - side * 300 * s
    for i in range(25):
        a = math.radians(-19 + 38 * i / 24)
        x = cxa + side * 300 * s * math.cos(a); y = yc + 300 * s * math.sin(a)
        x2 = cxa + side * (300 - 13) * s * math.cos(a); y2 = yc + (300 - 13) * s * math.sin(a)
        d.line([P(x, y), P(x2, y2)], fill=hud, width=6)
    # placa
    pxc = rx - side * 78 * s; pyc = yc - 12 * s
    a0 = P(pxc - 125 * s, pyc + 100 * s); a1 = P(pxc + 125 * s, pyc - 100 * s)
    d.rounded_rectangle([min(a0[0], a1[0]), a0[1], max(a0[0], a1[0]), a1[1]], radius=24, outline=(110, 200, 255, 70), width=2)
    return rx, yc
rx, yc = arc_widget(1, 48)
d.text(P(rx - 32 * s - 60, yc + 11 * s + 20), "60", font=fontb, fill=(230, 245, 255, 200))
circle((rx - 44 * s, yc - 72 * s), 16 * 1.45 * s, outline=(110, 200, 255, 150), width=3)    # escudo
for k in range(3):
    x = rx - 37 * s - k * 10.5 * s
    d.rectangle([P(x - 3.5 * s, yc - 45 * s + 9 * s)[0], P(0, yc - 45 * s + 9 * s)[1], P(x + 3.5 * s, 0)[0], P(0, yc - 45 * s - 9 * s)[1]], outline=(255, 90, 70, 170), width=2)
lx, lyc = arc_widget(-1, 0)
d.text(P(lx + 32 * s, lyc + 11 * s + 20), "16", font=fontb, fill=(230, 245, 255, 200))
for side in (-1, 1):
    for i in range(14):
        t = 0.55 + (0.86 - 0.55) * i / 13
        x = W / 2 + side * t * W / 2
        y = (26 + 70 * ((t - 0.55) / 0.31) ** 1.6) * (s / 2.4)
        d.rectangle([x - 9, y - 5, x + 9, y + 5], fill=hud)
# Retícula
cx, cy = W * 0.5, H * 0.5
circle((cx, cy), 22 * u, outline=CRE + (230,), width=3)
# Joystick (en uso, empujado arriba a la derecha)
sc_ = (195 * u, 160 * u)
circle(sc_, 100 * u, fill=INK + (100,))
circle(sc_, 100 * u, outline=ACC + (230,), width=4)
circle((sc_[0] + 40 * u, sc_[1] + 60 * u), 44 * u, fill=ACC + (160,))
circle((sc_[0] + 40 * u, sc_[1] + 60 * u), 18 * u, fill=CRE + (220,))
button(*br(-125, 125), 80 * u, ORA, 'Fuego', '', 0.8)
button(*br(-292, 88), 62 * u, ACC, 'Volar', 'VOLAR', 0.65)
button(*br(-283, 228), 46 * u, YEL, 'Turbo', 'TURBO', 0.65)
button(*br(-125, 262), 42 * u, PUR, 'Carga', 'CARGA')
button(*br(-432, 78), 46 * u, GRN, 'Esquivar', 'ESQUIVAR')
button(*br(-418, 200), 44 * u, DEEP, 'Bucear', 'BUCEAR')
button(*tl(52, -52), 32 * u, CRE, 'Pausa', '')
button(*tl(52, -130), 32 * u, CRE, 'Camara', '')
button(*tr(-52, -52), 34 * u, ACC, 'Arma', '')
button(*br(-440, 325), 40 * u, RED, 'Misil', 'MISIL')
d.text((sc_[0] - 90 * u, P(0, sc_[1] + 135 * u)[1]), "MUÉVETE Y GIRA", font=fontb, fill=CRE + (220,))
d.text((W * 0.62 - 190 * u, P(0, H * 0.5 + 40 * u)[1]), "ARRASTRA AQUÍ PARA APUNTAR", font=fontb, fill=CRE + (220,))
out = sys.argv[1] if len(sys.argv) > 1 else os.path.join('Herramientas', 'Movil', 'vista_controles.jpg')
img.convert('RGB').save(out, quality=90)
print('ok')
