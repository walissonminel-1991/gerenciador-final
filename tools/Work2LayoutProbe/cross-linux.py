"""Offline Roslyn Windows compile mode; invoked by run-linux.py --cross.
Not a NuGet restore, publish, package-signature verification or native test.
"""
import argparse
import json
from pathlib import Path
import subprocess
import xml.etree.ElementTree as ET
import zipfile

PINS = {
    'microsoft.windowsdesktop.app.ref.10.0.13': '0a3a1df1fdcc315d3eb636ccded23ba1ba43bb32557dcf75c0d9adf2c6560480',
    'microsoft.windows.sdk.net.ref.10.0.26100.57': 'eaa0e3b938319f75beac5c046c84ef57212c2743e9263e0db33b2019ab70b524',
    'yamldotnet.18.1.0': '59ffe65ade67ad9d886267f877b634a450363cb81b94e19db9ca4c36461416f6',
    'microsoft.windowspackagemanager.cominterop.1.29.380': '09656d66cf4f5d101ea4ed3fedb0733ca76fa224dfe6ad758be247903e9de696',
}
USINGS = ''.join('global using ' + n + ';\n' for n in ('System', 'System.Collections.Generic', 'System.Drawing', 'System.IO', 'System.Linq', 'System.Net.Http', 'System.Threading', 'System.Threading.Tasks', 'System.Windows.Forms'))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for name in ('archive', 'sdk', 'out', 'feed', 'packages'):
        parser.add_argument('--' + name, required=True, type=Path)
    a = parser.parse_args()
    sdk, out, feed, packages = (p.resolve() for p in (a.sdk, a.out, a.feed, a.packages))
    recover(a.archive.resolve(), sdk)
    root = Path(__file__).resolve().parents[2]
    if out.is_relative_to(root) or packages.is_relative_to(root):
        raise RuntimeError('Build and package directories must be outside source tree')
    out.mkdir(parents=True, exist_ok=True)
    # Accept only the previously received bytes; repair only missing extracted files.
    def member(pin, path):
        package = feed / (pin + '.nupkg')
        with zipfile.ZipFile(package) as z:
            data = z.read(path)
        # Cache by exact pin, independent of original NuGet cache layout.
        target = packages / pin / path
        if target.exists() and target.read_bytes() != data:
            raise RuntimeError('Extracted member differs: ' + str(target))
        if not target.exists():
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(data)
        return target
    for pin, expected in PINS.items():
        if digest(feed / (pin + '.nupkg')) != expected:
            raise RuntimeError('Package SHA-256 mismatch: ' + pin)
    desk, win, yaml, winget = PINS
    core = sdk / 'packs/Microsoft.NETCore.App.Ref' / RUNTIME
    roslyn = sdk / 'sdk' / VERSION / 'Roslyn/bincore'
    refs = {p.name: p for p in sorted((core / 'ref/net10.0').glob('*.dll'))}
    for f in ET.parse(member(desk, 'data/FrameworkList.xml')).getroot():
        if f.get('Type') == 'Managed' and 'WindowsForms' in f.get('Profile', '').split(';'):
            p = member(desk, f.get('Path'))
            refs[p.name] = p
    for pin, path in ((win, 'lib/net8.0/Microsoft.Windows.SDK.NET.dll'), (win, 'lib/net8.0/WinRT.Runtime.dll'), (yaml, 'lib/net10.0/YamlDotNet.dll'), (winget, 'lib/net8.0-windows10.0.26100.0/Microsoft.Management.Deployment.CsWinRTProjection.dll')):
        p = member(pin, path)
        refs[p.name] = p
    generators = [core / 'analyzers/dotnet/cs/System.Text.RegularExpressions.Generator.dll', member(desk, 'analyzers/dotnet/System.Windows.Forms.Analyzers.dll'), member(desk, 'analyzers/dotnet/cs/System.Windows.Forms.Analyzers.CSharp.dll')]
    project = root / 'GerenciadorAplicativos.csproj'
    test_project = root / 'TestesLayout/TestesLayout.csproj'
    prod = ET.parse(project).getroot()
    test = ET.parse(test_project).getroot()
    tfm = 'net10.0-windows10.0.26100.0'
    if any(p.findtext('.//TargetFramework') != tfm or p.findtext('.//UseWindowsForms') != 'true' for p in (prod, test)):
        raise RuntimeError('Project target changed; review compiler mapping')
    if {(e.get('Include'), e.get('Version')) for e in prod.iter('PackageReference')} != {('YamlDotNet', '18.1.0'), ('Microsoft.WindowsPackageManager.ComInterop', '1.29.380')}:
        raise RuntimeError('Package references changed; review compiler mapping')
    def cs_files(base):
        return {p for p in base.rglob('*.cs') if not set(p.relative_to(base).parts[:-1]) & {'bin', 'obj', '.git'}}
    excluded = {p for e in prod.iter('Compile') for pattern in e.get('Remove', '').split(';') if pattern for p in root.glob(pattern)}
    sources = sorted(cs_files(root) - excluded)
    tests = sorted(cs_files(root / 'TestesLayout') | {(test_project.parent / e.get('Include')).resolve() for e in test.iter('Compile') if e.get('Include')})
    resources = [(root / e.get('Include'), e.get('LogicalName')) for e in prod.iter('EmbeddedResource')]
    if any(not n for _, n in resources) or not sources or not tests:
        raise RuntimeError('Source/resource mapping incomplete')
    inputs = [project, test_project, root/'global.json', root/'Directory.Build.props', root/'nuget.config', root/'BetaTelemetryPolicy.props', root/'app.manifest', root/'Assets/GerenciadorFinal.ico', Path(__file__), Path(__file__).with_name('run-linux.py'), *sources, *tests, *(p for p, _ in resources)]
    runtime = sdk / 'shared/Microsoft.NETCore.App' / RUNTIME
    tools = [sdk/'dotnet', *sorted(roslyn.glob('*')), *runtime.glob('*'), *sorted((sdk/'host/fxr'/RUNTIME).glob('*.so')), *refs.values(), *generators]
    key = {'inputs': {str(p.relative_to(root)): digest(p) for p in inputs}, 'tools': {str(p): digest(p) for p in tools if p.is_file()}, 'packages': PINS}
    receipt = out/'cross-receipt.json'
    names = ('GerenciadorFinal.dll', 'TestesLayout.dll', 'compile.log', 'tests-compile.log', 'diagnostics.sarif', 'tests-diagnostics.sarif')
    if receipt.is_file():
        old = json.loads(receipt.read_text())
        if old.get('status') == 'PASS' and old.get('key') == key and all((out/n).is_file() and old['artifacts'].get(n) == digest(out/n) for n in names):
            print('REUSED_PASS WORK2_CROSS_COMPILE')
            return
    receipt.unlink(missing_ok=True)
    version = prod.findtext('.//Version')
    if prod.findtext('.//ApplicationHighDpiMode') != 'PerMonitorV2' or prod.findtext('.//GfBetaProfile') != 'local':
        raise RuntimeError('Build profile changed; review compiler mapping')
    metadata = {'GfBetaProfile': 'local', **{e.findtext('_Parameter1'): e.findtext('_Parameter2') for e in prod.iter('AssemblyAttribute') if not e.get('Condition') and e.findtext('_Parameter1') in ('GfBuildChannel', 'GfPrivacyNoticeVersion')}}
    if set(metadata) != {'GfBetaProfile', 'GfBuildChannel', 'GfPrivacyNoticeVersion'}:
        raise RuntimeError('Assembly metadata changed')
    shared = USINGS + '[assembly: System.Runtime.Versioning.SupportedOSPlatform("Windows10.0.26100.0")]\n'
    g = out/'SdkInputs.g.cs'
    g.write_text(shared + ''.join('[assembly: System.Reflection.' + n + '(' + json.dumps(version) + ')]\n' for n in ('AssemblyVersion', 'AssemblyFileVersion', 'AssemblyInformationalVersion')) + '[assembly: System.Runtime.Versioning.TargetFramework(".NETCoreApp,Version=v10.0", FrameworkDisplayName=".NET 10.0")]\n[assembly: System.Runtime.Versioning.TargetPlatform("Windows10.0.26100.0")]\n' + ''.join('[assembly: System.Reflection.AssemblyMetadata(' + json.dumps(k) + ', ' + json.dumps(v) + ')]\n' for k, v in metadata.items()))
    tg = out/'TestSdkInputs.g.cs'
    tg.write_text(shared)
    config = out/'sdk.globalconfig'
    config.write_text('is_global = true\n' + ''.join('build_property.' + k + ' = ' + v + '\n' for k, v in {'RootNamespace': 'GerenciadorAplicativos', 'ProjectDir': str(root)+'/', 'ApplicationHighDpiMode': 'PerMonitorV2', 'ApplicationVisualStyles': 'true', 'ApplicationUseCompatibleTextRendering': 'false', 'ApplicationManifest': 'app.manifest', 'TargetFramework': tfm, 'TargetFrameworkIdentifier': '.NETCoreApp', 'TargetFrameworkVersion': 'v10.0', 'TargetPlatformMinVersion': '10.0.26100.0', 'TargetPlatformIdentifier': 'Windows'}.items()))
    common = ['-nologo', '-nostdlib+', '-platform:x64', '-langversion:14', '-nullable:enable', '-optimize+', '-deterministic+', '-warnaserror:CS8600,CS8604', *('-r:'+str(p) for p in refs.values()), *('-analyzer:'+str(p) for p in generators)]
    def compile_unit(args, log):
        proc = subprocess.run([str(sdk/'dotnet'), str(roslyn/'csc.dll'), *common, *map(str, args)], cwd=root, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
        (out/log).write_text(proc.stdout)
        if proc.returncode:
            raise RuntimeError(proc.stdout)
    compile_unit(['-target:winexe', '-define:GF_BETA,GF_BETA_LOCAL,NET,NET10_0,NETCOREAPP,WINDOWS,WINDOWS10_0_26100_0', '-out:'+str(out/names[0]), '-errorlog:'+str(out/names[4]), '-analyzerconfig:'+str(config), '-win32manifest:'+str(root/'app.manifest'), '-win32icon:'+str(root/'Assets/GerenciadorFinal.ico'), *('-resource:'+str(p)+','+n for p,n in resources), g, *sources], names[2])
    compile_unit(['-target:exe', '-out:'+str(out/names[1]), '-errorlog:'+str(out/names[5]), '-r:'+str(out/names[0]), tg, *tests], names[3])
    result = {'status': 'PASS', 'scope': 'Direct Roslyn compile only; no restore, signature audit, publish or Windows execution', 'key': key, 'product_sources': len(sources), 'test_sources': len(tests), 'references': len(refs), 'artifacts': {n: digest(out/n) for n in names}, 'warnings': {n: [line for line in (out/n).read_text().splitlines() if 'warning ' in line] for n in names[2:4]}}
    temp = receipt.with_suffix('.tmp')
    temp.write_text(json.dumps(result, indent=2)+'\n')
    temp.replace(receipt)
    print('PASS WORK2_CROSS_COMPILE product=' + str(len(sources)) + ' tests=' + str(len(tests)) + ' refs=' + str(len(refs)))


if __name__ == '__main__':
    main()
