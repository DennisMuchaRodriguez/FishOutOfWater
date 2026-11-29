"""Íconos de los controles táctiles (celular / tableta).

Dibuja en blanco sobre transparente (el juego los tiñe) y los guarda en Assets/Resources/Tactil/<Nombre>.png,
de 128 x 128. Se dibujan 8 veces más grandes y se achican, así los bordes quedan suaves.

    python3 Herramientas/Movil/iconos_tactiles.py
"""
import math
import os
from PIL import Image, ImageDraw

RAIZ = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SALIDA = os.path.join(RAIZ, "Assets", "Resources", "Tactil")
TAM = 128
SS = 8
N = TAM * SS
B = (255, 255, 255, 255)


def lienzo():
    img = Image.new("RGBA", (N, N), (0, 0, 0, 0))
    return img, ImageDraw.Draw(img)


def p(x, y):
    """De coordenadas -1..1 (y hacia arriba) a píxeles del lienzo grande."""
    return (N * 0.5 + x * N * 0.5, N * 0.5 - y * N * 0.5)


def w(v):
    return max(1, int(v * N * 0.5))


def circulo(d, cx, cy, r, ancho=None):
    x0, y0 = p(cx - r, cy + r)
    x1, y1 = p(cx + r, cy - r)
    if ancho is None:
        d.ellipse([x0, y0, x1, y1], fill=B)
    else:
        d.ellipse([x0, y0, x1, y1], outline=B, width=w(ancho))


def linea(d, pts, ancho):
    d.line([p(*q) for q in pts], fill=B, width=w(ancho), joint="curve")
    for q in (pts[0], pts[-1]):
        circulo(d, q[0], q[1], ancho * 0.5)


def poligono(d, pts):
    d.polygon([p(*q) for q in pts], fill=B)


def arco(d, cx, cy, r, a0, a1, ancho, pasos=48):
    pts = [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / pasos)),
            cy + r * math.sin(math.radians(a0 + (a1 - a0) * i / pasos))) for i in range(pasos + 1)]
    linea(d, pts, ancho)
    return pts


def gota(d, cx, cy, r):
    # Gota de agua: círculo abajo y punta arriba
    pts = []
    for i in range(61):
        a = math.radians(-90 + 360 * i / 60)
        x = math.cos(a)
        y = math.sin(a)
        if y > 0:
            k = y
            x *= (1 - k) ** 1.2
            y = y * 1.65
        pts.append((cx + x * r, cy + y * r - r * 0.25))
    poligono(d, pts)


def guardar(img, nombre):
    os.makedirs(SALIDA, exist_ok=True)
    img = img.resize((TAM, TAM), Image.LANCZOS)
    img.save(os.path.join(SALIDA, nombre + ".png"))


def fuego():
    img, d = lienzo()
    circulo(d, 0, 0, 0.62, 0.1)
    for a in (0, 90, 180, 270):
        c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
        linea(d, [(c * 0.48, s * 0.48), (c * 0.9, s * 0.9)], 0.11)
    gota(d, 0, -0.02, 0.2)
    guardar(img, "Fuego")


def volar():
    img, d = lienzo()
    # Flecha hacia arriba
    poligono(d, [(0, 0.85), (0.42, 0.38), (0.15, 0.38), (0.15, -0.05), (-0.15, -0.05), (-0.15, 0.38), (-0.42, 0.38)])
    # Llamas del propulsor
    poligono(d, [(-0.3, -0.16), (0.3, -0.16), (0.16, -0.5), (0.0, -0.85), (-0.16, -0.5)])
    poligono(d, [(-0.58, -0.22), (-0.38, -0.22), (-0.42, -0.6)])
    poligono(d, [(0.58, -0.22), (0.38, -0.22), (0.42, -0.6)])
    guardar(img, "Volar")


def turbo():
    img, d = lienzo()
    poligono(d, [(0.18, 0.9), (-0.5, -0.08), (-0.06, -0.08), (-0.2, -0.9), (0.52, 0.12), (0.08, 0.12)])
    guardar(img, "Turbo")


def bucear():
    img, d = lienzo()
    poligono(d, [(0, -0.3), (0.4, 0.12), (0.14, 0.12), (0.14, 0.82), (-0.14, 0.82), (-0.14, 0.12), (-0.4, 0.12)])
    for k, y in enumerate((-0.52, -0.78)):
        pts = [(x / 20.0 * 1.6 - 0.8, y + 0.07 * math.sin((x / 20.0) * math.pi * 3 + k)) for x in range(21)]
        linea(d, pts, 0.1)
    guardar(img, "Bucear")


