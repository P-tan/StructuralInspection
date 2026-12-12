"""Check the effect of compiling the spike's helper types into two domain DLLs."""
from measure import build, command, configs, gen, here, project
from pathlib import Path
import subprocess
import tempfile

with tempfile.TemporaryDirectory() as temp:
    root = Path(temp)
    references = []
    for name in ('Reading', 'Offset'):
        folder = root / name
        project(folder, f'<Analyzer Include="{gen}" /><Compile Include="{here}/TypedField.cs" />', configs['Scoped'])
        (folder / 'Model.cs').write_text(f'''using StructuralInspection;
[TypedSpike.GenerateTypedFields, GenerateFieldCatalog("{name}")]
public sealed partial record {name}(int Amount);
''')
        command(*build, folder=folder)
        references.append(f'<Reference Include="{name}"><HintPath>{folder}/bin/Release/net10.0/{name}.dll</HintPath></Reference>')
    app = root / 'App'
    project(app, ''.join(references), kind='Exe')
    code = '''using TypedSpike;
using StructuralInspection;
var catalog = Reading.CreateFieldCatalog().Extend(Offset.CreateFieldCatalog(), r => new Offset(r.Amount + 5));
var left = Reading.Fields.Amount.Select();
var right = Offset.Fields.Amount.Select();
if (catalog.Prepare(left).Read(new Reading(10)).Single() is not FieldValue.Present { Scalar.Value: 10 } ||
    catalog.Prepare(right).Read(new Reading(10)).Single() is not FieldValue.Present { Scalar.Value: 15 })
    throw new InvalidOperationException();
var results = catalog.Prepare(left, right).Read(new Reading(10));
if (!results.OfType<FieldValue.Present>().Select(x => x.Scalar.Value).SequenceEqual(new object[] { 10, 15 }))
    throw new InvalidOperationException();
'''
    program = app / 'Program.cs'
    program.write_text(code)
    negative = subprocess.run(['dotnet', *build], cwd=app, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True)
    errors = {line for line in negative.stdout.splitlines() if ': error ' in line}
    if not negative.returncode or not errors or any('Program.cs(9,' not in e or 'CS1503' not in e for e in errors):
        raise RuntimeError(negative.stdout)
    print('Two private copies of the trial helper: mixed selection rejected at Prepare (CS1503).')
    program.write_text(code.replace('Prepare(left, right)', 'Prepare(left, new FieldSelection(Offset.Fields.Amount.Reference))'))
    command(*build, folder=app)
    command('bin/Release/net10.0/App.dll', folder=app)
    print('Separate typed selections and explicit raw reference composition: PASS')

    # Positive control only. Move the common types into one DLL. The three
    # exposed members below are for testing, not a proposed public surface.
    shared = root / 'Common'
    project(shared, '', configs['Scoped'])
    helper = (here / 'TypedField.cs').read_text()
    for decl in ['sealed class GenerateTypedFieldsAttribute', 'static class Cache',
                 'static TypedField<T> Get<T>']:
        old = 'internal ' + decl
        assert helper.count(old) == 1
        helper = helper.replace(old, 'public ' + decl)
    (shared / 'Shared.cs').write_text(helper)
    command(*build, folder=shared)
    shared_ref = f'<Reference Include="Common"><HintPath>{shared}/bin/Release/net10.0/Common.dll</HintPath></Reference>'
    for name in ('Reading', 'Offset', 'App'):
        folder = root / name
        proj = folder / 'Example.csproj'
        text = proj.read_text().replace(f'<Compile Include="{here}/TypedField.cs" />', '')
        proj.write_text(text.replace('</ItemGroup>', shared_ref + '</ItemGroup>'))
        if folder == app:
            program.write_text(code)
        command(*build, '-t:Rebuild', folder=folder)
    command('bin/Release/net10.0/App.dll', folder=app)
    print('Two scalar models with shared trial types: typed composition PASS')
