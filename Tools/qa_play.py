"""CLI for the QA playtest driver (Assets/Tests/QaPlaytest). Prints one compact JSON line per call.

  python Tools/qa_play.py enable --out Reports/Playtest-X/factory   # driver activates on next Play Mode
  python Tools/qa_play.py play | stop | editor | errors             # Unity Editor via UnitySkills (localhost:8090)
  python Tools/qa_play.py list                                      # running driver instances (ports)
  python Tools/qa_play.py [--port N] state | ui | shot [--full] [--name N]
  python Tools/qa_play.py [--port N] run plan.json | run '{"steps":[...]}' | run '[{...},{...}]'
  python Tools/qa_play.py [--port N] clip NAME                      # last ~10 s -> GIF
  python Tools/qa_play.py [--port N] assist god_on|god_off|heal|goto|interact|speed N|kill [r]|tank|tank_skip|board|prepare|nudge [x y z]
  python Tools/qa_play.py [--port N] abort
  python Tools/qa_play.py disable
See Reports/Playtest-2026-12-13/qa-driver.md for the timeline format.
"""
import json, os, sys, tempfile, time, urllib.request, urllib.error
from pathlib import Path

DIR = Path(tempfile.gettempdir()) / "fps-qa-driver"
UNITY = "http://localhost:8090"
PROJECT = Path(__file__).resolve().parents[1]


