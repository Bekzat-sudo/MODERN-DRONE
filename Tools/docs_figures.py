"""Draws the figures of PROCESS.md into docs/images/*.svg (no dependencies beyond Python 3).

Numbers come from the game code so the figures stay true to it:
- thrust-to-weight: DroneConfig.LoadedThrustFraction / LoadedThrustToWeight with the stock builds of
  Editor/DroneModels.cs + Editor/DroneParts.cs and the warhead masses of Editor/WarheadAssets.cs;
- link range: LinkModel.Radio with RadioParams.Default; jammer: LinkModel.JamLevel with the EW station's
  280 m / 0.92 (Editor/VehicleBuilder.cs).
Run from the repo root:  python Tools/docs_figures.py
"""
import math
import os

OUT = os.path.join("docs", "images")
FONT = "font-family=\"-apple-system,Segoe UI,Helvetica,Arial,sans-serif\""
INK, INK2, GRID, SURF = "#191919", "#666666", "#e6e6e6", "#ffffff"
BLUE, ORANGE, AQUA = "#257de0", "#f47230", "#00b894"
GREEN, YELLOW, RED = "#008a17", "#f2a600", "#ec4647"
BOX, BOXLINE = "#f4f6f8", "#c9d1d9"


def esc(s):
    return s.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")


def text(x, y, s, size=14, anchor="start", weight="normal", fill=INK, extra=""):
    return (f'<text x="{x:.1f}" y="{y:.1f}" font-size="{size}" text-anchor="{anchor}" '
            f'font-weight="{weight}" fill="{fill}" {extra}>{esc(s)}</text>')


def lines(x, y, rows, size=14, anchor="middle", gap=None, **kw):
    gap = gap or size * 1.3
    return "".join(text(x, y + i * gap, r, size, anchor, **kw) for i, r in enumerate(rows))


def save(name, w, h, body):
    os.makedirs(OUT, exist_ok=True)
    svg = (f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 {w} {h}" {FONT}>'
           '<defs><marker id="a" viewBox="0 0 10 10" refX="9" refY="5" markerWidth="11" markerHeight="11" markerUnits="userSpaceOnUse" '
           f'orient="auto-start-reverse"><path d="M0,0 L10,5 L0,10 z" fill="{INK2}"/></marker></defs>'
           f'<rect width="{w}" height="{h}" rx="12" fill="{SURF}"/>{body}</svg>')
    with open(os.path.join(OUT, name), "w", encoding="utf-8") as f:
        f.write(svg)
    print("wrote", name)


def arrow(x1, y1, x2, y2, color=INK2, width=2, dash=""):
    d = f' stroke-dasharray="{dash}"' if dash else ""
    return (f'<line x1="{x1}" y1="{y1}" x2="{x2}" y2="{y2}" stroke="{color}" stroke-width="{width}"{d} '
            'marker-end="url(#a)"/>')


def box(x, y, w, h, rows, title=None, fill=BOX, line=BOXLINE, size=13):
    out = f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="10" fill="{fill}" stroke="{line}"/>'
    ty = y + 26
    if title:
        out += text(x + w / 2, ty, title, 15, "middle", "bold")
        ty += 22
    return out + lines(x + w / 2, ty, rows, size, fill=INK2)


