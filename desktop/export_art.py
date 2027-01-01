"""Bake the native Xiaoba v2 artwork into WPF animation strips (Pillow, NumPy, OpenCV)."""
import argparse
import json
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

NATIVE = Path(__file__).resolve().parents[1] / "work/xiaoba/native/pet.json"
W, H = 192, 208
Y, X = np.mgrid[:H, :W].astype(np.float32)
GRID = np.dstack((X, Y))


def ease(t):
    q = np.clip(t, 0, 1)
    return q * q * (3 - 2 * q)


def rgba(pixels):
    """Unassociate only at the PNG boundary. Transparent pixels carry no fringe."""
    image = pixels.copy()
    image[:, :, :3] /= np.maximum(image[:, :, 3:], 1 / 255)
    return np.uint8(np.clip(np.rint(255 * image), 0, 255))


def remap(frame, xy):
    return cv2.remap(frame, xy, None, cv2.INTER_LINEAR)


def between(source, target, *, step=False):
    """Solve both displacements once per pair of illustrated poses."""
    dis = cv2.DISOpticalFlow_create(cv2.DISOPTICAL_FLOW_PRESET_MEDIUM)
    dis.setFinestScale(0)

    def gray(frame):
        rgb = frame[:, :, :3] + .43 * (1 - frame[:, :, 3:])
        return cv2.cvtColor(np.uint8(rgb * 255), cv2.COLOR_RGB2GRAY)

    def sample(frame, flow, t):
        # Invert the motion field at the intermediate position.
        xy = GRID - t * flow
        for _ in range(2):
            xy = GRID - t * remap(flow, xy)
        return remap(frame, xy)

    left, right = gray(source), gray(target)
    forward, backward = dis.calc(left, right, None), dis.calc(right, left, None)

    def tween(t):
        a = sample(source, forward, t)
        b = sample(target, backward, 1 - t)
        weight = ease(t)
        if step:
            # A crossing boot can occlude its far counterpart completely.
            # Prefer the nearer drawing wherever flow cannot match the toes.
            opacity = np.minimum(a[:, :, 3:], b[:, :, 3:])
            weight = weight + (ease((t - .36) / .33) - weight) * (1 - ease(opacity))
        return a + (b - a) * weight

    return tween


def sequence(cells, points, mask=1, *, linear=False):
    """Inclusive key times refer to 15 ms samples, except for the 60 Hz wave."""
    for (start, i), (end, j) in zip(points, points[1:]):
        if i != j:
            draw = between(cells[i], cells[j], step=linear)
        for frame in range(start, end):
            t = np.float32((frame - start) / (end - start))
            moving = cells[i] if i == j or frame == start else draw(t if linear else ease(t))
            yield cells[0] + (moving - cells[0]) * mask
    yield cells[0]


def idle(rest, closed):
    blink = between(rest, closed)
    eyes = (ease((Y - 52) / 7) * ease((83 - Y) / 7) *
            ease((X - 62) / 9) * ease((126 - X) / 8))[:, :, None]
    # The closed-eye pose is shared by the nap, study and tea clocks. Hold
    # repeated breaths for 60 ms, retaining the full cadence over the eyelids.
    for tick in range(289):
        t = tick // 4 * 4
        if 157 <= tick <= 179:
            t = tick
        amount = np.float32(ease(min((tick - 157) / 9, (179 - tick) / 9)))
        face = rest if not amount else rest + (blink(amount) - rest) * eyes
        breath = np.float32(.85 * (1 - np.cos(2 * np.pi * t / 288)))
        yield remap(face, np.dstack((X, Y + breath * ease((147 - Y) / 53))))


def walk(poses):
    lower = ease((Y - 109) / 31)[:, :, None]
    keys = [(14 * i, i % 8) for i in range(9)]
    # The weight swaps from one leg to the other. Smooth the sole measurement
    # across the handoff and around the loop so the hips don't jump a frame.
    cycle = list(sequence(poses, keys, lower, linear=True))[:-1]
    soles = np.array([np.flatnonzero((p[:, :, 3] > .55).sum(axis=1) >= 7)[-1] for p in cycle])
    average = sum(np.roll(soles, n) * (6 - abs(n)) for n in range(-5, 6)) / 36
    for i, frame in enumerate(cycle + cycle[:1]):
        bob = np.float32(2.4 * np.sin(4 * np.pi * i / 112))
        # Register the weight-bearing sole even when the boots cross. Keep the
        # compression below the hips and leave clear pixels around the toes.
        drift = np.float32(average[i % len(cycle)] - 202) * ease((Y - 137) / 65)
        floor = np.maximum(Y - 202, 0)
        sample = Y + drift + floor * floor - bob * ease((154 - Y) / 45)
        yield remap(frame, np.dstack((X, sample)))


def jump(row):
    # Standing, compression, push-off, apex, recovery. The runtime registers
    # the visible centre of mass and corrects for scale in the source drawings.
    poses = [row[4], row[0], row[1], row[2], row[3]]
    keys = [(0, 0), (19, 1), (39, 2), (57, 3), (75, 4), (95, 1), (114, 0)]
    for i, frame in enumerate(sequence(poses, keys)):
        compression = max(ease(1 - abs(i - 21) / 17), ease(1 - abs(i - 93) / 17))
        yield remap(frame, np.dstack((X, Y - np.float32(5 * compression) * (202 - Y) / 202)))