def http(url, data=None, timeout=90):
    body = None if data is None else json.dumps(data).encode()
    req = urllib.request.Request(url, body, {"Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(req, timeout=timeout) as r:
            return json.load(r)
    except urllib.error.HTTPError as e:
        try:
            return json.load(e)
        except Exception:
            return {"ok": False, "error": f"HTTP {e.code}"}


def skill(name, data=None, timeout=60):
    return http(f"{UNITY}/skill/{name}", data or {}, timeout)


def compact(o):
    if isinstance(o, dict):
        if isinstance(o.get("player"), dict) and not o["player"].get("life"):
            o = {k: v for k, v in o.items() if k != "player"}  # no local player yet (menu/lobby/loading)
        return {k: compact(v) for k, v in o.items() if v not in (None, "", [], {}, 0, 0.0) or k in ("ok", "hp")}
    if isinstance(o, list):
        return [compact(v) for v in o]
    if isinstance(o, float):
        return round(o, 1)
    return o


def out(o):
    if o.get("hudNew") and o.get("hud"):
        new = set(o["hudNew"])
        o["hud"] = [h for h in o["hud"] if h not in new]
    # ASCII escapes: consoles decode Python's stdout with different code pages
    print(json.dumps(compact(o), ensure_ascii=True, separators=(",", ":")))


def wait_editor(cond, timeout=180):
    t0 = time.time()
    while time.time() - t0 < timeout:
        try:
            s = skill("editor_get_state", timeout=10).get("result", {})
            if cond(s):
                return s
        except Exception:
            pass
        time.sleep(1.5)
    return None


def wait_driver(port, timeout=60):
    t0 = time.time()
    while time.time() - t0 < timeout:
        try:
            return http(f"http://127.0.0.1:{port}/", {"op": "state"}, timeout=5)
        except Exception:
            time.sleep(1)
    return None


def sheet(dir_path):
    from PIL import Image
    files = sorted(Path(dir_path).glob("*.jpg"))
    if not files:
        return dir_path
    ims = [Image.open(f) for f in files[:4]]
    w, h = ims[0].size
    cols = 2 if len(ims) > 1 else 1
    rows = (len(ims) + cols - 1) // cols
    canvas = Image.new("RGB", (w * cols, h * rows))
    for i, im in enumerate(ims):
        canvas.paste(im, ((i % cols) * w, (i // cols) * h))
    target = Path(str(dir_path) + ".jpg")
    canvas.save(target, quality=80)
    for f in files:
        f.unlink()
    Path(dir_path).rmdir()
    return str(target)


def gif(dir_path):
    from PIL import Image
    files = sorted(Path(dir_path).glob("*.jpg"))
    if not files:
        return dir_path
    frames = [Image.open(f).convert("P", palette=Image.ADAPTIVE) for f in files]
    target = Path(str(dir_path) + ".gif")
    frames[0].save(target, save_all=True, append_images=frames[1:], duration=200, loop=0)
    return str(target)


def main(argv):
    port = 18765
    if "--port" in argv:
        i = argv.index("--port"); port = int(argv[i + 1]); del argv[i:i + 2]
    if not argv:
        print(__doc__); return 2
    cmd, args = argv[0], argv[1:]
    base = f"http://127.0.0.1:{port}/"
    t0 = time.time()

    if cmd == "enable":
        root = Path(args[args.index("--out") + 1]) if "--out" in args else PROJECT / "Reports" / "QaDriver"
        root = (PROJECT / root).resolve() if not root.is_absolute() else root
        root.mkdir(parents=True, exist_ok=True); DIR.mkdir(exist_ok=True)
        (DIR / "enabled.json").write_text(json.dumps({"root": str(root)}), encoding="utf-8")
        out({"ok": True, "out": str(root), "note": "takes effect on next Play Mode start"}); return 0
    if cmd == "disable":
        (DIR / "enabled.json").unlink(missing_ok=True); out({"ok": True}); return 0
    if cmd == "list":
        found = []
        for f in sorted(DIR.glob("port-*.json")):
            info = json.loads(f.read_text(encoding="utf-8"))
            try:
                s = http(f"http://127.0.0.1:{info['port']}/", {"op": "state"}, timeout=3)
                found.append({"port": info["port"], "scene": s.get("scene"), "life": (s.get("player") or {}).get("life")})
            except Exception:
                f.unlink(missing_ok=True)
        out({"ok": True, "instances": found}); return 0
    if cmd == "play":
        if not (DIR / "enabled.json").exists():
            out({"ok": False, "error": "run 'enable' first"}); return 1
        if not wait_editor(lambda s: not s.get("isCompiling"), 300):
            out({"ok": False, "error": "Unity busy compiling"}); return 1
        if (wait_editor(lambda s: True, 10) or {}).get("isPlaying"):
            skill("editor_stop"); wait_editor(lambda s: not s.get("isPlaying"), 60)
        skill("scene_load", {"scenePath": args[0] if args else "Assets/FPS/Scenes/MainMenu.unity"})
        skill("editor_play")
        state = wait_driver(port, 120)
        out({"ok": state is not None, "wall_s": round(time.time() - t0, 1), "state": state}); return 0 if state else 1
    if cmd == "stop":
        skill("editor_stop"); wait_editor(lambda s: not s.get("isPlaying"), 60); out({"ok": True}); return 0
    if cmd == "editor":
        out(skill("editor_get_state", timeout=10)); return 0
    if cmd == "errors":
        out(skill("debug_get_errors", {"limit": int(args[0]) if args else 20})); return 0

    if cmd in ("state", "ui", "abort"):
        res = http(base, {"op": cmd})
    elif cmd == "shot":
        res = http(base, {"op": "shot", "full": "--full" in args, "name": args[args.index("--name") + 1] if "--name" in args else "shot"})
    elif cmd == "clip":
        res = http(base, {"op": "clip", "name": args[0] if args else "clip"})
        if res.get("clip"):
            res["clip"] = gif(res["clip"])
    elif cmd == "assist":
        mode = args[0] if args else ""
        x, y, z = (list(map(float, args[1:4])) + [0, 0, 0])[:3]
        res = http(base, {"op": "assist", "mode": mode, "x": x, "y": y, "z": z})
    elif cmd == "run":
        if not args:
            out({"ok": False, "error": "run needs a plan"}); return 2
        src = args[0]
        text = Path(src).read_text(encoding="utf-8") if not src.lstrip().startswith(("{", "[")) else src
        plan = json.loads(text)
        if isinstance(plan, list):
            plan = {"steps": plan}
        plan["op"] = "run"
        res = http(base, plan, timeout=int(plan.get("duration") or 60) + 60)
        if res.get("sheet"):
            res["sheet"] = sheet(res["sheet"])
    else:
        print(__doc__); return 2
    res["wall_s"] = round(time.time() - t0, 2)
    out(res)
    return 0 if res.get("ok", True) else 1


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
