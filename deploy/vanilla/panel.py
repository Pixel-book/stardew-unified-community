#!/usr/bin/env python3
"""Private Linux panel. The installation, game assets and farm data live in separate directories."""
import argparse
import getpass
import hashlib
import ipaddress
import json
import os
from pathlib import Path
import shutil
import ssl
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parent
BINARY = ROOT / "vanilla-panel"


def addresses(value, cidr):
    ip = ipaddress.IPv4Address(value)
    lan = ipaddress.IPv4Network(cidr, strict=True)
    local = ("127.0.0.0/8", "10.0.0.0/8", "172.16.0.0/12", "192.168.0.0/16")
    if ip not in lan or not any(lan.subnet_of(ipaddress.IPv4Network(block)) for block in local):
        raise ValueError("面板仅允许本机或完整的家庭网段。请同时设置 --listen 和 --lan。")
    if str(ip) == "127.0.0.1":
        raise ValueError("已为游戏进程保留这个地址。请使用默认回环地址或本机的局域网地址。")
    return str(ip), str(lan)


def required(name):
    path = shutil.which(name)
    if not path:
        raise ValueError("缺少 " + name)
    return str(Path(path).resolve())


def init(args, home):
    game = args.init.expanduser().resolve(strict=True)
    ip, lan = addresses(args.listen, args.lan)
    if home.exists() or home.is_symlink():
        raise ValueError("数据目录已存在，不会覆盖。启动已有面板时不要加 --init。")
    if any(root == home or root in home.parents for root in (ROOT, game)):
        raise ValueError("请把面板数据放在应用和游戏目录外。")
    if not (game / "Stardew Valley.dll").is_file() or not (game / "Content/Maps").is_dir():
        raise ValueError("游戏目录缺少主程序或地图数据。")
    dotnet, openssl = required("dotnet"), required("openssl")
    if args.password_stdin:
        password = sys.stdin.readline().rstrip("\r\n")
    else:
        if not sys.stdin.isatty():
            raise ValueError("请在终端交互设置密码，或使用 --password-stdin。")
        password = getpass.getpass("设置面板账号 owner 的密码（至少 12 个字符） ")
        if password != getpass.getpass("再次输入密码 "):
            raise ValueError("密码不一致。")
    if len(password) < 12 or len(password.encode()) > 256 or not password.strip():
        raise ValueError("密码至少 12 个字符，最多 256 字节。")
    home.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix=".panel-", dir=home.parent) as tmp:
        working = Path(tmp)
        seed = working / "data"
        seed.mkdir()
        (seed / "addons").mkdir()
        subprocess.run([openssl, "req", "-newkey", "ec", "-pkeyopt", "ec_paramgen_curve:prime256v1",
                        "-x509", "-sha256", "-nodes", "-days", "365", "-subj", "/CN=Unified LAN",
                        "-addext", "subjectAltName=IP:" + ip, "-addext", "basicConstraints=critical,CA:FALSE",
                        "-addext", "extendedKeyUsage=serverAuth",
                        "-keyout", seed / "panel.key", "-out", seed / "panel.crt"], check=True)

        def configure(folder):
            cfg = dict(listen=f"{ip}:{args.port}", lan=lan, data=str(folder), engine=str(ROOT),
                       game=str(game), addons=str(folder / "addons"), dotnet=dotnet,
                       cert=str(folder / "panel.crt"), key=str(folder / "panel.key"), firstPort=args.first_port)
            path = seed / "config.json"
            path.write_text(json.dumps(cfg, indent=2) + "\n", encoding="utf-8")
            return path

        cfg = configure(seed)
        subprocess.run([BINARY, "-config", cfg, "-setup"], input=(password + "\n").encode(), check=True)
        subprocess.run([BINARY, "-config", cfg, "-check"], check=True)
        configure(home)
        if home.exists() or home.is_symlink():
            raise ValueError("目录已被其他进程创建，未覆盖。")
        seed.rename(home)


def main():
    p = argparse.ArgumentParser(description="Stardew Unified · Linux 局域网面板")
    p.add_argument("--home", type=Path, default=Path.home() / ".local/share/unified-community/panel")
    p.add_argument("--init", type=Path, metavar="GAME", help="首次创建，传入游戏目录")
    p.add_argument("--password-stdin", action="store_true", help="仅首次创建，从标准输入读取一行密码")
    p.add_argument("--listen", default="127.0.0.2")
    p.add_argument("--lan", default="127.0.0.0/8")
    p.add_argument("--port", type=int, default=8462)
    p.add_argument("--first-port", type=int, default=24642)
    p.add_argument("--check", action="store_true")
    args = p.parse_args()
    os.umask(0o077)
    if os.name != "posix" or os.geteuid() == 0:
        raise ValueError("请用普通 Linux 用户运行面板。")
    home = args.home.expanduser().absolute()
    if home.is_symlink():
        raise ValueError("数据目录不能是符号链接。")
    home = home.resolve()
    if args.init:
        init(args, home)
    elif any(k.split("=")[0] in ("--listen", "--lan", "--port", "--first-port", "--password-stdin") for k in sys.argv[1:]):
        raise ValueError("网络和密码参数仅供首次创建。已有面板从本机 config.json 读取配置。")
    config = home / "config.json"
    cfg = json.loads(config.read_text(encoding="utf-8"))
    certificate = ssl.PEM_cert_to_DER_cert(Path(cfg["cert"]).read_text(encoding="ascii"))
    print("https://" + cfg["listen"] + "  owner", flush=True)
    print("TLS SHA-256  " + hashlib.sha256(certificate).hexdigest(), flush=True)
    print("数据目录  " + str(home), flush=True)
    os.execv(BINARY, [str(BINARY), "-config", str(config)] + (["-check"] if args.check else []))


if __name__ == "__main__":
    try:
        main()
    except (ValueError, OSError, subprocess.CalledProcessError, KeyError) as error:
        sys.exit("panel: " + str(error))
