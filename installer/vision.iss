; Instalator Vision dla Windows (Inno Setup 6).
;
; Budowanie (z katalogu głównego repozytorium):
;   dotnet publish src/Vision.App -c Release -r win-x64 -o artifacts/pc
;   iscc /DAppVersion=3.0.0 installer/vision.iss
;
; Wynik: artifacts/Vision-Setup-<wersja>.exe

#ifndef AppVersion
  #define AppVersion "3.0.0"
#endif

#define AppName "Vision"
#define AppPublisher "Adam Osmański"
#define AppUrl "https://github.com/adamosmanski/Vision"
#define AppExe "Vision.exe"

[Setup]
; Stały identyfikator aplikacji: po nim instalator rozpoznaje aktualizację. Nie zmieniać.
AppId={{1558DABA-E54F-4EA2-8396-BDFACDA4CD25}
AppName={#AppName}
AppVersion={#AppVersion}
AppVerName={#AppName} {#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppUrl}
AppSupportURL={#AppUrl}/issues
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
DisableProgramGroupPage=yes
UninstallDisplayIcon={app}\{#AppExe}
SetupIconFile=..\src\Vision.App\Assets\appicon.ico
LicenseFile=..\LICENSE
OutputDir=..\artifacts
OutputBaseFilename=Vision-Setup-{#AppVersion}
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0
; Rejestracja kamery wirtualnej i reguły zapory wymagają uprawnień administratora
PrivilegesRequired=admin
; Zamyka uruchomione Vision przed aktualizacją. Tylko pliki .exe: softcam.dll bywa załadowany przez Teams/Zoom/przeglądarkę
; (to on jest kamerą wirtualną), a takich aplikacji instalator nie potrafi zamknąć.
CloseApplications=yes
CloseApplicationsFilter=*.exe
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
; Wybór języka kreatora na starcie (domyślnie podpowiada język systemu)
ShowLanguageDialog=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "polish"; MessagesFile: "compiler:Languages\Polish.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"
Name: "italian"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "czech"; MessagesFile: "compiler:Languages\Czech.isl"
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "japanese"; MessagesFile: "compiler:Languages\Japanese.isl"

[CustomMessages]
RegisterCamera=Registering the virtual camera...
ConfigureFirewall=Configuring the firewall...
polish.RegisterCamera=Rejestruję kamerę wirtualną...
polish.ConfigureFirewall=Konfiguruję zaporę...
french.RegisterCamera=Enregistrement de la caméra virtuelle...
french.ConfigureFirewall=Configuration du pare-feu...
german.RegisterCamera=Virtuelle Kamera wird registriert...
german.ConfigureFirewall=Firewall wird konfiguriert...
spanish.RegisterCamera=Registrando la cámara virtual...
spanish.ConfigureFirewall=Configurando el firewall...
brazilianportuguese.RegisterCamera=Registrando a câmera virtual...
brazilianportuguese.ConfigureFirewall=Configurando o firewall...
italian.RegisterCamera=Registrazione della fotocamera virtuale...
italian.ConfigureFirewall=Configurazione del firewall...
czech.RegisterCamera=Registrace virtuální kamery...
czech.ConfigureFirewall=Nastavování brány firewall...
turkish.RegisterCamera=Sanal kamera kaydediliyor...
turkish.ConfigureFirewall=Güvenlik duvarı yapılandırılıyor...
japanese.RegisterCamera=仮想カメラを登録しています...
japanese.ConfigureFirewall=ファイアウォールを構成しています...

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"

[Files]
Source: "..\artifacts\pc\*"; DestDir: "{app}"; Excludes: "softcam.dll"; Flags: recursesubdirs createallsubdirs ignoreversion
; Kamera wirtualna: jeśli plik jest zajęty przez aplikację do rozmów, zostanie podmieniony przy restarcie komputera.
Source: "..\artifacts\pc\softcam.dll"; DestDir: "{app}"; Flags: ignoreversion restartreplace uninsrestartdelete
Source: "..\LICENSE"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\THIRD-PARTY-NOTICES.md"; DestDir: "{app}"; Flags: ignoreversion
Source: "..\third_party\softcam\LICENSE"; DestDir: "{app}\licenses"; DestName: "softcam-LICENSE.txt"; Flags: ignoreversion

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExe}"; Tasks: desktopicon

[Run]
; Kamera wirtualna „DirectShow Softcam”
Filename: "{sys}\regsvr32.exe"; Parameters: "/s ""{app}\softcam.dll"""; \
  StatusMsg: "{cm:RegisterCamera}"; Flags: runhidden waituntilterminated

; Vision 3 no longer receives video from a phone, so it needs no inbound ports.
; Remove the firewall rules that Vision 2.x added (no-op on fresh installs).
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Vision (obraz)"""; Flags: runhidden waituntilterminated
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Vision (wykrywanie)"""; Flags: runhidden waituntilterminated

Filename: "{app}\{#AppExe}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
Filename: "{sys}\regsvr32.exe"; Parameters: "/u /s ""{app}\softcam.dll"""; Flags: runhidden waituntilterminated; RunOnceId: "UnregisterSoftcam"
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Vision (obraz)"""; Flags: runhidden waituntilterminated; RunOnceId: "RemoveFirewallFrames"
Filename: "{sys}\netsh.exe"; Parameters: "advfirewall firewall delete rule name=""Vision (wykrywanie)"""; Flags: runhidden waituntilterminated; RunOnceId: "RemoveFirewallDiscovery"
