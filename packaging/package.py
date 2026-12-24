"""Build installable BobbyGames 0.1 preview packages from checked-in sources + compiled DLL."""
from pathlib import Path
import zipfile
import sys
import shutil

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "dist"
OUT.mkdir(exist_ok=True)
DLL = Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "addons/BobbyScanner/bin/Release/net462/BobbyScanner.dll"
assert DLL.is_file(), f"Build scanner first: {DLL}"

def pack(path, entries):
    with zipfile.ZipFile(path, 'w', zipfile.ZIP_DEFLATED) as z:
        for name, content in entries.items():
            if isinstance(content, Path):
                z.write(content, name)
            else:
                z.writestr(name, content)
    with zipfile.ZipFile(path) as z:
        assert z.testzip() is None

pack(OUT / 'BobbyGames-SmartScanner-0.1.0.pext', {
    'extension.yaml': ROOT / 'addons/BobbyScanner/extension.yaml',
    'BobbyScanner.dll': DLL,
    'LICENSE.md': ROOT / 'LICENSE.md',
})
for mode in ('Desktop', 'Fullscreen'):
    base = ROOT / f'source/Playnite.{mode}App/Themes/{mode}/Default'
    manifest = f'Id: BobbyGames_{mode}_0a873d01-06f5-4558-b125-57c0c1a8efa0\nName: BobbyGames {mode}\nAuthor: RobHoldings\nVersion: 0.1.0\nThemeApiVersion: 2.10.0\nMode: {mode}\n'
    files = {'theme.yaml': manifest, 'Constants.xaml': base/'Constants.xaml', 'LICENSE.md': ROOT/'LICENSE.md'}
    if mode == 'Fullscreen':
        files['Views/Main.xaml'] = base/'Views/Main.xaml'
    pack(OUT / f'BobbyGames-{mode}-0.1.0.pthm', files)
pack(OUT / 'BobbyGames-v0.1.0-Preview.zip', {
    p.name: p for p in OUT.glob('*.pext')
} | {
    p.name: p for p in OUT.glob('*.pthm')
} | {
    'README.txt': ROOT/'packaging/README.txt',
    'Install-BobbyGames.ps1': ROOT/'packaging/Install-BobbyGames.ps1',
    'LICENSE.md': ROOT/'LICENSE.md',
})
print("Packaged:", *[p.name for p in sorted(OUT.iterdir())], sep="\n")
