"""Check the actual release payloads without the game. Requires Python 3.11+, .NET 8 for the host."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import platform
import re
import socket
import subprocess as sp
import sys
import tarfile
import tempfile
import time
import zipfile

ROOT = Path(__file__).resolve().parents[1]
VERSION = json.loads((ROOT / "version.json").read_text(encoding="utf-8"))["version"]
LOOP = "127.0.0.1"


def require(test, message):
    if not test:
        raise RuntimeError(message)


def check_state(host, temp):
    """Exercise the offline parser, snapshot and recovery. This fixture is not a playable farm."""
    command = ["dotnet", host / "host/Unified.VanillaHost.dll"]
    slot = "Meadow_205"
    pair = temp / "incoming" / slot
    pair.mkdir(parents=True)
    player = "<name>Birch</name><UniqueMultiplayerID>405</UniqueMultiplayerID><money>500</money>"
    original = {
        slot: (f"<SaveGame><player>{player}</player><locations><GameLocation/></locations>"
               "<uniqueIDForThisGame>205</uniqueIDForThisGame><dayOfMonth>2</dayOfMonth>"
               "<gameVersion>1.6.15</gameVersion></SaveGame>").encode(),
        "SaveGameInfo": f"<Farmer>{player}</Farmer>".encode(),
    }
    for name, data in original.items():
        (pair / name).write_bytes(data)
    state, recovered, export = temp / "primary", temp / "recovered", temp / "export.zip"
    sp.run([*command, "--prepare", "--state", state, "--import", pair], check=True, timeout=25)
    sp.run([*command, "--prepare", "--state", recovered, "--recover-from", state], check=True, timeout=25)
    args = [*command, "--export", "--state", recovered, "--output", export]
    sp.run(args, check=True, timeout=25)
    saved = export.read_bytes()
    with zipfile.ZipFile(export) as z:
        require({p: z.read(p) for p in z.namelist()} ==
                {slot + "/" + n: b for n, b in original.items()}, "pair changed")
    require(sp.run(args, capture_output=True, timeout=20).returncode and export.read_bytes() == saved,
            "replaced an existing export")
    require(all((pair / n).read_bytes() == b for n, b in original.items()), "import wrote to source")
    print("PASS offline XML import, recovery, export, overwrite protection")


def udp():
    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    sock.bind((LOOP, 0))
    sock.settimeout(2)
    return sock


def check_relay(binary, stop):
    with udp() as a, udp() as b, udp() as back:
        with udp() as reservation:
            front = reservation.getsockname()
        fmt = lambda ep: f"{ep[0]}:{ep[1]}"
        log = stop.with_suffix(".txt")
        with log.open("wb") as stderr:
            proc = sp.Popen([binary, "-listen", fmt(front), "-upstream", fmt(back.getsockname()),
                             "-allow", LOOP, "-stop-file", stop], cwd=binary.parent, stderr=stderr)
        try:
            hello, reply = bytes([136, 0, 0, 0, 0]), bytes([137, 0, 0, 0, 0])
            # A datagram sent before bind may leave a pending ICMP error on Windows.
            deadline = time.monotonic() + 8
            while b"LISTEN " not in log.read_bytes():
                require(proc.poll() is None and time.monotonic() < deadline, "relay not ready")
                time.sleep(0.02)
            a.sendto(hello, front)
            payload, first = back.recvfrom(256)
            require(payload == hello, "discovery changed")
            back.sendto(reply, first)
            require(a.recvfrom(256) == (reply, front), "first reply")
            b.sendto(hello, front)
            payload, second = back.recvfrom(256)
            require(payload == hello and first != second, "co-located players shared a peer")
            back.sendto(reply, second)
            require(b.recvfrom(256) == (reply, front), "second reply")
            back.sendto(b"two", second)
            back.sendto(b"one", first)
            require(a.recv(256) == b"one" and b.recv(256) == b"two", "crossed player replies")
        finally:
            stop.touch()
            try:
                proc.wait(timeout=10)
            except sp.TimeoutExpired:
                proc.terminate()
                proc.wait(timeout=8)
                raise
        require(proc.returncode == 0, "relay shutdown failed")
        print("PASS two UDP peers on one loopback address")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("downloads", type=Path)
    parser.add_argument("digest", help="Trusted SHA-256 of SHA256SUMS from the release notes")
    args = parser.parse_args()
    directory = args.downloads.resolve()
    manifest = (directory / "SHA256SUMS").read_bytes()
    require(re.fullmatch("[0-9a-fA-F]{64}", args.digest) and
            hashlib.sha256(manifest).hexdigest() == args.digest.lower(), "checksum list mismatch")
    sums = {}
    for line in manifest.decode("ascii").splitlines():
        digest, name = line.split("  ")
        require(re.fullmatch(r"[\w.-]+", name) and re.fullmatch(r"[0-9a-f]{64}", digest)
                and name not in sums, "unexpected checksum line")
        sums[name] = digest

    def checked(name):
        path = directory / name
        require(path.is_file() and not path.is_symlink(), "missing " + name)
        require(hashlib.sha256(path.read_bytes()).hexdigest() == sums[name], "corrupt " + name)
        return path

    windows = os.name == "nt"
    with tempfile.TemporaryDirectory(prefix="community-check-") as tmp:
        temp = Path(tmp).resolve()
        if sys.platform == "darwin":
            arch = "arm64" if platform.machine() == "arm64" else "x64"
            archive = checked(f"StardewUnified-{VERSION}-macos-{arch}.zip")
            sp.run(["ditto", "-xk", archive, temp], check=True)
            app = temp / "Stardew Unified.app"
            sp.run(["codesign", "--verify", "--deep", "--strict", app], check=True)
            sp.run([app / "Contents/MacOS/StardewUnified", "--check-ui"], check=True, timeout=65)
            print("PASS Mac bundle signature and native launcher", arch)
            return
        require(windows or sys.platform == "linux", "unsupported host")
        if windows:
            desktop = temp / "desktop"
            with zipfile.ZipFile(checked(f"StardewUnified-{VERSION}-windows-x64.zip")) as z:
                z.extractall(desktop)
            sp.run([desktop / "StardewUnified.exe", "--check-ui"], check=True, timeout=75)
            print("PASS Windows WebView2 launcher")
        for component in ("host", "relay"):
            out = temp / component
            if windows:
                with zipfile.ZipFile(checked(f"vanilla-{component}-win-x64.zip")) as z:
                    z.extractall(out)
            else:
                with tarfile.open(checked(f"vanilla-{component}-linux-x64.tar.gz"), "r:gz") as tar:
                    tar.extractall(out, filter="data")
            if component == "host":
                check_state(out, temp)
                panel = out / ("vanilla-panel.exe" if windows else "vanilla-panel")
                sp.run([panel, "-h"], check=True, stdout=sp.DEVNULL, stderr=sp.DEVNULL, timeout=10)
                if not windows:
                    sp.run([sys.executable, ROOT / "scripts/check-lz4.py", out / "host/liblwjgl_lz4.so"],
                           check=True)
            check_relay(out / ("vanilla-edge.exe" if windows else "vanilla-edge"), temp / (component + ".stop"))


if __name__ == "__main__":
    main()
