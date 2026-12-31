"""Run against the actual simulation assemblies. Only the temporary World build gains a test range."""
from pathlib import Path
import argparse
import sys

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]
sys.path.insert(0,str(ROOT / 'tools/governance'))
import compile as engine

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--editor',type=Path,required=True)
    parser.add_argument('--output',type=Path,required=True)
    args = parser.parse_args()
    dest = args.output.resolve()
    dest.mkdir(parents=True,exist_ok=False)
    # Use the very same Unity probe source, compiled into the test runner.
    (dest/'EngageStudy.cs').write_text(
        (HERE/'EngageStudy.cs').read_text(encoding='utf8')+'\n'+
        (ROOT/'UnityStrategy/Assets/Fogvale/Testing/FireScenarios.cs').read_text(encoding='utf8'),encoding='utf8')
    (dest/'StudyArena.cs').write_bytes((HERE/'StudyArena.cs').read_bytes())
    engine.STRATEGY = dest
    engine.FIXTURE['EngageStudy'] = 'StudyArena.cs'
    engine.build(args.editor.resolve(),dest,'EngageStudy',[dest])

if __name__ == '__main__':
    main()
