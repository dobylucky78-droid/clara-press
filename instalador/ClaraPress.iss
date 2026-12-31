; Instalador do Clara Press (Inno Setup 6), no mesmo jeito do Mesa, do Cast e do Clara Studio.
; - Instala por usuário, sem pedir administrador.
; - Os sites, chaves e rascunhos ficam em %LOCALAPPDATA%\ClaraPress e não são apagados ao desinstalar nem ao atualizar.
; - O arquivo do site (.clarapress) abre com dois cliques no Clara Press.

#define Nome "Clara Press"
#define Versao "1.1.13"
#define Editor "Paróquia São José Operário — PASCOM"
#define Exe "ClaraPress.exe"

[Setup]
AppId={{7C3A1E5D-2B8F-4A61-9D0E-5F4B6C8A2E91}
AppName={#Nome}
AppVersion={#Versao}
AppVerName={#Nome} {#Versao}
AppPublisher={#Editor}
AppPublisherURL=https://pascom-sjo.github.io/
AppComments=Editor do site da paróquia, com o Livro Tombo digital (da série MiguelAngelus)
VersionInfoVersion={#Versao}
VersionInfoDescription=Instalador do {#Nome}
DefaultDirName={autopf}\{#Nome}
DefaultGroupName={#Nome}
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
PrivilegesRequiredOverridesAllowed=dialog
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
OutputDir=.
OutputBaseFilename=Instalar Clara Press {#Versao}
SetupIconFile=..\programa\icone.ico
UninstallDisplayIcon={app}\{#Exe}
UninstallDisplayName={#Nome}
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
CloseApplications=force
RestartApplications=no
ChangesAssociations=yes

[Languages]
Name: "pt"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[Tasks]
Name: "atalho"; Description: "Criar atalho na Área de Trabalho"; GroupDescription: "Opções:"

[Files]
Source: "saida\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[InstallDelete]
Type: filesandordirs; Name: "{app}\web"
Type: filesandordirs; Name: "{app}\modelo-site"

[Registry]
; arquivo do site (.clarapress) abre no Clara Press
Root: HKCU; Subkey: "Software\Classes\.clarapress"; ValueType: string; ValueName: ""; ValueData: "ClaraPress.Site"; Flags: uninsdeletevalue
Root: HKCU; Subkey: "Software\Classes\ClaraPress.Site"; ValueType: string; ValueName: ""; ValueData: "Arquivo do site do Clara Press"; Flags: uninsdeletekey
Root: HKCU; Subkey: "Software\Classes\ClaraPress.Site\DefaultIcon"; ValueType: string; ValueName: ""; ValueData: "{app}\{#Exe},0"
Root: HKCU; Subkey: "Software\Classes\ClaraPress.Site\shell\open\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#Exe}"" ""%1"""

[Icons]
Name: "{group}\{#Nome}"; Filename: "{app}\{#Exe}"; Comment: "Editor do site da paróquia, com o Livro Tombo digital"
Name: "{group}\Desinstalar o {#Nome}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#Nome}"; Filename: "{app}\{#Exe}"; Tasks: atalho

[Run]
Filename: "{app}\{#Exe}"; Description: "Abrir o {#Nome} agora"; Flags: nowait postinstall skipifsilent
; atualização automática (instalação silenciosa): reabre o programa
Filename: "{app}\{#Exe}"; Flags: nowait postinstall skipifnotsilent

[Messages]
pt.WelcomeLabel2=Este assistente vai instalar o [name/ver] neste computador.%n%nCom ele a equipe monta e mantém o site da paróquia (horários, agenda, pastorais, transmissões, redes, área infantil) e escreve, revisa e publica o Livro Tombo digital, com fotos, animações e vídeos.%n%nSe você recebeu um arquivo do site (.clarapress), depois de instalar é só abrir o arquivo com dois cliques e digitar o código que o administrador passou.