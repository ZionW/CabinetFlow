from pathlib import Path
import subprocess,re
root=Path(__file__).parent
out=root/'studio'
out.mkdir(exist_ok=True)
for f in (root/'src').glob('*.cs'):
    s=f.read_text().replace('c03c8e2c-c051-4a43-9459-c96e4b9a8c11','74c84dec-9ceb-465f-a850-2208cc58c424')
    s=re.sub(r'CabinetFlow(?=Edit|Layout|Run|Plan|ExportIFC|ImportIFC|Quote|Cut|FromBox|Demo|BOM|Sheet|Schedule|Check|Motion|Move)', 'CFStudio',s).replace('EnglishName=>"CabinetFlow"','EnglishName=>"CFStudio"')
    (out/f.name).write_text(s)
(out/'CFStudio.csproj').write_text((root/'src/CabinetFlow.csproj').read_text().replace('CabinetFlow','CFStudio'))
subprocess.run(['dotnet','restore','studio','--source',str(Path.home()/'.nuget/packages')],check=True)
subprocess.run(['dotnet','build','studio','-c','Release','--no-restore','-clp:ErrorsOnly','-p:UseSharedCompilation=false'],check=True)
