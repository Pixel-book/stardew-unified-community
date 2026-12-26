"""Package the desktop launcher and its bridge. Requires the user's game + SMAPI only as compile references."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import zipfile

ROOT = Path(__file__).resolve().parents[1]
DESKTOP = ROOT / "src/Unified.Desktop"
BRIDGE = ROOT / "src/Unified.LaunchBridge"


def run(*args, cwd=ROOT):
    subprocess.run(args, cwd=cwd, check=True)


def build(game, out, test):
    if os.name != "nt":
        raise SystemExit("Build on Windows x64 with .NET 8 SDK and WebView2.")
    game = game.resolve(strict=True)
    for assembly in ("Stardew Valley.dll", "StardewModdingAPI.dll", "MonoGame.Framework.dll"):
        if not (game / assembly).is_file():
            raise SystemExit("Missing local reference: " + assembly)
    version = json.loads((ROOT / "version.json").read_text(encoding="utf-8"))["version"]
    out.mkdir(exist_ok=True, parents=True)
    dest = out / f"StardewUnified-{version}-windows-x64.zip"
    if dest.exists():
        raise FileExistsError(dest)
    with tempfile.TemporaryDirectory(dir=out) as working:
        work = Path(working).resolve()
        app = work / "application"
        buildroot = work / "build"
        opts = ["-c", "Release", "-p:UnifiedBuildRoot=" + str(buildroot), "-p:UseSharedCompilation=false"]
        # Keep bridge inputs and deterministic virtual source paths identical on both platforms.
        run("dotnet", "build", BRIDGE, "-p:GamePath=" + str(game), "-c", "Release", "-p:UseSharedCompilation=false")
        run("dotnet", "publish", DESKTOP, "-r", "win-x64", "--self-contained", "true", "-o", app, *opts)
        bridge = app / "Bridge/Unified.LaunchBridge"
        bridge.mkdir(parents=True)
        for name in ("Unified.LaunchBridge.dll", "manifest.json"):
            shutil.copyfile(BRIDGE / "bin/Release/net6.0" / name, bridge / name)
        assets = json.loads((buildroot / "Unified.Desktop/obj/project.assets.json").read_text(encoding="utf-8-sig"))
        fx = next(f for f in assets["project"]["frameworks"].values() if f["targetAlias"].startswith("net8.0-windows"))
        versions = {p["name"].lower(): p["version"].strip("[]").split(",")[0] for p in fx["downloadDependencies"]}
        for k in assets["libraries"]:
            name, version = k.split("/", 1)
            versions[name.lower()] = version
        for name, prefix, files in [
            ("microsoft.netcore.app.runtime.win-x64", "DotNet", ("LICENSE.TXT", "THIRD-PARTY-NOTICES.TXT")),
            ("microsoft.windowsdesktop.app.runtime.win-x64", "Desktop", ("LICENSE",)),
            ("microsoft.web.webview2", "WebView2", ("LICENSE.txt", "NOTICE.txt")),
        ]:
            for leaf in files:
                dep = Path(name) / versions[name] / leaf
                source = next(Path(folder)/dep for folder in assets["packageFolders"] if (Path(folder)/dep).is_file())
                shutil.copyfile(source, app / (prefix + "-" + leaf))
        for file in [ROOT / "LICENSE", ROOT / "THIRD_PARTY.md", *(ROOT / "src/Unified.Launcher.Shared/vendor").glob("*.LICENSE.txt")]:
            shutil.copyfile(file, app / file.name)
        if test:
            subprocess.run([app / "StardewUnified.exe", "--check-ui"], cwd=app, check=True, timeout=75,
                           creationflags=subprocess.CREATE_NO_WINDOW)
        archive = work / dest.name
        with zipfile.ZipFile(archive, "x", zipfile.ZIP_DEFLATED) as z:
            for p in sorted(app.rglob("*")):
                if p.is_symlink():
                    raise ValueError("Link in output: " + p.name)
                if not p.is_file() or p.suffix.lower() in (".xml", ".pdb"):
                    continue
                name = p.relative_to(app)
                if name.parts[0] not in ("Bridge", "runtimes") and len(name.parts) > 1 and not p.name.endswith(".resources.dll"):
                    raise ValueError("Unexpected publish folder: " + name.parts[0])
                if p.name in ("StardewModdingAPI.dll", "Stardew Valley.dll", "MonoGame.Framework.dll", "StardewValley.GameData.dll") or p.suffix.lower() not in (".json",".exe",".dll",".txt",".md",""):
                    raise ValueError("Unexpected publish file: " + p.name)
                z.write(p, name.as_posix())
        archive.rename(dest)
    print(hashlib.sha256(dest.read_bytes()).hexdigest(), dest.name)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--game", type=Path, required=True, help="Installed game directory containing SMAPI 4.5.2")
    parser.add_argument("--output", type=Path, default=ROOT/"artifacts")
    parser.add_argument("--check", action="store_true", help="Exercise the WebView2 launcher before packaging")
    args = parser.parse_args()
    build(args.game, args.output.resolve(), args.check)
