"""Build a disposable engine-free experiment. Release verification uses separate asmdefs."""
import hashlib, json, os, subprocess, sys
from pathlib import Path

def main():
    world, output, *fixtures = sys.argv[1:]
    out = Path(output).resolve()
    out.mkdir(parents=True, exist_ok=False)
    sdk = Path(os.environ['FOGVALE_EDITOR'])/'Data/DotNetSdk'
    compiler = sorted(sdk.glob('sdk/*/Roslyn/bincore/csc.dll'))[-1]
    rt = json.loads(compiler.with_name('csc.runtimeconfig.json').read_text(encoding='utf-8-sig'))['runtimeOptions']
    refs = sorted((sdk/'packs/Microsoft.NETCore.App.Ref').glob('*/ref/'+rt['tfm']))[-1]
    files = [*sorted(Path(world).rglob('*.cs')), *map(Path, fixtures)]
    def hashes():
        return {str(f): hashlib.sha256(f.read_bytes()).hexdigest() for f in files}
    before = hashes()
    flags = ['/nostdlib+', '/optimize+', '/langversion:9', '/deterministic+', '/target:exe',
             f'/out:"{out}/probe.dll"', *(f'/reference:"{f}"' for f in sorted(refs.glob('*.dll'))),
             *(f'"{f.resolve()}"' for f in files)]
    rsp = out/'probe.rsp'
    rsp.write_text('\n'.join(flags)+'\n',encoding='utf-8-sig')
    subprocess.run([sdk/'dotnet.exe',compiler,'/nologo','/noconfig','@'+str(rsp)], check=True)
    if hashes()!=before:
        raise RuntimeError('inputs changed while compiling')
    (out/'inputs.json').write_text(json.dumps(before,indent=1))
    (out/'probe.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':rt}))

if __name__ == '__main__':
    main()
