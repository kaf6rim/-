"""Inspect the runtime construction geometry without uploading Unity meshes."""
import argparse
import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile

here = Path(__file__).resolve().parent
repo = here.parents[4]
source = repo / 'UnityStrategy/Assets/Fogvale'


def export(editor, dest):
    data = editor / 'Data'
    sdk = data / 'DotNetSdk'
    refs = sorted((sdk / 'packs/Microsoft.NETCore.App.Ref').glob('*/ref/net10*'))[-1]
    compiler = sorted(sdk.glob('sdk/*/Roslyn/bincore/csc.dll'))[-1]
    module = data / 'Managed/UnityEngine/UnityEngine.CoreModule.dll'
    view = source / 'View/Presentation'
    fort = (view / 'FortMesh.cs').read_text(encoding='utf-8')
    works = (view / 'IndustrialWorks.cs').read_text(encoding='utf-8')
    # Keep the runtime vertex generation. Replace Unity-native upload and zero yaw only.
    fort = fort[:fort.index('        void Beam(')].replace(
        'Quaternion.Euler(0,degrees,0)',
        'degrees==0?Quaternion.identity:throw new System.Exception("nonzero yaw")'
    ) + '    }\n}\n'
    works = (works[:works.index('            var mesh=new Mesh')] + '            return null;\n'
             + works[works.index('        }\n\n        // The local frame'):])
    dest.mkdir(parents=True, exist_ok=False)
    with tempfile.TemporaryDirectory() as tmp:
        work = Path(tmp)
        shutil.copyfile(module, work / module.name)
        shutil.copyfile(compiler.with_name('csc.runtimeconfig.json'), work / 'probe.runtimeconfig.json')
        (work / 'Fort.cs').write_text(fort, encoding='utf-8')
        (work / 'Works.cs').write_text(works, encoding='utf-8')
        files = [*sorted((source / 'World').rglob('*.cs')), work / 'Fort.cs', work / 'Works.cs', here / 'Probe.cs']
        args = ['/nostdlib+', '/optimize+', '/langversion:9', '/deterministic+', '/target:exe',
                '/out:probe.dll', *(f'/reference:"{i}"' for i in sorted(refs.glob('*.dll'))),
                f'/reference:"{module}"', *(f'"{i}"' for i in files)]
        (work / 'probe.rsp').write_text('\n'.join(args), encoding='utf-8')
        subprocess.run([sdk / 'dotnet.exe', compiler, '/nologo', '/noconfig', '@probe.rsp'], cwd=work, check=True)
        output = subprocess.check_output([sdk / 'dotnet.exe', work / 'probe.dll'], cwd=dest, text=True)
    (dest / 'geometry.txt').write_text(output, encoding='utf-8')
    counts = {k: int(v) for k, v in re.findall(r'^(\S+) trim=(\d+)', output, re.M)}
    for key in ['empty', 'demolished', 'closed', 'low-cut', 'short-cut', 'flat-open', 'crater']:
        if counts[key]:
            raise ValueError('Unexpected geometry in ' + key)
    for key in ['field', 'ramp', 'wide', 'bore', 'incline']:
        if counts[key] <= 0:
            raise ValueError('Missing geometry in ' + key)
    if not (counts['initial'] == counts['remembered'] == counts['bridge']
            > counts['broken'] == counts['seen'] > 0):
        raise ValueError('Damage or fog-of-war snapshot changed')
    print(output)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('output', type=Path)
    parser.add_argument('--editor', type=Path, default=os.getenv('FOGVALE_EDITOR'))
    args = parser.parse_args()
    if not args.editor:
        parser.error('Set FOGVALE_EDITOR or pass --editor')
    export(args.editor.resolve(), args.output.resolve())