def esquivar():
    img, d = lienzo()
    # Una vuelta (arco con punta) y dos flechas de lado
    pts = arco(d, 0, 0.05, 0.42, 200, 520, 0.11)
    x, y = pts[-1]
    a = math.radians(520 + 90)
    poligono(d, [(x + math.cos(a) * 0.22, y + math.sin(a) * 0.22),
                 (x + math.cos(a + 2.4) * 0.2, y + math.sin(a + 2.4) * 0.2),
                 (x + math.cos(a - 2.4) * 0.2, y + math.sin(a - 2.4) * 0.2)])
    poligono(d, [(-0.95, -0.62), (-0.62, -0.42), (-0.62, -0.82)])
    poligono(d, [(0.95, -0.62), (0.62, -0.42), (0.62, -0.82)])
    linea(d, [(-0.62, -0.62), (-0.3, -0.62)], 0.1)
    linea(d, [(0.62, -0.62), (0.3, -0.62)], 0.1)
    guardar(img, "Esquivar")


def carga():
    img, d = lienzo()
    gota(d, 0, -0.02, 0.3)
    circulo(d, 0, 0, 0.66, 0.08)
    for i in range(8):
        a = math.radians(i * 45 + 22.5)
        c, s = math.cos(a), math.sin(a)
        linea(d, [(c * 0.76, s * 0.76), (c * 0.94, s * 0.94)], 0.09)
    guardar(img, "Carga")


def arma():
    img, d = lienzo()
    circulo(d, -0.32, 0.22, 0.3, 0.09)
    circulo(d, 0.3, 0.38, 0.18, 0.08)
    circulo(d, 0.42, -0.02, 0.12, 0.07)
    # Flechas de cambio
    linea(d, [(-0.7, -0.4), (0.55, -0.4)], 0.1)
    poligono(d, [(0.85, -0.4), (0.52, -0.2), (0.52, -0.6)])
    linea(d, [(0.7, -0.75), (-0.55, -0.75)], 0.1)
    poligono(d, [(-0.85, -0.75), (-0.52, -0.55), (-0.52, -0.95)])
    guardar(img, "Arma")


def misil():
    img, d = lienzo()
    # Cohete inclinado
    ang = math.radians(45)
    def r(x, y):
        return (x * math.cos(ang) - y * math.sin(ang), x * math.sin(ang) + y * math.cos(ang))
    cuerpo = [(-0.5, -0.16), (0.32, -0.16), (0.72, 0.0), (0.32, 0.16), (-0.5, 0.16)]
    poligono(d, [r(*q) for q in cuerpo])
    poligono(d, [r(*q) for q in [(-0.5, 0.16), (-0.2, 0.16), (-0.55, 0.42)]])
    poligono(d, [r(*q) for q in [(-0.5, -0.16), (-0.2, -0.16), (-0.55, -0.42)]])
    poligono(d, [r(*q) for q in [(-0.56, -0.1), (-0.56, 0.1), (-0.9, 0.0)]])
    guardar(img, "Misil")


def camara():
    img, d = lienzo()
    x0, y0 = p(-0.78, 0.45)
    x1, y1 = p(0.78, -0.55)
    d.rounded_rectangle([x0, y0, x1, y1], radius=w(0.16), fill=B)
    poligono(d, [(-0.3, 0.45), (-0.18, 0.66), (0.18, 0.66), (0.3, 0.45)])
    circulo(d, 0, -0.05, 0.34)
    # Lente (hueco)
    x0, y0 = p(-0.22, 0.17)
    x1, y1 = p(0.22, -0.27)
    d.ellipse([x0, y0, x1, y1], fill=(0, 0, 0, 0))
    circulo(d, 0, -0.05, 0.1)
    guardar(img, "Camara")


def pausa():
    img, d = lienzo()
    for x in (-0.3, 0.3):
        x0, y0 = p(x - 0.15, 0.62)
        x1, y1 = p(x + 0.15, -0.62)
        d.rounded_rectangle([x0, y0, x1, y1], radius=w(0.06), fill=B)
    guardar(img, "Pausa")


def joystick():
    img, d = lienzo()
    circulo(d, 0, 0, 0.82, 0.08)
    circulo(d, 0, 0, 0.3)
    for a in (0, 90, 180, 270):
        c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
        q = (c * 0.62, s * 0.62)
        n = (-s, c)
        poligono(d, [(q[0] + c * 0.12, q[1] + s * 0.12), (q[0] + n[0] * 0.12, q[1] + n[1] * 0.12),
                     (q[0] - n[0] * 0.12, q[1] - n[1] * 0.12)])
    guardar(img, "Joystick")


def mira():
    img, d = lienzo()
    # Un dedo arrastrando: punto con flechas a los cuatro lados (para el manual)
    circulo(d, 0, 0, 0.2)
    for a in (0, 90, 180, 270):
        c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
        n = (-s, c)
        linea(d, [(c * 0.32, s * 0.32), (c * 0.7, s * 0.7)], 0.09)
        q = (c * 0.9, s * 0.9)
        poligono(d, [q, (c * 0.66 + n[0] * 0.16, s * 0.66 + n[1] * 0.16), (c * 0.66 - n[0] * 0.16, s * 0.66 - n[1] * 0.16)])
    guardar(img, "Mira")


if __name__ == "__main__":
    for f in (fuego, volar, turbo, bucear, esquivar, carga, arma, misil, camara, pausa, joystick, mira):
        f()
    print("Íconos en", SALIDA)