def smoothstep(e0, e1, x):
    t = min(1.0, max(0.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


# ---------------------------------------------------------------- 1. flight pipeline
def flight_pipeline():
    w, h = 1100, 345
    b = text(30, 40, "One physics tick (250 times a second)", 18, weight="bold")
    steps = [
        ("Pilot", ["sticks: throttle,", "pitch, roll, yaw"]),
        ("Radio link", ["adds delay;", "lost link =", "failsafe"]),
        ("Flight controller", ["Betaflight rates", "+ PID per axis"]),
        ("Mixer", ["splits the command", "into 4 motor", "thrusts"]),
        ("Motors", ["spin up with a lag,", "thrust ~ rpm²"]),
        ("Physics", ["forces at each", "motor, gravity,", "drag → motion"]),
    ]
    bw, gap, x0, y0 = 150, 30, 30, 70
    for i, (t, rows) in enumerate(steps):
        x = x0 + i * (bw + gap)
        b += box(x, y0, bw, 120, rows, t)
        if i < len(steps) - 1:
            b += arrow(x + bw + 2, y0 + 60, x + bw + gap - 2, y0 + 60)
    mx = x0 + 4 * (bw + gap)
    b += box(mx - 10, 245, bw + 20, 80, ["voltage drops under", "load → less thrust"], "Battery",
             fill="#fff7e8", line="#f2c46d")
    b += arrow(mx + bw / 2, 245, mx + bw / 2, y0 + 122)
    fx = x0 + 2 * (bw + gap)
    px = x0 + 5 * (bw + gap)
    b += (f'<path d="M{px + bw / 2},{y0 + 120} L{px + bw / 2},{y0 + 150} L{fx + bw / 2 + 40},{y0 + 150} '
          f'L{fx + bw / 2 + 40},{y0 + 122}" fill="none" stroke="{INK2}" stroke-width="2" stroke-dasharray="5 4" '
          'marker-end="url(#a)"/>')
    b += text(fx + bw / 2 + 50, y0 + 143, "gyro: how fast the drone is rotating", 12, fill=INK2)
    save("flight-pipeline.svg", w, h, b)


# ---------------------------------------------------------------- 2. forces on the drone
def drone_forces():
    w, h = 820, 430
    b = text(30, 40, "Forces on the quadcopter (side view)", 18, weight="bold")
    cx, cy = 400, 230
    # frame and rotors
    b += f'<rect x="{cx - 160}" y="{cy - 8}" width="320" height="16" rx="6" fill="#3d4650"/>'
    b += f'<rect x="{cx - 45}" y="{cy - 30}" width="90" height="26" rx="6" fill="#56616d"/>'
    b += text(cx, cy - 12, "battery", 11, "middle", fill="#ffffff")
    for mx in (cx - 150, cx + 150):
        b += f'<rect x="{mx - 12}" y="{cy - 28}" width="24" height="22" rx="4" fill="#56616d"/>'
        b += f'<ellipse cx="{mx}" cy="{cy - 32}" rx="70" ry="6" fill="#9aa6b2" opacity="0.6"/>'
        b += arrow(mx, cy - 40, mx, cy - 135, BLUE, 4)
    b += text(cx - 150, cy - 145, "thrust, motor 1", 13, "middle", "bold", BLUE)
    b += text(cx + 150, cy - 145, "thrust, motor 2", 13, "middle", "bold", BLUE)
    b += text(30, 62, "Each motor pushes where it is mounted, so uneven thrust tilts the drone.", 13, fill=INK2)
    # payload
    b += f'<line x1="{cx}" y1="{cy + 8}" x2="{cx}" y2="{cy + 30}" stroke="#56616d" stroke-width="3"/>'
    b += f'<rect x="{cx - 70}" y="{cy + 30}" width="140" height="24" rx="12" fill="#6b5a3c"/>'
    b += text(cx, cy + 47, "warhead", 12, "middle", fill="#ffffff")
    b += lines(cx + 85, cy + 40, ["payload: adds mass and", "makes the drone slower", "to rotate (inertia)"], 12,
               "start", fill=INK2, gap=15)
    # gravity
    b += arrow(cx - 110, cy + 10, cx - 110, cy + 120, RED, 4)
    b += lines(cx - 120, cy + 140, ["weight = m·g", "(frame + battery + payload)"], 13, "end", fill=RED, gap=17)
    # velocity and drag
    b += arrow(cx + 190, cy + 100, cx + 330, cy + 100, INK2, 3, "6 4")
    b += text(cx + 260, cy + 92, "flight direction", 12, "middle", fill=INK2)
    b += arrow(cx + 300, cy + 140, cx + 200, cy + 140, "#6a4ce2", 4)
    b += lines(cx + 250, cy + 165, ["air drag ~ speed²"], 13, "middle", fill="#6a4ce2")
    # yaw
    b += (f'<path d="M{cx - 40},{cy + 75} A55,14 0 1 0 {cx + 40},{cy + 75}" fill="none" stroke="{AQUA}" '
          'stroke-width="3" marker-end="url(#a)"/>')
    b += lines(cx, cy + 112, ["yaw: spinning props twist", "the frame the other way"], 12, "middle", fill=AQUA, gap=15)
    save("drone-forces.svg", w, h, b)


# ---------------------------------------------------------------- 3. thrust-to-weight
def loaded_fraction(throttle, ir, imax, cells):
    a = ir * imax * 4 / (4.2 * cells) * throttle ** 3
    x = 1.0 if a < 1e-6 else (math.sqrt(1 + 4 * a) - 1) / (2 * a)
    return throttle * throttle * x * x


def twr_chart():
    # stock builds: airframe + battery + analog camera (6 g) + 5.8 GHz VTX (20 g)
    drones = [
        ("FPV 7\"", 0.47 + 0.60 + 0.006 + 0.02, 6.4, 0.05, 35, BLUE),
        ("NonStop 10\"", 0.86 + 0.90 + 0.006 + 0.02, 9.0, 0.045, 60, ORANGE),
    ]
    loads = [("no payload", 0), ("OG-7V fragmentation, 1.35 kg", 1.35), ("PG-7 shaped charge, 2.2 kg", 2.2),
             ("PG-7VR tandem, 4.5 kg", 4.5)]
    w, h = 900, 400
    left, right, top = 260, 840, 90
    vmax = 6.0
    sx = lambda v: left + (right - left) * v / vmax
    b = text(30, 36, "Can it lift the warhead? Thrust-to-weight on a full battery", 18, weight="bold")
    b += text(30, 58, "Above 1 the drone can climb; below 1 it cannot take off. Computed from the game's drone data.",
              13, fill=INK2)
    for v in range(0, 7):
        x = sx(v)
        b += f'<line x1="{x}" y1="{top}" x2="{x}" y2="{h - 45}" stroke="{GRID}"/>'
        b += text(x, h - 25, str(v), 12, "middle", fill=INK2)
    b += text((left + right) / 2, h - 6, "thrust-to-weight ratio", 12, "middle", fill=INK2)
    row = 66
    for i, (lname, kg) in enumerate(loads):
        y = top + 14 + i * row
        b += text(left - 12, y + 18, lname, 13, "end")
        for j, (dn, m, twr, ir, imax, col) in enumerate(drones):
            v = m * twr * loaded_fraction(1, ir, imax, 6) / (m + kg)
            yy = y + j * 20
            b += f'<rect x="{left}" y="{yy}" width="{sx(v) - left:.1f}" height="16" rx="3" fill="{col}"/>'
            b += text(max(sx(v), sx(1)) + 6, yy + 13, f"{v:.2f}" + ("  can't take off" if v < 1 else ""), 12,
                      weight="bold" if v < 1 else "normal")
            print(f"  TWR {dn} + {lname}: {v:.2f}")
    b += f'<line x1="{sx(1)}" y1="{top - 5}" x2="{sx(1)}" y2="{h - 45}" stroke="{RED}" stroke-width="2" stroke-dasharray="5 4"/>'
    b += text(sx(1) + 5, top - 10, "1.0 = hover limit", 12, fill=RED)
    lx = right - 210
    for j, (dn, *_rest, col) in enumerate(drones):
        b += f'<rect x="{lx + j * 110}" y="{top - 22}" width="12" height="12" rx="2" fill="{col}"/>'
        b += text(lx + j * 110 + 18, top - 12, dn, 13)
    save("thrust-to-weight.svg", w, h, b)


# ---------------------------------------------------------------- 4. link range
def link_range():
    w, h = 900, 420
    left, right, top, bottom = 70, 700, 80, 360
    dmax = 7000
    sx = lambda d: left + (right - left) * d / dmax
    sy = lambda q: bottom - (bottom - top) * q
    b = text(30, 36, "Radio link quality vs distance from the operator", 18, weight="bold")
    b += text(30, 58, "Analog video fades long before the control link. Trees on the way cut the video further.", 13,
              fill=INK2)
    for q in (0, 0.25, 0.5, 0.75, 1):
        b += f'<line x1="{left}" y1="{sy(q)}" x2="{right}" y2="{sy(q)}" stroke="{GRID}"/>'
        b += text(left - 8, sy(q) + 4, f"{int(q * 100)}%", 12, "end", fill=INK2)
    for d in range(0, dmax + 1, 1000):
        b += text(sx(d), bottom + 20, f"{d // 1000} km", 12, "middle", fill=INK2)
    series = [
        ("Control link", ORANGE, lambda d: 1 - smoothstep(3000, 6000, d), ""),
        ("Video, clear view", BLUE, lambda d: 1 - smoothstep(1200, 2400, d), ""),
        ("Video behind a tree line", AQUA, lambda d: (1 - smoothstep(1200, 2400, d)) * 0.64, ""),
    ]
    for name, col, f, _ in series:
        pts = " ".join(f"{sx(d):.1f},{sy(f(d)):.1f}" for d in range(0, dmax + 1, 50))
        b += f'<polyline points="{pts}" fill="none" stroke="{col}" stroke-width="2.5"/>'
    b += text(sx(5200) + 8, sy(0.35), "Control link", 13, weight="bold")
    b += f'<circle cx="{sx(5200)}" cy="{sy(1 - smoothstep(3000, 6000, 5200))}" r="4" fill="{ORANGE}"/>'
    b += text(sx(1950) + 10, sy(0.32) + 4, "Video, clear view", 13, weight="bold")
    b += f'<circle cx="{sx(1950)}" cy="{sy(1 - smoothstep(1200, 2400, 1950))}" r="4" fill="{BLUE}"/>'
    b += text(sx(100), sy(0.5), "Video behind trees", 13, weight="bold")
    b += f'<circle cx="{sx(300)}" cy="{sy(0.64)}" r="4" fill="{AQUA}"/>'
    lx = right + 15
    for i, (name, col, *_x) in enumerate(series):
        y = top + 10 + i * 40
        b += f'<line x1="{lx}" y1="{y}" x2="{lx + 22}" y2="{y}" stroke="{col}" stroke-width="3"/>'
        b += text(lx + 28, y + 4, name, 12, fill=INK2)
    b += text(sx(3000), bottom + 45, "Higher-power or lower-frequency transmitters stretch the video curve (×1.8 to ×6.6).",
              12, "middle", fill=INK2)
    save("link-range.svg", w, h, b)


# ---------------------------------------------------------------- 5. line of sight
def line_of_sight():
    w, h = 980, 420
    b = text(30, 36, "Line of sight: what the radio signal passes through", 18, weight="bold")
    gy = 330
    # ground with a hill
    b += (f'<path d="M0,{gy} L560,{gy} C620,{gy} 640,240 700,240 C760,240 780,{gy} 840,{gy} L980,{gy} L980,{h} L0,{h} z" '
          'fill="#d9cfb8"/>')
    # operator
    ox, oy = 70, gy - 60
    b += f'<line x1="{ox}" y1="{gy}" x2="{ox}" y2="{oy}" stroke="#3d4650" stroke-width="3"/>'
    b += f'<circle cx="{ox}" cy="{oy}" r="6" fill="#3d4650"/>'
    b += lines(ox, gy + 25, ["operator antenna", "(2.5 m high)"], 12, fill=INK2, gap=15)
    # tree line
    for tx in (300, 330):
        b += f'<rect x="{tx - 3}" y="{gy - 40}" width="6" height="40" fill="#6b5a3c"/>'
        b += f'<ellipse cx="{tx}" cy="{gy - 70}" rx="22" ry="42" fill="#4f8a3c"/>'
    b += lines(315, gy + 25, ["tree line"], 12, fill=INK2)
    # drone A behind trees
    ax, ay = 470, gy - 75
    b += f'<line x1="{ox}" y1="{oy}" x2="{ax}" y2="{ay}" stroke="{BLUE}" stroke-width="2.5" stroke-dasharray="7 5"/>'
    b += f'<rect x="{ax - 16}" y="{ay - 5}" width="32" height="10" rx="4" fill="{BLUE}"/>'
    b += lines(ax, ay - 50, ["Drone A: 2 trees on the line", "video ×0.8 ×0.8 = 64 %", "control √0.64 = 80 %"],
               13, fill=INK, gap=17)
    # drone B behind the hill
    bx, by = 900, gy - 30
    b += f'<line x1="{ox}" y1="{oy}" x2="{bx}" y2="{by}" stroke="{ORANGE}" stroke-width="2.5" stroke-dasharray="7 5"/>'
    b += f'<rect x="{bx - 16}" y="{by - 5}" width="32" height="10" rx="4" fill="{ORANGE}"/>'
    b += lines(830, 150, ["Drone B: hill + 2 trees", "video ×0.3 ×0.8 ×0.8 = 19 %", "control √0.19 = 44 %"],
               13, fill=INK, gap=17)
    b += text(700, 262, "terrain ×0.3", 12, "middle", "bold", fill="#7a5c1e")
    b += text(30, 60, "Each obstacle on the line multiplies the signal: terrain ×0.3, tree / building / vehicle ×0.8 "
                      "(never below 8 %). Distance and jammers come on top.", 13, fill=INK2)
    save("line-of-sight.svg", w, h, b)


# ---------------------------------------------------------------- 6. jammer
def jammer():
    w, h = 900, 360
    left, right, top, bottom = 70, 620, 80, 320
    rmax = 340
    sx = lambda d: left + (right - left) * d / rmax
    sy = lambda q: bottom - (bottom - top) * q
    b = text(30, 36, "EW station: how strongly it jams by distance", 18, weight="bold")
    b += text(30, 58, "Full jamming near the station, fading to nothing at 280 m (both video and control).", 13,
              fill=INK2)
    b += f'<rect x="{left}" y="{top}" width="{sx(84) - left}" height="{bottom - top}" fill="#fde8e8"/>'
    b += text((left + sx(84)) / 2, top + 45, "full-power core", 12, "middle", fill=INK2)
    for q in (0, 0.5, 1):
        b += f'<line x1="{left}" y1="{sy(q)}" x2="{right}" y2="{sy(q)}" stroke="{GRID}"/>'
        b += text(left - 8, sy(q) + 4, f"{int(q * 100)}%", 12, "end", fill=INK2)
    for d in (0, 84, 150, 200, 280, 340):
        b += text(sx(d), bottom + 20, f"{d} m", 12, "middle", fill=INK2)
    pts = " ".join(f"{sx(d):.1f},{sy(0.92 * (1 - smoothstep(84, 280, d))):.1f}" for d in range(0, rmax + 1, 4))
    b += f'<polyline points="{pts}" fill="none" stroke="{RED}" stroke-width="2.5"/>'
    b += text(sx(185), sy(0.62), "jamming level", 13, weight="bold")
    b += lines(650, 110, ["Ways to weaken it:", "• destroy antennas → less power",
                          "• destroy the generator → silent", "• fly fiber: not affected",
                          "", "Close to the operator the signal", "is stronger and harder to jam."],
               13, "start", fill=INK2, gap=19)
    save("jammer.svg", w, h, b)


# ---------------------------------------------------------------- 7. Hornet speeds
def hornet():
    w, h = 900, 330
    left, right, top = 140, 820, 90
    vmax = 320
    sx = lambda v: left + (right - left) * v / vmax
    b = text(30, 36, "Hornet: published speeds vs the game's flight model", 18, weight="bold")
    b += text(30, 58, "Grey band = publicly reported range; blue = what the model flies (km/h, FixedWingTests).", 13,
              fill=INK2)
    rows = [("Stall", None, (69, 69)), ("Cruise", (100, 120), (111, 111)), ("Dash (level)", (195, 205), (199, 199)),
            ("Dive 30–45°", (200, 300), (238, 284))]
    for v in range(0, vmax + 1, 50):
        b += f'<line x1="{sx(v)}" y1="{top - 10}" x2="{sx(v)}" y2="{h - 50}" stroke="{GRID}"/>'
        b += text(sx(v), h - 30, str(v), 12, "middle", fill=INK2)
    for i, (name, pub, mod) in enumerate(rows):
        y = top + 10 + i * 48
        b += text(left - 12, y + 5, name, 14, "end")
        if pub:
            b += f'<rect x="{sx(pub[0])}" y="{y - 10}" width="{max(6, sx(pub[1]) - sx(pub[0]))}" height="20" rx="4" fill="#d0d5da"/>'
        else:
            b += text(sx(69) + 16, y + 5, "(not published)", 12, fill=INK2)
        if mod[0] == mod[1]:
            b += f'<circle cx="{sx(mod[0])}" cy="{y}" r="6" fill="{BLUE}" stroke="{SURF}" stroke-width="2"/>'
            b += text(sx(mod[0]), y - 15, str(mod[0]), 12, "middle", "bold")
        else:
            b += f'<line x1="{sx(mod[0])}" y1="{y}" x2="{sx(mod[1])}" y2="{y}" stroke="{BLUE}" stroke-width="4" stroke-linecap="round"/>'
            b += text((sx(mod[0]) + sx(mod[1])) / 2, y - 15, f"{mod[0]}–{mod[1]}", 12, "middle", "bold")
    save("hornet-speeds.svg", w, h, b)


# ---------------------------------------------------------------- 8. sources
def sources():
    # rows of the source tables in PROCESS.md, by status
    areas = [("Flight (quadcopter)", 12, 2, 8), ("Payloads", 4, 2, 2), ("Hornet (fixed-wing)", 2, 1, 2),
             ("Link and EW", 3, 1, 6), ("Threats and targets", 5, 0, 3)]
    w, h = 900, 310
    left, right, top = 200, 840, 95
    tot = max(sum(a[1:]) for a in areas)
    sx = lambda n: (right - left) * n / tot
    b = text(30, 36, "Where the numbers come from", 18, weight="bold")
    b += text(30, 58, "Rows of the source tables in this document, by area.", 13, fill=INK2)
    keys = [("public source", GREEN), ("derived from a source", YELLOW), ("invented for gameplay", RED)]
    for k, (name, col) in enumerate(keys):
        b += f'<rect x="{left + k * 210}" y="{top - 28}" width="12" height="12" rx="2" fill="{col}"/>'
        b += text(left + k * 210 + 18, top - 18, name, 13)
    for i, (name, *vals) in enumerate(areas):
        y = top + i * 42
        b += text(left - 12, y + 18, name, 13, "end")
        x = left
        for n, (_k, col) in zip(vals, keys):
            if n == 0:
                continue
            wd = sx(n) - 2
            b += f'<rect x="{x:.1f}" y="{y}" width="{wd:.1f}" height="24" rx="3" fill="{col}"/>'
            b += text(x + wd / 2, y + 17, str(n), 12, "middle", "bold", fill="#ffffff" if col != YELLOW else INK)
            x += sx(n)
    save("sources.svg", w, h, b)


# ---------------------------------------------------------------- 9. commits per day
def commits():
    days = [("24 Sep", 5, "flight, damage,", "mission 1"), ("25 Sep", 22, "link, EW, fiber,", "missions 2–8"),
            ("26 Sep", 1, "", ""), ("29 Sep", 5, "hangar,", "parts"), ("30 Sep", 26, "sound, OSD,", "killcam, terrain"),
            ("2 Oct", 27, "fire & VFX,", "UI redesign"), ("5 Oct", 3, "masses from", "sources"), ("6 Oct", 2, "", ""),
            ("7 Oct", 3, "Hornet,", "mission 9")]
    w, h = 900, 360
    left, right, top, bottom = 50, 870, 80, 290
    vmax = 30
    bw = (right - left) / len(days)
    sy = lambda v: bottom - (bottom - top) * v / vmax
    b = text(30, 36, "Development timeline: commits per day (2026)", 18, weight="bold")
    b += text(30, 58, "94 commits in two weeks; 92 co-authored by Claude (AI).", 13, fill=INK2)
    for v in (0, 10, 20, 30):
        b += f'<line x1="{left}" y1="{sy(v)}" x2="{right}" y2="{sy(v)}" stroke="{GRID}"/>'
        b += text(left - 8, sy(v) + 4, str(v), 12, "end", fill=INK2)
    for i, (d, n, l1, l2) in enumerate(days):
        x = left + i * bw + bw * 0.2
        b += f'<rect x="{x:.1f}" y="{sy(n):.1f}" width="{bw * 0.6:.1f}" height="{bottom - sy(n):.1f}" rx="3" fill="{BLUE}"/>'
        b += text(x + bw * 0.3, sy(n) - 6, str(n), 12, "middle", "bold")
        b += text(x + bw * 0.3, bottom + 18, d, 12, "middle", fill=INK2)
        b += lines(x + bw * 0.3, bottom + 36, [l1, l2], 11, fill=INK2, gap=13)
    save("timeline.svg", w, h, b)


if __name__ == "__main__":
    flight_pipeline()
    drone_forces()
    twr_chart()
    link_range()
    line_of_sight()
    jammer()
    hornet()
    sources()
    commits()
