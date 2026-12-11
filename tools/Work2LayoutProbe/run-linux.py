#!/usr/bin/env python3
"""Offline Work2LayoutProbe: same product source, Roslyn, content-keyed receipt."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile

VERSION = '10.0.402'
RUNTIME = '10.0.13'
SDK_SHA512 = '1904a98dda2db34ba78ba3c4fb1b224455329af91c341d83547843c1839e112b04ae699ee92fa2449a8f62249196a938723078c0c60b9f65c88539d5687729c2'
INPUTS = ('global.json', 'Directory.Build.props', 'nuget.config', 'V269LayoutPolicy.cs',
          'tools/Work2LayoutProbe/Work2LayoutProbe.csproj', 'tools/Work2LayoutProbe/Program.cs',
          'tools/Work2LayoutProbe/Work2LayoutPolicyTests.cs', 'tools/Work2LayoutProbe/run-linux.py')


def digest(path, algorithm='sha256'):
    with path.open('rb') as stream:
        return hashlib.file_digest(stream, algorithm).hexdigest()


def run(args, cwd):
    return subprocess.check_output([str(arg) for arg in args], cwd=cwd, stderr=subprocess.STDOUT, text=True)


def recover(archive, sdk):
    if not sdk.exists():
        if digest(archive, 'sha512') != SDK_SHA512:
            raise RuntimeError('SDK archive SHA-512 mismatch')
        sdk.parent.mkdir(parents=True, exist_ok=True)
        temp = Path(tempfile.mkdtemp(prefix='.work2-sdk-', dir=sdk.parent))
        try:
            subprocess.run(['tar', '-xzf', str(archive), '--no-same-owner', '-C', str(temp)], check=True)
            if run([temp / 'dotnet', '--version'], temp).strip() != VERSION:
                raise RuntimeError('Unexpected SDK version')
            temp.rename(sdk)
        finally:
            if temp.exists():
                shutil.rmtree(temp)
    if run([sdk / 'dotnet', '--version'], sdk).strip() != VERSION:
        raise RuntimeError('Unexpected installed SDK version')


def main():
    import sys
    if sys.argv[1:2] == ['--cross']:
        import runpy
        sys.argv.pop(1)
        runpy.run_path(str(Path(__file__).with_name('cross-linux.py')),
                       init_globals={'recover': recover, 'digest': digest, 'VERSION': VERSION, 'RUNTIME': RUNTIME},
                       run_name='__main__')
        return
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--archive', type=Path, required=True)
    parser.add_argument('--sdk', type=Path, required=True)
    parser.add_argument('--out', type=Path, required=True)
    args = parser.parse_args()
    repo = Path(__file__).resolve().parents[2]
    sdk, out, archive = (p.resolve() for p in (args.sdk, args.out, args.archive))
    recover(archive, sdk)
    out.mkdir(parents=True, exist_ok=True)
    roslyn = sdk / 'sdk' / VERSION / 'Roslyn' / 'bincore'
    analyzers = sdk / 'sdk' / VERSION / 'Sdks' / 'Microsoft.NET.Sdk' / 'analyzers'
    config = analyzers / 'build/config/analysislevel_10_recommended.globalconfig'
    rules = [analyzers / n for n in ('Microsoft.CodeAnalysis.NetAnalyzers.dll', 'Microsoft.CodeAnalysis.CSharp.NetAnalyzers.dll')]
    refs = sorted((sdk / 'packs/Microsoft.NETCore.App.Ref' / RUNTIME / 'ref/net10.0').glob('*.dll'))
    runtime = sorted((sdk / 'shared/Microsoft.NETCore.App' / RUNTIME).glob('*'))
    if not refs or not runtime:
        raise RuntimeError('Reference or runtime pack missing')
    dependencies = [sdk / 'dotnet', *sorted(roslyn.glob('*.dll')), *refs, *rules, config,
                    *(p for p in runtime if p.is_file()), *sorted((sdk / 'host/fxr' / RUNTIME).glob('*.so'))]
    key = {'sources': {p: digest(repo / p) for p in INPUTS},
           'tools': {str(p.relative_to(sdk)): digest(p) for p in dependencies}}
    receipt = out / 'receipt.json'
    dll, rc, sarif = (out / n for n in ('Work2LayoutProbe.dll', 'Work2LayoutProbe.runtimeconfig.json', 'diagnostics.sarif'))
    artifacts = (dll, rc, sarif)
    if receipt.is_file():
        previous = json.loads(receipt.read_text())
        if (previous.get('status') == 'PASS' and previous.get('key') == key and
                all(p.is_file() and previous.get('artifacts', {}).get(p.name) == digest(p) for p in artifacts)):
            print('REUSED_PASS', previous['stdout'].strip())
            return
    receipt.unlink(missing_ok=True)
    generated = out / 'AssemblyInputs.g.cs'
    generated.write_text('global using System;\nglobal using System.Collections.Generic;\nglobal using System.IO;\nglobal using System.Linq;\nglobal using System.Net.Http;\nglobal using System.Threading;\nglobal using System.Threading.Tasks;\n[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]\n')
    sources = [repo / p for p in INPUTS if p.endswith('.cs')]
    command = [sdk / 'dotnet', roslyn / 'csc.dll', '-nologo', '-nostdlib+', '-target:exe', '-langversion:14',
               '-nullable:enable', '-optimize+', '-warnaserror+', '-deterministic+', '-out:' + str(dll),
               '-errorlog:' + str(sarif), '-analyzerconfig:' + str(config),
               *('-analyzer:' + str(p) for p in rules), *('-r:' + str(p) for p in refs), generated, *sources]
    print(run(command, repo), end='')
    rc.write_text(json.dumps({'runtimeOptions': {'tfm': 'net10.0', 'framework': {'name': 'Microsoft.NETCore.App', 'version': RUNTIME}, 'rollForward': 'Disable'}}))
    stdout = run([sdk / 'dotnet', dll], repo)
    if not stdout.startswith('PASS WORK2_LAYOUT_POLICY checks='):
        raise RuntimeError(stdout)
    result = {'status': 'PASS', 'key': key, 'stdout': stdout, 'artifacts': {p.name: digest(p) for p in artifacts}}
    pending = receipt.with_suffix('.tmp')
    pending.write_text(json.dumps(result, indent=2) + '\n')
    pending.replace(receipt)
    print(stdout, end='')


if __name__ == '__main__':
    main()
