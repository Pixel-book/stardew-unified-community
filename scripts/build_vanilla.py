"""Allowlist-only release packaging. No farm, .env file, or game binary goes into a release."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import platform
import subprocess
import tarfile
import tempfile
import time
import zipfile

ROOT = Path(__file__).resolve().parents[1]
PROJECT = ROOT / 'src/Unified.VanillaHost'
EDGE = ROOT / 'src/vanilla-edge'
DEPLOY = ROOT / 'deploy/vanilla'


def run(*args, cwd=ROOT, **kwargs):
    return subprocess.run(args, cwd=cwd, check=True, **kwargs)


def build_host(game, no_restore):
    if not game or not (game / 'Stardew Valley.dll').is_file():
        raise SystemExit('Specify --game <your local installation> or --relay-only.')
    flags = ['--no-restore'] if no_restore else []
    run('dotnet', 'build', PROJECT, '-c', 'Release', '-p:GamePath=' + str(game.resolve()),
        '-p:UseSharedCompilation=false', '--nologo', *flags)
    build = PROJECT / 'bin/Release/net8.0'
    files = {'host/' + name: build / name for name in (
        'Unified.VanillaHost.dll', 'Unified.VanillaHost.runtimeconfig.json',
        'Unified.VanillaHost.deps.json', '0Harmony.dll')}
    assets = json.loads((PROJECT / 'obj/project.assets.json').read_text(encoding='utf-8-sig'))
    package = next(v['path'] for k, v in assets['libraries'].items() if k.startswith('Lib.Harmony/'))
    files['host/LICENSE.Harmony.txt'] = next(Path(p) / package / 'LICENSE' for p in assets['packageFolders']
                                             if (Path(p) / package / 'LICENSE').is_file())
    return files


def build_bridge(supplied, work):
    library = supplied or work / 'liblwjgl_lz4.so'
    if not supplied:
        if platform.system() != 'Linux' or platform.machine() not in ('x86_64', 'amd64'):
            raise SystemExit('For cross-compilation pass --linux-bridge pointing to the built x64 project LZ4 adapter.')
        run('cc', '-shared', '-fPIC', '-O2', '-o', library,
            ROOT / 'src/Unified.Client.Mobile/Native/lwjgl_lz4_bridge.c', '-llz4')
    data = library.read_bytes()
    if (data[:6] != b'\x7fELF\x02\x01' or data[16:20] != b'\x03\x00\x3e\x00' or
            b'liblz4.so.1' not in data or b'Java_org_lwjgl_util_lz4_LZ4_nLZ4_1decompress_1safe' not in data):
        raise SystemExit('Expected the x86_64 shared adapter linked against system liblz4.so.1')
    return library


def archive(files, target, windows):
    for name, src in files.items():
        if not src.is_file() or src.is_symlink() or not src.stat().st_size:
            raise RuntimeError(f'Invalid input for {name}: {src}')
    if windows:
        with zipfile.ZipFile(target, 'x', compression=zipfile.ZIP_DEFLATED) as output:
            for name, src in files.items():
                output.write(src, name)
    else:
        with tarfile.open(target, 'x:gz', format=tarfile.GNU_FORMAT) as output:
            for name, src in files.items():
                info = tarfile.TarInfo(name)
                info.mode = 0o755 if name in ('vanilla-edge', 'vanilla-panel', 'start.sh', 'panel.sh') else 0o644
                info.size = src.stat().st_size
                with src.open('rb') as stream:
                    output.addfile(info, stream)
    digest = hashlib.sha256(target.read_bytes()).hexdigest()
    print(target, digest, flush=True)
    return digest + '  ' + target.name + '\n'


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--game', type=Path)
    parser.add_argument('--target', choices=('linux-x64', 'win-x64', 'both'), default='both')
    parser.add_argument('--linux-bridge', type=Path)
    parser.add_argument('--relay-only', action='store_true')
    parser.add_argument('--no-restore', action='store_true', help='Use the existing NuGet restore on an offline builder')
    parser.add_argument('--output', type=Path, help='New destination directory, never overwritten')
    args = parser.parse_args()
    out = args.output or ROOT / 'artifacts/vanilla' / time.strftime('%Y%m%d-%H%M%S')
    out.mkdir(parents=True, exist_ok=False)
    host = {} if args.relay_only else build_host(args.game, args.no_restore)
    go = Path(run('go', 'env', 'GOROOT', cwd=EDGE, capture_output=True, text=True).stdout.strip())
    common = {'README.zh-CN.md': ROOT / 'README.md', 'LICENSE': ROOT / 'LICENSE', 'THIRD_PARTY.md': ROOT / 'THIRD_PARTY.md', 'LICENSE.Go.txt': go / 'LICENSE'}
    for name in ('frpc.toml.example', 'frps.toml.example'):
        common[name] = DEPLOY / name
    targets = ('linux-x64', 'win-x64') if args.target == 'both' else (args.target,)
    checksums = []
    with tempfile.TemporaryDirectory(dir=out, prefix='build-') as work:
        for target in targets:
            windows = target == 'win-x64'
            suffix = target + ('.zip' if windows else '.tar.gz')
            binary = 'vanilla-edge.exe' if windows else 'vanilla-edge'
            edge = Path(work) / binary
            env = dict(os.environ, GOOS='windows' if windows else 'linux', GOARCH='amd64', CGO_ENABLED='0')
            run('go', 'build', '-buildvcs=false', '-trimpath', '-ldflags=-s -w', '-o', edge.resolve(), '.', cwd=EDGE, env=env)
            files = {**common, binary: edge}
            if windows:
                files['Start-Vanilla.ps1'] = DEPLOY / 'Start-Vanilla.ps1'
            else:
                for name in ('start.sh', 'stardew-vanilla.service', 'stardew-vanilla.socket', 'stardew-vanilla.conf.example'):
                    files[name] = DEPLOY / name
            checksums.append(archive(files, out / ('vanilla-relay-' + suffix), windows))
            if not args.relay_only:
                files.update(host)
                panel = Path(work) / ('vanilla-panel.exe' if windows else 'vanilla-panel')
                run('go', 'build', '-buildvcs=false', '-trimpath', '-ldflags=-s -w', '-o', panel.resolve(), '.',
                    cwd=ROOT / 'src/vanilla-panel', env=env)
                files[panel.name] = panel
                launcher = 'Start-Panel.ps1' if windows else 'panel.sh'
                files[launcher] = DEPLOY / launcher
                if not windows:
                    files['host/liblwjgl_lz4.so'] = build_bridge(args.linux_bridge, Path(work))
                    for name in ('Dockerfile', '.dockerignore', 'compose.yaml'):
                        files[name] = DEPLOY / name
                checksums.append(archive(files, out / ('vanilla-host-' + suffix), windows))
    (out / 'SHA256SUMS').write_text(''.join(checksums), encoding='ascii', newline='\n')


if __name__ == '__main__':
    main()
