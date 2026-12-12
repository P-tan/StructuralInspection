"""Measure MSBuild and compile a second assembly with no analyzer. Run on net10 with SDK 11."""
from pathlib import Path
from statistics import median
from subprocess import run, PIPE, STDOUT
import tempfile
from time import perf_counter

here = Path(__file__).resolve().parent.parent
repo = here.parents[2]
dll = repo / 'src/StructuralInspection/bin/Release/net10.0/StructuralInspection.dll'
gen = repo / 'src/StructuralInspection.Generator/bin/Release/netstandard2.0/StructuralInspection.Generator.dll'
assert dll.exists() and gen.exists()
def command(*args, folder):
    start = perf_counter()
    result = run(['dotnet', *args], cwd=folder, stdout=PIPE, stderr=STDOUT, text=True)
    elapsed = (perf_counter() - start) * 1000
    if result.returncode:
        raise RuntimeError(result.stdout)
    return elapsed

def project(folder, items, defines='', kind='Library'):
    folder.mkdir()
    (folder / 'Example.csproj').write_text(f"""<Project Sdk="Microsoft.NET.Sdk">
    <PropertyGroup>
      <OutputType>{kind}</OutputType><TargetFramework>net10.0</TargetFramework>
      <AssemblyName>{folder.name}</AssemblyName><DefineConstants>{defines}</DefineConstants>
      <Nullable>enable</Nullable><ImplicitUsings>enable</ImplicitUsings>
    </PropertyGroup>
    <ItemGroup>
      <Reference Include="StructuralInspection"><HintPath>{dll}</HintPath></Reference>
      {items}
    </ItemGroup>
</Project>""")
    command('restore', '--source', 'https://api.nuget.org/v3/index.json', '-warnaserror', folder=folder)

build = ['build', '--no-restore', '-c', 'Release', '-warnaserror']
configs = {'Plain':'', 'Original':'', 'A':'SI_TYPED_FIELDS', 'Scoped':'SI_TYPED_FIELDS;SI_SCOPED_ROWS'}
def fixture(root, mode):
    folder = root / mode
    items = '' if mode == 'Plain' else f'<Analyzer Include="{gen}" />'
    if mode in ('A','Scoped'):
        items += f'<Compile Include="{here / "TypedField.cs"}" />'
    project(folder, items, configs[mode])
    model = '''using StructuralInspection;
#if SI_SCOPED_ROWS
[TypedSpike.GenerateTypedFields]
#endif
[GenerateFieldCatalog("cost")]
public sealed partial class Model {
'''
    model += ''.join(f'public int P{i:03} {{ get; init; }}\n' for i in range(1,501)) + '}\n'
    (folder / 'Model.cs').write_text(model)
    return folder

if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as tmp:
        root = Path(tmp)
        folders = [fixture(root, mode) for mode in configs]
        times = {name:[] for name in configs}
        for i in range(5):
            for f in folders[i%4:] + folders[:i%4]:
                extra = f / 'Other.cs'
                extra.write_text('public class Other { public int X => 1; }')
                full = command(*build, '-t:Rebuild', folder=f)
                noop = command(*build, folder=f)
                extra.write_text('public class Other { public int X => 2; }')
                edit = command(*build, folder=f)
                if i:
                    times[f.name].append((full, noop, edit))
                    print(f.name, i, round(full), round(noop), round(edit), flush=True)
        print('mode median-rebuild-ms median-unchanged-ms median-other-edit-ms')
        for name, values in times.items():
            print(name, *[round(median(x)) for x in zip(*values)])
        app = root / 'App'
        project(app, f'<Reference Include="Scoped"><HintPath>{root}/Scoped/bin/Release/net10.0/Scoped.dll</HintPath></Reference>', kind='Exe')
        (app / 'Program.cs').write_text('''using TypedSpike;
    using StructuralInspection;
    var prepared = Model.CreateFieldCatalog().Prepare(Model.Fields.P001.Select());
    var a = new Model { P001 = 7 };
    var b = new Model { P001 = 9 };
    if (prepared.Read(a).Single() is not FieldValue.Present { Scalar.Value: 7 } ||
        prepared.Compare(a,b).Changes.Single() is not Change.Modified { After: InspectionNode.Scalar { Value: 9 } })
        throw new InvalidOperationException();
    ''')
        command(*build, folder=app)
        command('bin/Release/net10.0/App.dll', folder=app)
        print('Second assembly without SI generator: PASS')