def wave(row):
    poses = [row[3], row[0], row[1], row[2]]
    keys = [(0, 0), (35, 1), (78, 2), (124, 3), (156, 2), (185, 0)]
    arm = (ease((100 - X) / 13) * ease((Y - 65) / 12) * ease((143 - Y) / 13))[:, :, None]
    for i, frame in enumerate(sequence(poses, keys, arm)):
        lean = np.float32(3.5 * np.sin(i * np.pi / 185)**2)
        yield remap(frame, np.dstack((X + lean * ease((144 - Y) / 90), Y)))


def gaze(rest, cells, looks):
    # Anchor the brooch, lower hair and boots across all directions. Four
    # auxiliary rows give each column a smooth approach and clockwise turn.
    neck = ease((103 - Y) / 19)[:, :, None]
    directions = [rest + (cells[item["rowIndex"], item["columnIndex"]] - rest) * neck
                  for item in looks]
    yield from directions
    # Registered face centres, clockwise from north. At the profile poses
    # one eye disappears behind the bridge of the nose. Move a single drawing
    # through the transition to avoid interpolating two sets of eyes.
    anchors = np.array([(94,54), (103,56), (112,59), (119,60),
                        (117,65), (114,70), (109,72), (103,76),
                        (94,77), (85,74), (80,72), (75,69),
                        (73,65), (74,60), (78,56), (85,54)], dtype=np.float32)
    neutral = np.array([94,65], dtype=np.float32)
    facial = (ease((Y - 9) / 41) * ease((99 - Y) / 23) *
              ease((X - 26) / 35) * ease((166 - X) / 35))[:, :, None]

    def turn(a, b, displacement, t):
        source, offset = (a, t) if t <= .5 else (b, t - 1)
        return remap(source, GRID - facial * displacement * offset)

    for level in (.25, .5, .75):
        for index, frame in enumerate(directions):
            yield turn(rest, frame, anchors[index] - neutral, level)
    for index, frame in enumerate(directions):
        nxt = (index + 1) % 16
        yield turn(frame, directions[nxt], anchors[nxt] - anchors[index], .5)


def motions(cells, looks):
    # The six action rows share *exactly* the same open-eyed closing drawing.
    # Row 0 has a different stance, so use that shared pose to avoid a cut.
    rest = cells[6, 0]
    yield "idle", idle(rest, cells[6, 3])
    yield "waving", wave(cells[3])
    yield "jumping", jump(cells[4])
    yield "running-left", walk(cells[2])
    yield "running-right", walk(cells[1])
    head = ease((105 - Y) / 15)[:, :, None]
    upper = ease((147 - Y) / 14)[:, :, None]
    yield "waiting", sequence(cells[6], [(0, 0), (28, 1), (52, 2), (65, 3),
                                          (74, 2), (100, 4), (138, 0)], upper)
    yield "running", sequence(cells[7], [(0, 0), (28, 1), (52, 2), (72, 2), (86, 3),
                                          (96, 3), (118, 4), (142, 0), (164, 0)], upper)
    yield "review", sequence(cells[8], [(0, 0), (30, 1), (58, 2), (74, 2),
                                         (92, 3), (114, 4), (140, 0), (164, 0)], head)
    yield "failed", sequence(cells[5], [(0, 0), (24, 1), (46, 2), (68, 3), (92, 4),
                                         (106, 4), (130, 5), (160, 6), (184, 0), (200, 0)], head)
    yield "gaze", gaze(rest, cells, looks)


def export(manifest, target):
    cv2.setNumThreads(1)
    data = json.loads(manifest.read_text(encoding="utf-8"))
    layout = data["spritesheetLayout"]
    looks = sorted(data["lookDirections"], key=lambda item: item["degrees"])
    if (layout["cellWidth"], layout["cellHeight"], layout["columns"], layout["rows"]) != (W, H, 8, 11):
        raise ValueError("Expected the 8 x 11 native Xiaoba v2 sheet")
    if [item["degrees"] for item in looks] != [i * 22.5 for i in range(16)]:
        raise ValueError("Expected sixteen clockwise directions starting at twelve o'clock")
    with Image.open(manifest.parent / data["spritesheetPath"]) as source:
        if source.size != (W * 8, H * 11):
            raise ValueError("Sprite dimensions do not match the manifest")
        pixels = np.asarray(source.convert("RGBA"), dtype=np.float32) / 255
    pixels[:, :, :3] *= pixels[:, :, 3:]
    cells = pixels.reshape((11, H, 8, W, 4)).transpose((0, 2, 1, 3, 4))
    target.mkdir(parents=True, exist_ok=True)
    catalog = []
    for name, frames in motions(cells, looks):
        unique, indices = {}, []
        for frame in frames:
            raw = rgba(frame).tobytes()
            indices.append(unique.setdefault(raw, len(unique)))
        cols = 12
        if name == "gaze":
            if len(unique) != 80:
                raise ValueError("Incomplete radial gaze atlas")
            cols, indices = 16, indices[:16]
        sheet = Image.new("RGBA", (W * cols, H * ((len(unique) + cols - 1) // cols)))
        for raw, index in unique.items():
            sheet.paste(Image.frombytes("RGBA", (W, H), raw), (index % cols * W, index // cols * H))
        sheet.save(target / (name + ".png"))
        catalog.append(f"{name} {len(indices)} {W} {H} {cols} 15 " + ",".join(map(str, indices)))
    (target / "animations.txt").write_text("\n".join(catalog) + "\n", encoding="ascii")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("manifest", type=Path, nargs="?", default=NATIVE)
    parser.add_argument("--output", type=Path, default=Path(__file__).with_name("art"))
    args = parser.parse_args()
    export(args.manifest, args.output)
